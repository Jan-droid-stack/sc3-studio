using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using NAudio.CoreAudioApi;

namespace SC3Studio.Audio;

[SupportedOSPlatform("windows")]
public sealed partial class WindowsAudioEngine : AudioEngine
{
    private static readonly (Role Windows, AudioRole Public)[] Roles =
    [
        (Role.Console, AudioRole.Console),
        (Role.Multimedia, AudioRole.Multimedia),
        (Role.Communications, AudioRole.Communications)
    ];

    private readonly Dictionary<string, Endpoint> endpoints = new(StringComparer.Ordinal);
    private readonly HashSet<string> volumeWatches = new(StringComparer.Ordinal);
    private readonly HashSet<string> sessionWatches = new(StringComparer.Ordinal);
    private MMDeviceEnumerator? enumerator;
    private MMDeviceNotificationClient? notifications;

    private WindowsAudioEngine(TimeSpan? meterInterval) : base(meterInterval, null, useMta: true) { }

    public static async Task<WindowsAudioEngine> CreateAsync(TimeSpan? meterInterval = null)
    {
        if (!OperatingSystem.IsWindows())
            throw new PlatformNotSupportedException("Windows Core Audio requires Windows.");

        var engine = new WindowsAudioEngine(meterInterval);
        try
        {
            await engine.InvokeAsync(engine.Initialize).ConfigureAwait(false);
            return engine;
        }
        catch
        {
            await engine.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private bool Initialize()
    {
        enumerator = new MMDeviceEnumerator();
        notifications = enumerator.CreateNotificationClient(useSynchronizationContext: false);
        notifications.DeviceAdded += (_, data) => QueueDeviceChange(new(AudioDeviceChangeKind.Added, data.DeviceId));
        notifications.DeviceRemoved += (_, data) => QueueDeviceChange(new(AudioDeviceChangeKind.Removed, data.DeviceId));
        notifications.DeviceStateChanged += (_, data) =>
            QueueDeviceChange(new(AudioDeviceChangeKind.StateChanged, data.DeviceId, (AudioDeviceState)data.NewState));
        notifications.DefaultDeviceChanged += (_, data) =>
            QueueDeviceChange(new(AudioDeviceChangeKind.DefaultChanged, data.DeviceId,
                Flow: ToAudioFlow(data.Flow), Role: ToAudioRole(data.Role)));
        RefreshDevices();
        return true;
    }

    public override Task<IReadOnlyList<AudioDevice>> GetDevicesAsync() => InvokeAsync<IReadOnlyList<AudioDevice>>(() =>
    {
        RefreshDevices();
        return endpoints.Values.Select(endpoint => endpoint.Info).ToArray();
    });

    public override Task<AudioVolume?> GetEndpointVolumeAsync(string endpointId) =>
        AccessEndpointVolume<AudioVolume?>(endpointId, "Read endpoint volume", volume => new AudioVolume(volume.MasterVolumeLevelScalar, volume.Mute));

    public override Task<EndpointVolumeState?> GetEndpointVolumeStateAsync(string endpointId) =>
        AccessEndpointVolume<EndpointVolumeState?>(endpointId, "Read endpoint volume state", control =>
            new EndpointVolumeState(new(control.MasterVolumeLevelScalar, control.Mute),
                control.MasterVolumeLevel, ReadDbRange(control)));

    public override Task<bool> SetEndpointVolumeDbAsync(string endpointId, float decibels) =>
        AccessEndpointVolume(endpointId, "Set endpoint volume in dB", control =>
        {
            if (!float.IsFinite(decibels))
                return false;
            control.MasterVolumeLevel = ReadDbRange(control).Snap(decibels);
            return true;
        });

    private static EndpointDbRange ReadDbRange(AudioEndpointVolume control)
    {
        var range = control.VolumeRange;
        return new(range.MinDecibels, range.MaxDecibels, range.IncrementDecibels);
    }

    public override Task<bool> SetEndpointVolumeAsync(string endpointId, float volume) =>
        AccessEndpointVolume(endpointId, "Set endpoint volume", control =>
        {
            control.MasterVolumeLevelScalar = AudioVolume.Clamp(volume);
            return true;
        });

    public override Task<bool> SetEndpointMuteAsync(string endpointId, bool muted) =>
        AccessEndpointVolume(endpointId, "Set endpoint mute", control =>
        {
            control.Mute = muted;
            return true;
        });

    private Task<T> AccessEndpointVolume<T>(string id, string operation, Func<AudioEndpointVolume, T> action) =>
        InvokeAsync<T>(() =>
        {
            volumeWatches.Add(id);
            return endpoints.TryGetValue(id, out var endpoint)
                ? WithEndpoint<T>(endpoint, operation, () => action(WatchVolume(endpoint)))
                : default!;
        });

    private AudioEndpointVolume WatchVolume(Endpoint endpoint)
    {
        if (endpoint.Volume is not null)
            return endpoint.Volume;

        var volume = endpoint.Device.AudioEndpointVolume;
        endpoint.VolumeHandler = data => Post(() =>
        {
            if (IsCurrent(endpoint))
                RaiseEndpointVolume(new(endpoint.Info.Id, new(data.MasterVolume, data.Muted)));
        });
        volume.OnVolumeNotification += endpoint.VolumeHandler;
        endpoint.Volume = volume;
        return volume;
    }

    private void QueueDeviceChange(AudioDeviceChange change) => Post(() =>
    {
        if (change.EndpointId is { } id && endpoints.TryGetValue(id, out var endpoint))
        {
            change = change with { Flow = endpoint.Info.Flow };
            if (change.Kind == AudioDeviceChangeKind.Removed ||
                change.Kind == AudioDeviceChangeKind.StateChanged && change.State != AudioDeviceState.Active)
                RemoveEndpoint(id);
        }

        RefreshDevices();
        if (change.EndpointId is { } activeId && endpoints.TryGetValue(activeId, out var active))
            change = change with { Flow = active.Info.Flow, State = change.State ?? active.Info.State };
        RaiseDevice(change);
    });

    private void RefreshDevices()
    {
        try
        {
            var defaults = ReadDefaults();
            using var devices = enumerator!.EnumerateAudioEndPoints(DataFlow.All, DeviceState.Active);
            var active = new HashSet<string>(StringComparer.Ordinal);
            int count = devices.Count;
            for (int i = 0; i < count; i++)
            {
                MMDevice? device = devices[i];
                string? id = null;
                try
                {
                    id = device.ID;
                    if (device.State != DeviceState.Active)
                        continue;

                    var info = new AudioDevice(id, device.FriendlyName, ToAudioFlow(device.DataFlow),
                        AudioDeviceState.Active, defaults.GetValueOrDefault(id));
                    if (endpoints.TryGetValue(id, out var endpoint))
                        endpoint.Info = info;
                    else
                    {
                        endpoints.Add(id, new Endpoint(device, info));
                        device = null;
                    }
                    active.Add(id);
                }
                catch (Exception error) when (IsCoreAudioError(error))
                {
                    Report(new("Read endpoint information", id, null, error));
                }
                finally
                {
                    device?.Dispose();
                }
            }

            foreach (var id in endpoints.Keys.Where(id => !active.Contains(id)).ToArray())
                RemoveEndpoint(id);

            foreach (var endpoint in endpoints.Values.ToArray())
            {
                if (volumeWatches.Contains(endpoint.Info.Id) && endpoint.Volume is null)
                    WithEndpoint(endpoint, "Watch endpoint volume", () => WatchVolume(endpoint));

                if (IsCurrent(endpoint) && endpoint.Manager is null && endpoint.Info.Flow == AudioFlow.Render &&
                    sessionWatches.Contains(endpoint.Info.Id))
                    WithEndpoint(endpoint, "Watch sessions", () => WatchSessions(endpoint, notifyInitial: true));
            }
        }
        catch (Exception error) when (IsCoreAudioError(error))
        {
            Report(new("Enumerate endpoints", null, null, error));
        }
    }

    private Dictionary<string, AudioRole> ReadDefaults()
    {
        var defaults = new Dictionary<string, AudioRole>(StringComparer.Ordinal);
        foreach (var flow in new[] { DataFlow.Render, DataFlow.Capture })
        {
            foreach (var role in Roles)
            {
                try
                {
                    if (enumerator!.TryGetDefaultAudioEndpoint(flow, role.Windows, out var device))
                    {
                        using var defaultDevice = device;
                        string id = device.ID;
                        defaults[id] = defaults.GetValueOrDefault(id) | role.Public;
                    }
                }
                catch (Exception error) when (IsCoreAudioError(error))
                {
                    Report(new("Read default endpoint", null, null, error));
                }
            }
        }
        return defaults;
    }

    private T WithEndpoint<T>(Endpoint endpoint, string operation, Func<T> action, T unavailable = default!)
    {
        try { return action(); }
        catch (Exception error) when (IsCoreAudioError(error))
        {
            string id = endpoint.Info.Id;
            Report(new(operation, id, null, error));
            if (EndpointGone(endpoint, error))
            {
                RemoveEndpoint(id);
                RaiseDevice(new(AudioDeviceChangeKind.Removed, id, Flow: endpoint.Info.Flow));
            }
            return unavailable;
        }
    }

    private static bool EndpointGone(Endpoint endpoint, Exception error)
    {
        if (IsInvalidated(error))
            return true;
        try { return endpoint.Device.State != DeviceState.Active; }
        catch (Exception probe) when (IsCoreAudioError(probe)) { return IsInvalidated(probe); }
    }

    private bool IsCurrent(Endpoint endpoint) =>
        endpoints.TryGetValue(endpoint.Info.Id, out var current) && current == endpoint;

    private void RemoveEndpoint(string id)
    {
        if (!endpoints.Remove(id, out var endpoint))
            return;
        CloseEndpoint(endpoint, notify: true);
    }

    private void CloseEndpoint(Endpoint endpoint, bool notify)
    {
        if (endpoint.Volume is not null)
            endpoint.Volume.OnVolumeNotification -= endpoint.VolumeHandler;
        if (endpoint.Manager is not null)
            endpoint.Manager.OnSessionCreated -= endpoint.SessionCreatedHandler;

        foreach (var session in endpoint.Sessions.Values.ToArray())
            RemoveSession(endpoint, session, AudioSessionChangeKind.Disconnected, notify);

        Release(endpoint.Device, "Release endpoint", endpoint.Info.Id);
    }

    private void Release(IDisposable? resource, string operation, string? id = null, AudioSessionId? session = null)
    {
        try { resource?.Dispose(); }
        catch (Exception error) when (IsCoreAudioError(error)) { Report(new(operation, id, session, error)); }
    }

    private protected override IReadOnlyList<AudioPeak> ReadPeaks()
    {
        var peaks = new List<AudioPeak>();
        foreach (var endpoint in endpoints.Values.ToArray())
        {
            string id = endpoint.Info.Id;
            var peak = WithEndpoint<float?>(endpoint, "Read endpoint peak", () => endpoint.Device.AudioMeterInformation.MasterPeakValue);
            if (peak is float level)
                peaks.Add(new(id, null, level));

            foreach (var session in endpoint.Sessions.Values.ToArray())
            {
                if (!session.HasMeter)
                    continue;

                var sessionPeak = ReadSessionPeak(endpoint, session);
                if (sessionPeak is float sessionLevel)
                    peaks.Add(new(id, session.Info.Id, sessionLevel));
                if (!IsCurrent(endpoint))
                    break;
            }
        }
        return peaks.AsReadOnly();
    }

    private protected override void ReleaseResources()
    {
        Release(notifications, "Release endpoint notifications");
        foreach (var endpoint in endpoints.Values)
            CloseEndpoint(endpoint, notify: false);
        endpoints.Clear();
        volumeWatches.Clear();
        sessionWatches.Clear();
        Release(enumerator, "Release endpoint enumerator");
        notifications = null;
        enumerator = null;
    }

    private static AudioFlow ToAudioFlow(DataFlow flow) => flow == DataFlow.Render ? AudioFlow.Render : AudioFlow.Capture;

    private static AudioRole ToAudioRole(Role role) => role switch
    {
        Role.Console => AudioRole.Console,
        Role.Multimedia => AudioRole.Multimedia,
        Role.Communications => AudioRole.Communications,
        _ => AudioRole.None
    };

    private static bool IsCoreAudioError(Exception error) => error is COMException;

    private static bool IsInvalidated(Exception error) => unchecked((uint)error.HResult) is
        0x88890004 or // AUDCLNT_E_DEVICE_INVALIDATED
        0x88890010 or // AUDCLNT_E_SERVICE_NOT_RUNNING
        0x88890026 or // AUDCLNT_E_RESOURCES_INVALIDATED
        0x80070490 or // ERROR_NOT_FOUND
        0x80010108 or // RPC_E_DISCONNECTED
        0x800706BA;   // RPC_S_SERVER_UNAVAILABLE

    private sealed class Endpoint(MMDevice device, AudioDevice info)
    {
        internal MMDevice Device { get; } = device;
        internal AudioDevice Info { get; set; } = info;
        internal AudioEndpointVolume? Volume { get; set; }
        internal AudioEndpointVolumeNotificationDelegate? VolumeHandler { get; set; }
        internal AudioSessionManager? Manager { get; set; }
        internal AudioSessionManager.SessionCreatedDelegate? SessionCreatedHandler { get; set; }
        internal Dictionary<AudioSessionId, Session> Sessions { get; } = new();
    }
}
