using SC3Studio.Core;
using SC3Studio.Hardware;
using Xunit;

namespace SC3Studio.Tests;

public sealed class MockSc3BackendTests
{
    [Fact]
    public async Task ConnectRaisesStateChange()
    {
        using ISc3Backend backend = new MockSc3Backend();
        var states = new List<DeviceConnectionState>();
        backend.ConnectionStateChanged += (_, state) => states.Add(state);

        await backend.ConnectAsync(TestContext.Current.CancellationToken);

        Assert.Equal(DeviceConnectionState.Connected, Assert.Single(states));
    }

    [Fact]
    public async Task ConnectedMockEmitsFaderAndPadInput()
    {
        using var backend = new MockSc3Backend();
        var inputs = new List<HardwareInputEvent>();
        backend.InputReceived += (_, input) => inputs.Add(input);
        await backend.ConnectAsync(TestContext.Current.CancellationToken);

        var started = DateTimeOffset.UtcNow;
        backend.SimulateFaderMove(42);
        backend.SimulatePad(pressed: true);
        backend.SimulatePad(pressed: false);
        var finished = DateTimeOffset.UtcNow;

        Assert.Collection(inputs,
            input => Assert.Equal((ControlId.Fader1, 42), (input.ControlId, input.RawValue)),
            input => Assert.Equal((ControlId.Pad1, 1), (input.ControlId, input.RawValue)),
            input => Assert.Equal((ControlId.Pad1, 0), (input.ControlId, input.RawValue)));
        Assert.All(inputs, input => Assert.InRange(input.Timestamp, started, finished));
    }

    [Fact]
    public async Task DisconnectStopsInput()
    {
        using var backend = new MockSc3Backend();
        var states = new List<DeviceConnectionState>();
        var inputs = new List<HardwareInputEvent>();
        backend.ConnectionStateChanged += (_, state) => states.Add(state);
        backend.InputReceived += (_, input) => inputs.Add(input);
        await backend.ConnectAsync(TestContext.Current.CancellationToken);
        backend.SimulateFaderMove(42);

        await backend.DisconnectAsync(TestContext.Current.CancellationToken);
        backend.SimulateFaderMove(100);
        backend.SimulatePad(pressed: true);

        Assert.Equal([DeviceConnectionState.Connected, DeviceConnectionState.Disconnected], states);
        Assert.Equal(42, Assert.Single(inputs).RawValue);
    }

    [Fact]
    public async Task DisposeTwiceIsSafe()
    {
        using var backend = new MockSc3Backend();
        var states = new List<DeviceConnectionState>();
        backend.ConnectionStateChanged += (_, state) => states.Add(state);
        await backend.ConnectAsync(TestContext.Current.CancellationToken);

        backend.Dispose();
        backend.Dispose();

        Assert.Equal([DeviceConnectionState.Connected, DeviceConnectionState.Disconnected], states);
    }
}
