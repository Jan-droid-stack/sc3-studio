using System.Windows.Input;
using Microsoft.Extensions.Logging;
using SC3Studio.Audio;
using SC3Studio.Core;

namespace SC3Studio.App.ViewModels;

public sealed record AppAssignment(string ProcessName, ChannelViewModel Channel);

public sealed record RunningApp(AudioSessionGroup Group, ChannelViewModel? Channel)
{
    public string ProcessName => Group.ProcessName;
}

public sealed class MixerViewModel : ObservableObject, IDisposable
{
    private static readonly TimeSpan SaveDelay = TimeSpan.FromSeconds(1);
    private readonly IAudioEngine engine;
    private readonly SettingsStore store;
    private readonly IUiDispatcher dispatcher;
    private readonly ILogger logger;
    private readonly TimeProvider clock;
    private readonly long startTime;
    private readonly int meterRateHz;
    private readonly ITimer saveTimer;
    private readonly Action publishMeters;
    private readonly Dictionary<string, ChannelViewModel> assignments = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<AudioSessionId, SessionEntry> sessions = new();
    private IReadOnlyList<AudioSessionGroup> groups = [];
    private IReadOnlyList<AudioDevice> outputDevices = [];
    private IReadOnlyList<AudioDevice> inputDevices = [];
    private IReadOnlyList<RunningApp> runningApps = [];
    private AudioDevice? selectedOutputDevice;
    private AudioDevice? selectedInputDevice;
    private string? preferredOutputId;
    private string? preferredInputId;
    private string theme;
    private VolumeTarget masterVolume = new();
    private IReadOnlyList<AudioPeak>? pendingPeaks;
    private TimeSpan? saveDue;
    private int deviceRevision;
    private int sessionRevision;
    private volatile bool disposed;

    public MixerViewModel(IAudioEngine engine, SettingsStore store, StudioSettings settings, IUiDispatcher dispatcher,
        ILogger logger, TimeProvider? clock = null)
    {
        this.engine = engine;
        this.store = store;
        this.dispatcher = dispatcher;
        this.logger = logger;
        this.clock = clock ?? TimeProvider.System;
        startTime = this.clock.GetTimestamp();
        meterRateHz = settings.MeterRateHz;
        preferredOutputId = settings.OutputDeviceId;
        preferredInputId = settings.InputDeviceId;
        if (ThemeNames.Contains(settings.Theme))
            theme = settings.Theme;
        else
        {
            theme = "Dark";
            logger.LogWarning("Unknown saved theme {Theme}. Using {FallbackTheme}.", settings.Theme, theme);
        }

        var channels = new List<ChannelViewModel>(settings.Channels.Count);
        foreach (var channelSettings in settings.Channels)
        {
            var channel = new ChannelViewModel(channelSettings, WriteChannel, SettingsChanged, UpdateSolo);
            channel.UpdateAssignments(channelSettings.ProcessNames.Where(name => assignments.TryAdd(name, channel)).ToArray());
            channels.Add(channel);
        }
        Channels = channels.AsReadOnly();
        Master = new(new("Master", false, new(), []), WriteChannel, () => { });
        AssignAppCommand = new RelayCommand(parameter =>
        {
            var assignment = (AppAssignment)parameter!;
            Assign(assignment.ProcessName, assignment.Channel);
        }, parameter => parameter is AppAssignment assignment &&
            !string.IsNullOrWhiteSpace(assignment.ProcessName) && Channels.Contains(assignment.Channel));
        UnassignAppCommand = new RelayCommand(parameter => Assign((string)parameter!, null),
            parameter => parameter is string processName && assignments.ContainsKey(processName));

        publishMeters = PublishMeters;
        saveTimer = this.clock.CreateTimer(_ => Post(SaveIfDue), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        engine.DevicesChanged += OnDevicesChanged;
        engine.SessionsChanged += OnSessionsChanged;
        engine.EndpointVolumeChanged += OnEndpointVolumeChanged;
        engine.SessionVolumeChanged += OnSessionVolumeChanged;
        engine.PeaksChanged += OnPeaksChanged;
        engine.Faulted += OnFault;
    }

    public IReadOnlyList<ChannelViewModel> Channels { get; }
    public ChannelViewModel Master { get; }
    public IReadOnlyList<AudioDevice> OutputDevices => outputDevices;
    public IReadOnlyList<AudioDevice> InputDevices => inputDevices;
    public IReadOnlyList<RunningApp> RunningApps => runningApps;
    public ICommand AssignAppCommand { get; }
    public ICommand UnassignAppCommand { get; }
    public IReadOnlyList<string> ThemeNames { get; } = Array.AsReadOnly(new[] { "Dark", "Light", "Graphite", "Paper" });

    public string Theme
    {
        get => theme;
        set
        {
            if (ThemeNames.Contains(value) && Set(ref theme, value))
                SettingsChanged();
        }
    }

    public AudioDevice? SelectedOutputDevice
    {
        get => selectedOutputDevice;
        set
        {
            if (value is not null && OutputDevices.FirstOrDefault(device => device.Id == value.Id) is { } device &&
                preferredOutputId != device.Id)
            {
                preferredOutputId = device.Id;
                SelectOutput(device);
                SettingsChanged();
            }
        }
    }

    public AudioDevice? SelectedInputDevice
    {
        get => selectedInputDevice;
        set
        {
            if (value is not null && InputDevices.FirstOrDefault(device => device.Id == value.Id) is { } device &&
                preferredInputId != device.Id)
            {
                preferredInputId = device.Id;
                Set(ref selectedInputDevice, device);
                SettingsChanged();
            }
        }
    }

    public Task InitializeAsync() => RefreshDevicesAsync();

    private void OnDevicesChanged(object? sender, AudioDeviceChange change) => Post(() =>
    {
        logger.LogDebug("Audio device {EndpointId} changed ({Kind}, {State}).", change.EndpointId, change.Kind, change.State);
        _ = RefreshDevicesAsync();
    });

    private Task RefreshDevicesAsync()
    {
        int revision = ++deviceRevision;
        return ReadAudioAsync(engine.GetDevicesAsync(), "enumerate devices", devices =>
        {
            if (revision != deviceRevision)
                return;
            var outputs = devices.Where(device => device.Flow == AudioFlow.Render).ToArray();
            var inputs = devices.Where(device => device.Flow == AudioFlow.Capture).ToArray();
            if (!outputDevices.SequenceEqual(outputs))
                Set(ref outputDevices, outputs, nameof(OutputDevices));
            if (!inputDevices.SequenceEqual(inputs))
                Set(ref inputDevices, inputs, nameof(InputDevices));
            SelectOutput(PickDevice(OutputDevices, preferredOutputId));
            Set(ref selectedInputDevice, PickDevice(InputDevices, preferredInputId), nameof(SelectedInputDevice));
        });
    }

    private static AudioDevice? PickDevice(IReadOnlyList<AudioDevice> devices, string? preferredId) =>
        devices.FirstOrDefault(device => device.Id == preferredId) ??
        devices.FirstOrDefault(device => (device.DefaultRoles & AudioRole.Multimedia) != 0) ??
        devices.FirstOrDefault(device => (device.DefaultRoles & AudioRole.Console) != 0) ??
        devices.FirstOrDefault(device => device.IsDefault);

    private void SelectOutput(AudioDevice? device)
    {
        bool switched = selectedOutputDevice?.Id != device?.Id;
        if (switched)
        {
            ++sessionRevision;
            ++masterVolume.Revision;
            masterVolume = new();
            RestoreSoloMutes();
            ReplaceSessions([]);
            Master.ResetMeter();
            foreach (var channel in Channels)
                channel.ResetMeter();
        }
        Set(ref selectedOutputDevice, device, nameof(SelectedOutputDevice));
        if (device is not null)
        {
            ReadVolume(Master, masterVolume, device.Id, null);
            RefreshSessions(device.Id);
        }
        else if (switched)
            Master.ObserveVolume(0, false);
    }

    private void OnSessionsChanged(object? sender, AudioSessionChange change) => Post(() =>
    {
        string id = change.Session.Id.EndpointId;
        if (SelectedOutputDevice?.Id != id)
            return;
        if (change.Kind is AudioSessionChangeKind.Expired or AudioSessionChangeKind.Disconnected)
            RemoveSession(change.Session.Id);
        if (change.Kind != AudioSessionChangeKind.StateChanged)
            logger.LogDebug("Audio session for {ProcessName} changed ({Kind}).", change.Session.ProcessName, change.Kind);
        RefreshSessions(id);
    });

    private void RefreshSessions(string endpointId)
    {
        int revision = ++sessionRevision;
        _ = ReadAudioAsync(engine.GetSessionGroupsAsync(endpointId), "enumerate app sessions", snapshot =>
        {
            if (revision == sessionRevision)
                ReplaceSessions(snapshot);
        });
    }

    private void ReplaceSessions(IReadOnlyList<AudioSessionGroup> snapshot)
    {
        var remaining = sessions.Keys.ToHashSet();
        foreach (var group in snapshot)
        {
            assignments.TryGetValue(group.ProcessName, out var channel);
            foreach (var session in group.Sessions)
            {
                remaining.Remove(session.Id);
                if (sessions.ContainsKey(session.Id))
                    continue;
                var entry = new SessionEntry(session.ProcessName, new());
                sessions.Add(session.Id, entry);
                if (channel is not null)
                    ApplyChannel(session.Id, entry.Volume, channel);
            }
        }
        foreach (var id in remaining)
            RemoveSession(id);
        groups = snapshot;
        UpdateRunningApps();
    }

    private void RemoveSession(AudioSessionId id)
    {
        if (sessions.Remove(id, out var entry))
            ++entry.Volume.Revision;
    }

    private void UpdateRunningApps() => Set(ref runningApps,
        groups.Select(group => new RunningApp(group, assignments.GetValueOrDefault(group.ProcessName))).ToArray(),
        nameof(RunningApps));

    private void Assign(string processName, ChannelViewModel? channel)
    {
        if (disposed || assignments.GetValueOrDefault(processName) == channel)
            return;
        if (assignments.Remove(processName, out var previous))
            previous.UpdateAssignments(previous.AssignedProcessNames
                .Where(name => !StringComparer.OrdinalIgnoreCase.Equals(name, processName)).ToArray());
        if (channel is not null)
        {
            assignments.Add(processName, channel);
            channel.UpdateAssignments([.. channel.AssignedProcessNames, processName]);
        }
        foreach (var (id, entry) in sessions)
        {
            if (!StringComparer.OrdinalIgnoreCase.Equals(entry.ProcessName, processName))
                continue;
            if (channel is not null)
                ApplyChannel(id, entry.Volume, channel, previous?.IsSoloMuted == true);
            else if (previous?.IsSoloMuted == true)
                WriteVolume(entry.Volume, id.EndpointId, id, null, previous.Mute);
            else
                ++entry.Volume.Revision;
        }
        UpdateRunningApps();
        SettingsChanged();
    }

    // A channel without a known volume adopts the app's current volume instead of overwriting it.
    private void ApplyChannel(AudioSessionId id, VolumeTarget target, ChannelViewModel channel, bool replaceSoloMute = false)
    {
        float? volume = channel.HasVolume ? (float)(channel.VolumePercent / 100) : null;
        if (volume is not null || channel.IsSoloMuted || replaceSoloMute)
            WriteVolume(target, id.EndpointId, id, volume, channel.Mute || channel.IsSoloMuted);
        if (volume is null)
            ReadVolume(channel, target, id.EndpointId, id);
    }

    private void UpdateSolo()
    {
        bool anySolo = Channels.Any(channel => channel.Solo);
        foreach (var channel in Channels)
        {
            channel.UpdateSoloMute(anySolo && !channel.Solo);
            WriteChannel(channel, null, channel.Mute);
        }
    }

    private void RestoreSoloMutes()
    {
        foreach (var (id, entry) in sessions)
        {
            if (assignments.GetValueOrDefault(entry.ProcessName) is { IsSoloMuted: true } channel)
                WriteVolume(entry.Volume, id.EndpointId, id, null, channel.Mute);
        }
    }

    private void WriteChannel(ChannelViewModel channel, float? volume, bool? mute)
    {
        if (disposed)
            return;
        if (channel == Master)
        {
            if (SelectedOutputDevice is { } device)
                WriteVolume(masterVolume, device.Id, null, volume, mute);
            return;
        }
        if (mute is not null && channel.IsSoloMuted)
            mute = true;
        foreach (var (id, entry) in sessions)
        {
            if (assignments.GetValueOrDefault(entry.ProcessName) == channel)
            {
                WriteVolume(entry.Volume, id.EndpointId, id, volume, mute);
                if (!channel.HasVolume)
                    ReadVolume(channel, entry.Volume, id.EndpointId, id);
            }
        }
    }

    private void WriteVolume(VolumeTarget target, string endpointId, AudioSessionId? sessionId, float? volume, bool? mute)
    {
        ++target.Revision;
        if (volume is { } level)
        {
            target.Volume = level;
            _ = WriteAudioAsync(sessionId is { } id
                ? engine.SetSessionVolumeAsync(id, level) : engine.SetEndpointVolumeAsync(endpointId, level), "set volume");
        }
        if (mute is { } muted)
        {
            target.Mute = muted;
            _ = WriteAudioAsync(sessionId is { } id
                ? engine.SetSessionMuteAsync(id, muted) : engine.SetEndpointMuteAsync(endpointId, muted), "set mute");
        }
    }

    private void OnEndpointVolumeChanged(object? sender, EndpointVolumeChange change) => Post(() =>
    {
        if (SelectedOutputDevice?.Id == change.EndpointId)
            ReadVolume(Master, masterVolume, change.EndpointId, null);
    });

    private void OnSessionVolumeChanged(object? sender, SessionVolumeChange change) => Post(() =>
    {
        if (sessions.TryGetValue(change.SessionId, out var entry) &&
            assignments.TryGetValue(entry.ProcessName, out var channel))
            ReadVolume(channel, entry.Volume, change.SessionId.EndpointId, change.SessionId);
    });

    private void ReadVolume(ChannelViewModel channel, VolumeTarget target, string endpointId, AudioSessionId? sessionId)
    {
        // A notification can contain an older write. Read the current value and discard superseded reads.
        int revision = ++target.Revision;
        _ = ReadAudioAsync(sessionId is { } id
            ? engine.GetSessionVolumeAsync(id) : engine.GetEndpointVolumeAsync(endpointId), "read volume", result =>
        {
            if (revision != target.Revision || result is not { } current)
                return;
            float? level = target.Volume is { } expected && Math.Abs(expected - current.Volume) < 0.000001f
                ? null : current.Volume;
            bool? mute = target.Mute == current.Muted ? null : current.Muted;
            target.Volume = current.Volume;
            target.Mute = current.Muted;
            // External unmute updates the real mute even while solo keeps the session silent.
            if (channel.IsSoloMuted && !current.Muted)
                WriteVolume(target, endpointId, sessionId, null, true);
            channel.ObserveVolume(level, mute);
        });
    }

    private async Task ReadAudioAsync<T>(Task<T> request, string operation, Action<T> apply)
    {
        try
        {
            var result = await request.ConfigureAwait(false);
            Post(() => apply(result));
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "Could not {Operation}.", operation);
        }
    }

    private async Task WriteAudioAsync(Task<bool> request, string operation)
    {
        try
        {
            if (!await request.ConfigureAwait(false))
                logger.LogDebug("Could not {Operation} on an unavailable audio target.", operation);
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "Could not {Operation}.", operation);
        }
    }

    private void OnFault(object? sender, AudioFault fault) =>
        logger.LogWarning(fault.Error, "Audio operation {Operation} failed for endpoint {EndpointId}, session {SessionId}.",
            fault.Operation, fault.EndpointId, fault.SessionId);

    private void OnPeaksChanged(object? sender, IReadOnlyList<AudioPeak> peaks)
    {
        if (!disposed && Interlocked.Exchange(ref pendingPeaks, peaks) is null)
            dispatcher.Post(publishMeters);
    }

    private void PublishMeters()
    {
        var peaks = Interlocked.Exchange(ref pendingPeaks, null);
        if (disposed || peaks is null)
            return;
        string? endpointId = SelectedOutputDevice?.Id;
        for (int i = 0; i < peaks.Count; i++)
        {
            var peak = peaks[i];
            if (peak.EndpointId != endpointId)
                continue;
            if (peak.SessionId is not { } id)
                Master.AccumulateMeter(peak.Level);
            else if (sessions.TryGetValue(id, out var entry) && assignments.TryGetValue(entry.ProcessName, out var channel))
                channel.AccumulateMeter(peak.Level);
        }
        var now = clock.GetElapsedTime(startTime);
        Master.PublishMeter(now);
        for (int i = 0; i < Channels.Count; i++)
            Channels[i].PublishMeter(now);
    }

    private void Post(Action action) => dispatcher.Post(() =>
    {
        if (!disposed)
            action();
    });

    private void SettingsChanged()
    {
        if (disposed)
            return;
        saveDue = clock.GetElapsedTime(startTime) + SaveDelay;
        saveTimer.Change(SaveDelay, Timeout.InfiniteTimeSpan);
    }

    private void SaveIfDue()
    {
        if (saveDue is not { } due)
            return;
        var remaining = due - clock.GetElapsedTime(startTime);
        if (remaining > TimeSpan.Zero)
            saveTimer.Change(remaining, Timeout.InfiniteTimeSpan);
        else
            SaveSettings();
    }

    private void SaveSettings()
    {
        if (saveDue is null)
            return;
        try
        {
            store.Save(new(StudioSettings.CurrentVersion, Channels.Select(channel => channel.CaptureSettings()).ToArray(),
                preferredOutputId, preferredInputId, meterRateHz) { Theme = Theme });
            saveDue = null;
        }
        catch (Exception error)
        {
            logger.LogWarning(error, "Could not save mixer settings.");
        }
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        RestoreSoloMutes();
        engine.DevicesChanged -= OnDevicesChanged;
        engine.SessionsChanged -= OnSessionsChanged;
        engine.EndpointVolumeChanged -= OnEndpointVolumeChanged;
        engine.SessionVolumeChanged -= OnSessionVolumeChanged;
        engine.PeaksChanged -= OnPeaksChanged;
        engine.Faulted -= OnFault;
        saveTimer.Dispose();
        SaveSettings();
    }

    private sealed class VolumeTarget
    {
        internal float? Volume;
        internal bool? Mute;
        internal int Revision;
    }

    private sealed record SessionEntry(string ProcessName, VolumeTarget Volume);
}
