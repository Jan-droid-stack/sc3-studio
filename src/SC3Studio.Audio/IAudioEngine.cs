namespace SC3Studio.Audio;

public interface IAudioDeviceService
{
    Task<IReadOnlyList<AudioDevice>> GetDevicesAsync();
    event EventHandler<AudioDeviceChange>? DevicesChanged;
}

public interface IEndpointVolume
{
    // Reading or writing an endpoint starts watching it, including after reconnect.
    Task<AudioVolume?> GetEndpointVolumeAsync(string endpointId);
    Task<EndpointVolumeState?> GetEndpointVolumeStateAsync(string endpointId);
    Task<bool> SetEndpointVolumeAsync(string endpointId, float volume);
    Task<bool> SetEndpointVolumeDbAsync(string endpointId, float decibels);
    Task<bool> SetEndpointMuteAsync(string endpointId, bool muted);
    event EventHandler<EndpointVolumeChange>? EndpointVolumeChanged;
}

public interface IAudioSessionService
{
    // Listing a render endpoint starts watching its sessions, including after reconnect.
    Task<IReadOnlyList<AudioSessionGroup>> GetSessionGroupsAsync(string endpointId);
    Task<AudioVolume?> GetSessionVolumeAsync(AudioSessionId session);
    Task<bool> SetSessionVolumeAsync(AudioSessionId session, float volume);
    Task<bool> SetSessionMuteAsync(AudioSessionId session, bool muted);
    event EventHandler<AudioSessionChange>? SessionsChanged;
    event EventHandler<SessionVolumeChange>? SessionVolumeChanged;
}

public interface IMeterService
{
    // The first handler starts sampling. Removing the last handler stops sampling.
    event EventHandler<IReadOnlyList<AudioPeak>> PeaksChanged;
}

/// <summary>
/// Events run serially on the engine's background worker. Marshal to the UI as needed.
/// Handlers can enqueue engine calls and should return without waiting synchronously.
/// </summary>
public interface IAudioEngine : IAudioDeviceService, IEndpointVolume, IAudioSessionService, IMeterService, IAsyncDisposable
{
    event EventHandler<AudioFault>? Faulted;
}

public enum AudioFlow { Render, Capture }

[Flags]
public enum AudioRole { None = 0, Console = 1, Multimedia = 2, Communications = 4 }

[Flags]
public enum AudioDeviceState { Active = 1, Disabled = 2, NotPresent = 4, Unplugged = 8 }

public sealed record AudioDevice(string Id, string FriendlyName, AudioFlow Flow, AudioDeviceState State, AudioRole DefaultRoles)
{
    public bool IsDefault => DefaultRoles != AudioRole.None;
}

public enum AudioDeviceChangeKind { Added, Removed, StateChanged, DefaultChanged }

public sealed record AudioDeviceChange(
    AudioDeviceChangeKind Kind, string? EndpointId, AudioDeviceState? State = null,
    AudioFlow? Flow = null, AudioRole Role = AudioRole.None);

public readonly record struct AudioVolume(float Volume, bool Muted)
{
    internal static float Clamp(float volume)
    {
        if (float.IsNaN(volume))
            throw new ArgumentOutOfRangeException(nameof(volume), "Volume cannot be NaN.");
        return Math.Clamp(volume, 0f, 1f);
    }
}

public sealed record EndpointVolumeChange(string EndpointId, AudioVolume Volume);

public readonly record struct EndpointDbRange(float MinDb, float MaxDb, float IncrementDb)
{
    public float Snap(double decibels)
    {
        double clamped = Math.Clamp(decibels, MinDb, MaxDb);
        if (IncrementDb > 0 && clamped > MinDb && clamped < MaxDb)
            clamped = MinDb + Math.Round((clamped - MinDb) / IncrementDb) * IncrementDb;
        return (float)Math.Clamp(clamped, MinDb, MaxDb);
    }
}

public readonly record struct EndpointVolumeState(AudioVolume Volume, float Decibels, EndpointDbRange Range);

public readonly record struct AudioSessionId(string EndpointId, string InstanceId);
public enum AudioSessionState { Inactive, Active, Expired }

public sealed record AudioSession(
    AudioSessionId Id, uint ProcessId, string ProcessName, string DisplayName, string? IconPath,
    AudioSessionState State, bool IsSystemSounds);

public sealed record AudioSessionGroup(string ProcessName, bool IsSystemSounds, IReadOnlyList<AudioSession> Sessions)
{
    internal static IReadOnlyList<AudioSessionGroup> From(IEnumerable<AudioSession> sessions) =>
        sessions.GroupBy(session => session.IsSystemSounds)
            .SelectMany(kind => kind.GroupBy(session => session.ProcessName, StringComparer.OrdinalIgnoreCase)
                .Select(group => new AudioSessionGroup(group.Key, kind.Key, group.ToArray())))
            .OrderBy(group => group.ProcessName, StringComparer.OrdinalIgnoreCase)
            .ToArray();
}

public enum AudioSessionChangeKind { Added, StateChanged, Expired, Disconnected }
public sealed record AudioSessionChange(AudioSessionChangeKind Kind, AudioSession Session);
public sealed record SessionVolumeChange(AudioSessionId SessionId, AudioVolume Volume);

// SessionId is null for endpoint peaks.
public sealed record AudioPeak(string EndpointId, AudioSessionId? SessionId, float Level);

public sealed record AudioFault(string Operation, string? EndpointId, AudioSessionId? SessionId, Exception Error);
