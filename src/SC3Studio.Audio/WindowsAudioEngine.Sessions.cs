using System.ComponentModel;
using System.Diagnostics;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;
using NativeSessionState = NAudio.CoreAudioApi.Interfaces.AudioSessionState;

namespace SC3Studio.Audio;

public sealed partial class WindowsAudioEngine
{
    public override Task<IReadOnlyList<AudioSessionGroup>> GetSessionGroupsAsync(string endpointId) =>
        InvokeAsync<IReadOnlyList<AudioSessionGroup>>(() =>
        {
            sessionWatches.Add(endpointId);
            if (!endpoints.TryGetValue(endpointId, out var endpoint) || endpoint.Info.Flow != AudioFlow.Render)
                return [];

            WithEndpoint(endpoint, "Enumerate sessions", () => WatchSessions(endpoint));
            return AudioSessionGroup.From(endpoint.Sessions.Values.Select(session => session.Info));
        });

    public override Task<AudioVolume?> GetSessionVolumeAsync(AudioSessionId session) =>
        AccessSessionVolume<AudioVolume?>(session, "Read session volume", volume => new AudioVolume(volume.Volume, volume.Mute));

    public override Task<bool> SetSessionVolumeAsync(AudioSessionId session, float volume) =>
        AccessSessionVolume(session, "Set session volume", control =>
        {
            control.Volume = AudioVolume.Clamp(volume);
            return true;
        });

    public override Task<bool> SetSessionMuteAsync(AudioSessionId session, bool muted) =>
        AccessSessionVolume(session, "Set session mute", control =>
        {
            control.Mute = muted;
            return true;
        });

    private Task<T> AccessSessionVolume<T>(AudioSessionId id, string operation, Func<SimpleAudioVolume, T> action) =>
        InvokeAsync<T>(() =>
        {
            if (!endpoints.TryGetValue(id.EndpointId, out var endpoint) || !endpoint.Sessions.TryGetValue(id, out var session))
                return default!;
            return WithSession<T>(endpoint, session, operation, () => action(session.Control.SimpleAudioVolume));
        });

    private AudioSessionManager WatchSessions(Endpoint endpoint, bool notifyInitial = false)
    {
        if (endpoint.Manager is not null)
            return endpoint.Manager;

        var manager = endpoint.Device.AudioSessionManager;
        AudioSessionManager.SessionCreatedDelegate created = (_, control) =>
        {
            // NAudio supplies a borrowed wrapper here and manages the underlying COM reference.
            if (!Post(() =>
            {
                if (endpoint.Manager == manager)
                    TrackSession(endpoint, control, notify: true);
                else
                    Release(control, "Release session", endpoint.Info.Id);
            }))
                control.Dispose();
        };
        manager.OnSessionCreated += created;
        try
        {
            var initial = manager.Sessions;
            int count = initial.Count; // GetCount enables Windows session-created notifications.
            for (int i = 0; i < count; i++)
            {
                try { TrackSession(endpoint, initial[i], notifyInitial); }
                catch (Exception error) when (IsCoreAudioError(error))
                {
                    Report(new("Read session from enumerator", endpoint.Info.Id, null, error));
                }
            }

            endpoint.SessionCreatedHandler = created;
            endpoint.Manager = manager;
            return manager;
        }
        catch
        {
            manager.OnSessionCreated -= created;
            throw;
        }
    }

    private void TrackSession(Endpoint endpoint, AudioSessionControl control, bool notify)
    {
        AudioSessionId? id = null;
        bool tracked = false;
        try
        {
            if (!IsCurrent(endpoint) || control.State == NativeSessionState.AudioSessionStateExpired)
                return;

            id = new AudioSessionId(endpoint.Info.Id, control.GetSessionInstanceIdentifier);
            if (endpoint.Sessions.ContainsKey(id.Value))
                return;

            var processId = control.GetProcessID;
            var systemSounds = control.IsSystemSoundsSession;
            var processName = systemSounds ? "System Sounds" : GetProcessName(processId);
            var info = new AudioSession(id.Value, processId, processName, DisplayName(control.DisplayName, processName),
                IconPath(control.IconPath), (AudioSessionState)control.State, systemSounds);
            var session = new Session(control, info);

            control.RegisterEventClient(new SessionEvents(this, endpoint, session));
            var state = control.State;
            if (state == NativeSessionState.AudioSessionStateExpired)
                return;

            session.Info = info with { State = (AudioSessionState)state };
            endpoint.Sessions.Add(id.Value, session);
            tracked = true;
            if (notify)
                RaiseSession(new(AudioSessionChangeKind.Added, session.Info));
        }
        catch (Exception error) when (IsCoreAudioError(error))
        {
            Report(new("Track session", endpoint.Info.Id, id, error));
        }
        finally
        {
            if (!tracked)
                Release(control, "Release session", endpoint.Info.Id, id);
        }
    }

    private T WithSession<T>(Endpoint endpoint, Session session, string operation, Func<T> action, T unavailable = default!)
    {
        try
        {
            if (session.Control.State == NativeSessionState.AudioSessionStateExpired)
            {
                RemoveSession(endpoint, session, AudioSessionChangeKind.Expired);
                return unavailable;
            }
            return action();
        }
        catch (Exception error) when (IsCoreAudioError(error) || error is NotSupportedException)
        {
            var id = session.Info.Id;
            Report(new(operation, id.EndpointId, id, error));
            if (IsInvalidated(error))
                RemoveSession(endpoint, session, AudioSessionChangeKind.Disconnected);
            return unavailable;
        }
    }

    private float? ReadSessionPeak(Endpoint endpoint, Session session) =>
        WithSession<float?>(endpoint, session, "Read session peak", () =>
        {
            try { return session.Control.AudioMeterInformation.MasterPeakValue; }
            catch (NotSupportedException)
            {
                session.HasMeter = false;
                throw;
            }
        });

    private void RemoveSession(Endpoint endpoint, Session session, AudioSessionChangeKind kind, bool notify = true)
    {
        if (!endpoint.Sessions.Remove(session.Info.Id))
            return;

        if (kind == AudioSessionChangeKind.Expired)
            session.Info = session.Info with { State = AudioSessionState.Expired };
        Release(session.Control, "Release session", endpoint.Info.Id, session.Info.Id);
        if (notify)
            RaiseSession(new(kind, session.Info));
    }

    private static string GetProcessName(uint processId)
    {
        if (processId <= int.MaxValue)
        {
            try
            {
                using var process = Process.GetProcessById((int)processId);
                return process.ProcessName;
            }
            catch (Exception error) when (error is ArgumentException or InvalidOperationException or Win32Exception) { }
        }
        return $"Process {processId}";
    }

    private static string DisplayName(string? name, string processName) =>
        string.IsNullOrWhiteSpace(name) ? processName : name;

    private static string? IconPath(string? path) => string.IsNullOrWhiteSpace(path) ? null : path;

    private sealed class Session(AudioSessionControl control, AudioSession info)
    {
        internal AudioSessionControl Control { get; } = control;
        internal AudioSession Info { get; set; } = info;
        internal bool HasMeter { get; set; } = true;
    }

    private sealed class SessionEvents(WindowsAudioEngine engine, Endpoint endpoint, Session session) : IAudioSessionEventsHandler
    {
        private void Queue(Action action) => engine.Post(() =>
        {
            if (endpoint.Sessions.TryGetValue(session.Info.Id, out var current) && current == session)
                action();
        });

        public void OnVolumeChanged(float volume, bool muted) =>
            Queue(() => engine.RaiseSessionVolume(new(session.Info.Id, new(volume, muted))));

        public void OnStateChanged(NativeSessionState state) => Queue(() =>
        {
            if (state == NativeSessionState.AudioSessionStateExpired)
                engine.RemoveSession(endpoint, session, AudioSessionChangeKind.Expired);
            else
            {
                session.Info = session.Info with { State = (AudioSessionState)state };
                engine.RaiseSession(new(AudioSessionChangeKind.StateChanged, session.Info));
            }
        });

        public void OnSessionDisconnected(AudioSessionDisconnectReason reason) =>
            Queue(() => engine.RemoveSession(endpoint, session, AudioSessionChangeKind.Disconnected));

        public void OnDisplayNameChanged(string displayName) =>
            Queue(() => session.Info = session.Info with { DisplayName = DisplayName(displayName, session.Info.ProcessName) });

        public void OnIconPathChanged(string iconPath) =>
            Queue(() => session.Info = session.Info with { IconPath = IconPath(iconPath) });

        public void OnChannelVolumeChanged(uint channelCount, nint newVolumes, uint channelIndex) { }
        public void OnGroupingParamChanged(ref Guid groupingId) { }
    }
}
