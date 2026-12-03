namespace SC3Studio.Audio;

public sealed class FakeAudioEngine(TimeSpan? meterInterval = null, TimeProvider? timeProvider = null)
    : AudioEngine(meterInterval, timeProvider, useMta: false)
{
    private readonly Dictionary<string, Endpoint> endpoints = new(StringComparer.Ordinal);
    private readonly Dictionary<AudioSessionId, Session> sessions = new();

    public override Task<IReadOnlyList<AudioDevice>> GetDevicesAsync() =>
        InvokeAsync<IReadOnlyList<AudioDevice>>(() =>
            endpoints.Values.Select(endpoint => endpoint.Info).Where(device => device.State == AudioDeviceState.Active).ToArray());

    public Task AddDeviceAsync(AudioDevice device, AudioVolume initialVolume = default, EndpointDbRange? dbRange = null) => InvokeAsync(() =>
    {
        if (dbRange is { } range && (!float.IsFinite(range.MinDb) || !float.IsFinite(range.MaxDb) ||
            range.MaxDb <= range.MinDb || !float.IsFinite(range.IncrementDb) || range.IncrementDb < 0))
            throw new ArgumentOutOfRangeException(nameof(dbRange));
        endpoints.Add(device.Id, new Endpoint(device,
            initialVolume with { Volume = AudioVolume.Clamp(initialVolume.Volume) }, dbRange));
        RaiseDevice(new(AudioDeviceChangeKind.Added, device.Id, device.State, device.Flow));
        return true;
    });

    public Task RemoveDeviceAsync(string endpointId) => InvokeAsync(() =>
    {
        if (endpoints.Remove(endpointId, out var endpoint))
        {
            DisconnectSessions(endpointId);
            RaiseDevice(new(AudioDeviceChangeKind.Removed, endpointId, Flow: endpoint.Info.Flow));
            ClearDefaults(endpoint.Info);
        }
        return true;
    });

    public Task SetDeviceStateAsync(string endpointId, AudioDeviceState state) => InvokeAsync(() =>
    {
        if (endpoints.TryGetValue(endpointId, out var endpoint) && endpoint.Info.State != state)
        {
            var previous = endpoint.Info;
            endpoint.Info = previous with { State = state };
            if (state != AudioDeviceState.Active)
            {
                endpoint.Info = endpoint.Info with { DefaultRoles = AudioRole.None };
                DisconnectSessions(endpointId);
            }
            RaiseDevice(new(AudioDeviceChangeKind.StateChanged, endpointId, state, previous.Flow));
            if (state != AudioDeviceState.Active)
                ClearDefaults(previous);
        }
        return true;
    });

    public Task SimulateDefaultChangeAsync(AudioFlow flow, AudioRole role, string? endpointId) => InvokeAsync(() =>
    {
        if (role is not (AudioRole.Console or AudioRole.Multimedia or AudioRole.Communications))
            throw new ArgumentOutOfRangeException(nameof(role));
        if (endpointId is not null && ActiveEndpoint(endpointId)?.Info.Flow != flow)
            throw new ArgumentException("The default must be an active endpoint of the requested flow.", nameof(endpointId));

        foreach (var endpoint in endpoints.Values.Where(endpoint => endpoint.Info.Flow == flow))
        {
            var roles = endpoint.Info.DefaultRoles & ~role;
            if (endpoint.Info.Id == endpointId)
                roles |= role;
            endpoint.Info = endpoint.Info with { DefaultRoles = roles };
        }
        RaiseDevice(new(AudioDeviceChangeKind.DefaultChanged, endpointId, Flow: flow, Role: role));
        return true;
    });

    public override Task<AudioVolume?> GetEndpointVolumeAsync(string endpointId) =>
        InvokeAsync(() => ActiveEndpoint(endpointId)?.Volume);

    public override Task<EndpointVolumeState?> GetEndpointVolumeStateAsync(string endpointId) =>
        InvokeAsync<EndpointVolumeState?>(() => ActiveEndpoint(endpointId) is { } endpoint
            ? new(endpoint.Volume, endpoint.Decibels, endpoint.Range) : null);

    public override Task<bool> SetEndpointVolumeAsync(string endpointId, float volume) =>
        ChangeEndpointVolume(endpointId, endpoint => endpoint.Volume with { Volume = AudioVolume.Clamp(volume) });

    public override Task<bool> SetEndpointVolumeDbAsync(string endpointId, float decibels) =>
        float.IsFinite(decibels)
            ? ChangeEndpointVolume(endpointId, endpoint => endpoint.Volume with { Volume = endpoint.ToScalar(decibels) })
            : Task.FromResult(false);

    public override Task<bool> SetEndpointMuteAsync(string endpointId, bool muted) =>
        ChangeEndpointVolume(endpointId, endpoint => endpoint.Volume with { Muted = muted });

    public override Task<IReadOnlyList<AudioSessionGroup>> GetSessionGroupsAsync(string endpointId) =>
        InvokeAsync(() => AudioSessionGroup.From(sessions.Values.Select(session => session.Info)
            .Where(session => session.Id.EndpointId == endpointId)));

    public Task AddSessionAsync(AudioSession session, AudioVolume initialVolume = default) => InvokeAsync(() =>
    {
        if (ActiveEndpoint(session.Id.EndpointId)?.Info.Flow != AudioFlow.Render || session.State == AudioSessionState.Expired)
            throw new ArgumentException("A live session requires an active render endpoint.", nameof(session));

        sessions.Add(session.Id, new Session(session, initialVolume with { Volume = AudioVolume.Clamp(initialVolume.Volume) }));
        RaiseSession(new(AudioSessionChangeKind.Added, session));
        return true;
    });

    public Task ExpireSessionAsync(AudioSessionId sessionId) => InvokeAsync(() =>
        RemoveSession(sessionId, AudioSessionChangeKind.Expired));

    public Task DisconnectSessionAsync(AudioSessionId sessionId) => InvokeAsync(() =>
        RemoveSession(sessionId, AudioSessionChangeKind.Disconnected));

    public override Task<AudioVolume?> GetSessionVolumeAsync(AudioSessionId session) =>
        InvokeAsync(() => sessions.GetValueOrDefault(session)?.Volume);

    public override Task<bool> SetSessionVolumeAsync(AudioSessionId session, float volume) =>
        ChangeSessionVolume(session, current => current with { Volume = AudioVolume.Clamp(volume) });

    public override Task<bool> SetSessionMuteAsync(AudioSessionId session, bool muted) =>
        ChangeSessionVolume(session, current => current with { Muted = muted });

    public Task SetPeakAsync(string endpointId, float level) => InvokeAsync(() =>
    {
        endpoints[endpointId].Level = AudioVolume.Clamp(level);
        return true;
    });

    public Task SetPeakAsync(AudioSessionId sessionId, float level) => InvokeAsync(() =>
    {
        sessions[sessionId].Level = AudioVolume.Clamp(level);
        return true;
    });

    private protected override IReadOnlyList<AudioPeak> ReadPeaks() => endpoints.Values
        .Where(endpoint => endpoint.Info.State == AudioDeviceState.Active)
        .Select(endpoint => new AudioPeak(endpoint.Info.Id, null, endpoint.Level))
        .Concat(sessions.Values.Select(session => new AudioPeak(session.Info.Id.EndpointId, session.Info.Id, session.Level)))
        .ToArray();

    private protected override void ReleaseResources()
    {
        sessions.Clear();
        endpoints.Clear();
    }

    private Endpoint? ActiveEndpoint(string id) =>
        endpoints.TryGetValue(id, out var endpoint) && endpoint.Info.State == AudioDeviceState.Active ? endpoint : null;

    private void ClearDefaults(AudioDevice device)
    {
        foreach (var role in new[] { AudioRole.Console, AudioRole.Multimedia, AudioRole.Communications })
        {
            if (device.DefaultRoles.HasFlag(role))
                RaiseDevice(new(AudioDeviceChangeKind.DefaultChanged, null, Flow: device.Flow, Role: role));
        }
    }

    private Task<bool> ChangeEndpointVolume(string id, Func<Endpoint, AudioVolume> change) => InvokeAsync(() =>
    {
        if (ActiveEndpoint(id) is not { } endpoint)
            return false;
        var volume = change(endpoint);
        if (endpoint.Volume != volume)
        {
            endpoint.Volume = volume;
            RaiseEndpointVolume(new(id, volume));
        }
        return true;
    });

    private Task<bool> ChangeSessionVolume(AudioSessionId id, Func<AudioVolume, AudioVolume> change) => InvokeAsync(() =>
    {
        if (!sessions.TryGetValue(id, out var session))
            return false;
        var volume = change(session.Volume);
        if (session.Volume != volume)
        {
            session.Volume = volume;
            RaiseSessionVolume(new(id, volume));
        }
        return true;
    });

    private void DisconnectSessions(string endpointId)
    {
        foreach (var id in sessions.Keys.Where(id => id.EndpointId == endpointId).ToArray())
            RemoveSession(id, AudioSessionChangeKind.Disconnected);
    }

    private bool RemoveSession(AudioSessionId id, AudioSessionChangeKind kind)
    {
        if (!sessions.Remove(id, out var session))
            return false;
        var info = kind == AudioSessionChangeKind.Expired ? session.Info with { State = AudioSessionState.Expired } : session.Info;
        RaiseSession(new(kind, info));
        return true;
    }

    private sealed class Endpoint(AudioDevice info, AudioVolume volume, EndpointDbRange? dbRange)
    {
        internal AudioDevice Info { get; set; } = info;
        internal AudioVolume Volume { get; set; } = volume;
        internal float Level { get; set; }
        internal EndpointDbRange Range { get; } = dbRange ?? new(-96, 0, 0);

        // Keep the original amplitude mapping for default fake devices.
        internal float Decibels => Range.Snap(dbRange is not null
            ? Range.MinDb + (double)Volume.Volume * (Range.MaxDb - (double)Range.MinDb)
            : 20 * Math.Log10(Volume.Volume));

        internal float ToScalar(float decibels)
        {
            float snapped = Range.Snap(decibels);
            if (dbRange is not null)
                return (float)((snapped - (double)Range.MinDb) / (Range.MaxDb - (double)Range.MinDb));
            return snapped == Range.MinDb ? 0 : (float)Math.Pow(10, snapped / 20d);
        }
    }

    private sealed class Session(AudioSession info, AudioVolume volume)
    {
        internal AudioSession Info { get; } = info;
        internal AudioVolume Volume { get; set; } = volume;
        internal float Level { get; set; }
    }
}
