using SC3Studio.Audio;
using Xunit;

namespace SC3Studio.Tests;

public sealed class FakeAudioEngineTests
{
    private static readonly AudioDevice Speakers = new("speakers", "Speakers", AudioFlow.Render, AudioDeviceState.Active, AudioRole.None);
    private static readonly AudioDevice Microphone = new("microphone", "Microphone", AudioFlow.Capture, AudioDeviceState.Active, AudioRole.None);

    [Fact]
    public async Task DevicesReportDefaultChangesAndReturnAfterReconnect()
    {
        await using var engine = new FakeAudioEngine();
        var changes = new List<AudioDeviceChange>();
        engine.DevicesChanged += (_, change) => changes.Add(change);

        await engine.AddDeviceAsync(Speakers);
        await engine.AddDeviceAsync(Microphone);
        await engine.SimulateDefaultChangeAsync(AudioFlow.Render, AudioRole.Multimedia, Speakers.Id);
        await engine.SimulateDefaultChangeAsync(AudioFlow.Capture, AudioRole.Communications, Microphone.Id);
        Assert.Equal(AudioRole.Multimedia, (await engine.GetDevicesAsync()).Single(device => device.Id == Speakers.Id).DefaultRoles);

        await engine.SetDeviceStateAsync(Speakers.Id, AudioDeviceState.Unplugged);
        Assert.Equal(Microphone.Id, Assert.Single(await engine.GetDevicesAsync()).Id);
        Assert.Null(await engine.GetEndpointVolumeAsync(Speakers.Id));

        await engine.SetDeviceStateAsync(Speakers.Id, AudioDeviceState.Active);
        Assert.Contains(await engine.GetDevicesAsync(), device => device.Id == Speakers.Id && !device.IsDefault);
        Assert.NotNull(await engine.GetEndpointVolumeAsync(Speakers.Id));

        await engine.RemoveDeviceAsync(Speakers.Id);
        Assert.Equal(Microphone.Id, Assert.Single(await engine.GetDevicesAsync()).Id);
        Assert.Equal(
            [
                new(AudioDeviceChangeKind.Added, Speakers.Id, AudioDeviceState.Active, AudioFlow.Render),
                new(AudioDeviceChangeKind.Added, Microphone.Id, AudioDeviceState.Active, AudioFlow.Capture),
                new(AudioDeviceChangeKind.DefaultChanged, Speakers.Id, Flow: AudioFlow.Render, Role: AudioRole.Multimedia),
                new(AudioDeviceChangeKind.DefaultChanged, Microphone.Id, Flow: AudioFlow.Capture, Role: AudioRole.Communications),
                new(AudioDeviceChangeKind.StateChanged, Speakers.Id, AudioDeviceState.Unplugged, AudioFlow.Render),
                new(AudioDeviceChangeKind.DefaultChanged, null, Flow: AudioFlow.Render, Role: AudioRole.Multimedia),
                new(AudioDeviceChangeKind.StateChanged, Speakers.Id, AudioDeviceState.Active, AudioFlow.Render),
                new(AudioDeviceChangeKind.Removed, Speakers.Id, Flow: AudioFlow.Render)
            ], changes);
    }

    [Fact]
    public async Task SessionsGroupByProcessAndDisappearWhenExpiredOrDisconnected()
    {
        await using var engine = new FakeAudioEngine();
        await engine.AddDeviceAsync(Speakers);
        var changes = new List<AudioSessionChange>();
        engine.SessionsChanged += (_, change) => changes.Add(change);

        var first = Session("first");
        var second = Session("second") with { ProcessId = 24, ProcessName = "discord" };
        var system = Session("system") with { ProcessId = 0, ProcessName = "System Sounds", IsSystemSounds = true };
        await engine.AddSessionAsync(first);
        await engine.AddSessionAsync(second);
        await engine.AddSessionAsync(system);

        var groups = await engine.GetSessionGroupsAsync(Speakers.Id);
        Assert.Collection(groups,
            group => Assert.Equal([first, second], group.Sessions),
            group =>
            {
                Assert.True(group.IsSystemSounds);
                Assert.Equal(system, Assert.Single(group.Sessions));
            });

        await engine.ExpireSessionAsync(first.Id);
        Assert.Null(await engine.GetSessionVolumeAsync(first.Id));
        Assert.False(await engine.SetSessionMuteAsync(first.Id, true));
        await engine.RemoveDeviceAsync(Speakers.Id);
        Assert.Empty(await engine.GetSessionGroupsAsync(Speakers.Id));

        Assert.Equal(
            [
                new(AudioSessionChangeKind.Added, first),
                new(AudioSessionChangeKind.Added, second),
                new(AudioSessionChangeKind.Added, system),
                new(AudioSessionChangeKind.Expired, first with { State = AudioSessionState.Expired }),
                new(AudioSessionChangeKind.Disconnected, second),
                new(AudioSessionChangeKind.Disconnected, system)
            ], changes);
    }

    [Fact]
    public async Task EndpointAndSessionVolumeRoundTripWithClampingAndMuteEvents()
    {
        await using var engine = new FakeAudioEngine();
        await engine.AddDeviceAsync(Speakers);
        var session = Session("first");
        await engine.AddSessionAsync(session);
        var endpointChanges = new List<EndpointVolumeChange>();
        var sessionChanges = new List<SessionVolumeChange>();
        engine.EndpointVolumeChanged += (_, change) => endpointChanges.Add(change);
        engine.SessionVolumeChanged += (_, change) => sessionChanges.Add(change);

        Assert.True(await engine.SetEndpointVolumeAsync(Speakers.Id, 0.4f));
        Assert.True(await engine.SetEndpointVolumeAsync(Speakers.Id, 1.8f));
        Assert.True(await engine.SetEndpointMuteAsync(Speakers.Id, true));
        Assert.Equal(new AudioVolume(1f, true), await engine.GetEndpointVolumeAsync(Speakers.Id));

        Assert.True(await engine.SetSessionVolumeAsync(session.Id, 0.5f));
        Assert.True(await engine.SetSessionVolumeAsync(session.Id, -0.5f));
        Assert.True(await engine.SetSessionMuteAsync(session.Id, true));
        Assert.Equal(new AudioVolume(0f, true), await engine.GetSessionVolumeAsync(session.Id));

        Assert.Equal(
            [new(Speakers.Id, new(0.4f, false)), new(Speakers.Id, new(1f, false)), new(Speakers.Id, new(1f, true))],
            endpointChanges);
        Assert.Equal(
            [new(session.Id, new(0.5f, false)), new(session.Id, new(0f, false)), new(session.Id, new(0f, true))],
            sessionChanges);
    }

    [Fact]
    public async Task MeterUsesOneTimerOnlyWhileSubscribedAndSamplesOnTheEventWorker()
    {
        var clock = new ManualTimeProvider();
        var interval = TimeSpan.FromMilliseconds(20);
        await using var engine = new FakeAudioEngine(interval, clock);
        int deviceEventThread = 0;
        engine.DevicesChanged += (_, _) => deviceEventThread = Environment.CurrentManagedThreadId;
        await engine.AddDeviceAsync(Speakers);
        var session = Session("first");
        await engine.AddSessionAsync(session);
        await engine.SetPeakAsync(Speakers.Id, 0.3f);
        await engine.SetPeakAsync(session.Id, 0.7f);

        var firstSamples = new List<IReadOnlyList<AudioPeak>>();
        var secondSamples = new List<IReadOnlyList<AudioPeak>>();
        int meterEventThread = 0;
        EventHandler<IReadOnlyList<AudioPeak>> first = (_, sample) => firstSamples.Add(sample);
        EventHandler<IReadOnlyList<AudioPeak>> second = (_, sample) =>
        {
            secondSamples.Add(sample);
            meterEventThread = Environment.CurrentManagedThreadId;
        };

        Assert.Empty(clock.Timers);
        engine.PeaksChanged += first;
        engine.PeaksChanged += second;
        var timer = Assert.Single(clock.Timers);
        Assert.Equal(interval, timer.DueTime);
        Assert.Equal(interval, timer.Period);

        timer.Tick();
        await engine.GetDevicesAsync();
        Assert.Equal([new(Speakers.Id, null, 0.3f), new(Speakers.Id, session.Id, 0.7f)], Assert.Single(firstSamples));
        Assert.Single(secondSamples);
        Assert.Equal(deviceEventThread, meterEventThread);

        engine.PeaksChanged -= first;
        Assert.False(timer.Disposed);
        timer.Tick();
        await engine.GetDevicesAsync();
        Assert.Single(firstSamples);
        Assert.Equal(2, secondSamples.Count);

        engine.PeaksChanged -= second;
        Assert.True(timer.Disposed);
        timer.Tick(); // Simulate a callback already queued when the timer was disposed.
        await engine.GetDevicesAsync();
        Assert.Equal(2, secondSamples.Count);

        engine.PeaksChanged += second;
        var restarted = clock.Timers[1];
        Assert.False(restarted.Disposed);
        await engine.DisposeAsync();
        Assert.True(restarted.Disposed);
    }

    [Fact]
    public async Task DisposeTwiceIsSafeAndClosesTheWorker()
    {
        var engine = new FakeAudioEngine();
        await Task.WhenAll(engine.DisposeAsync().AsTask(), engine.DisposeAsync().AsTask());
        await Assert.ThrowsAsync<ObjectDisposedException>(() => engine.GetDevicesAsync());
    }

    private static AudioSession Session(string id) =>
        new(new(Speakers.Id, id), 12, "Discord", "Discord", null, AudioSessionState.Active, false);

    private sealed class ManualTimeProvider : TimeProvider
    {
        internal List<ManualTimer> Timers { get; } = new();

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = new ManualTimer(callback, state, dueTime, period);
            Timers.Add(timer);
            return timer;
        }
    }

    private sealed class ManualTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period) : ITimer
    {
        internal TimeSpan DueTime { get; } = dueTime;
        internal TimeSpan Period { get; } = period;
        internal bool Disposed { get; private set; }

        internal void Tick() => callback(state);
        public bool Change(TimeSpan dueTime, TimeSpan period) => throw new NotSupportedException();
        public void Dispose() => Disposed = true;

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}
