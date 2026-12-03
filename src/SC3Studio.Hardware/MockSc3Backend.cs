using SC3Studio.Core;

namespace SC3Studio.Hardware;

/// <summary>Simulates a fader and a pad on demand, in memory.</summary>
/// <remarks>Events run synchronously on the calling thread.</remarks>
public sealed class MockSc3Backend : ISc3Backend
{
    private readonly Lock gate = new();
    private DeviceConnectionState state = DeviceConnectionState.Disconnected;
    private bool disposed;

    public event EventHandler<DeviceConnectionState>? ConnectionStateChanged;
    public event EventHandler<HardwareInputEvent>? InputReceived;

    public Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(disposed, this);
            SetConnectionState(DeviceConnectionState.Connected);
        }

        return Task.CompletedTask;
    }

    public Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        lock (gate)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SetConnectionState(DeviceConnectionState.Disconnected);
        }

        return Task.CompletedTask;
    }

    /// <summary>Emits a simulated fader position from 0 to 100 while connected.</summary>
    public void SimulateFaderMove(int position)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(position);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(position, 100);
        EmitInput(ControlId.Fader1, position);
    }

    /// <summary>Emits 1 for a simulated pad press or 0 for a release while connected.</summary>
    public void SimulatePad(bool pressed)
    {
        EmitInput(ControlId.Pad1, pressed ? 1 : 0);
    }

    public void Dispose()
    {
        lock (gate)
        {
            disposed = true;
            SetConnectionState(DeviceConnectionState.Disconnected);
        }
    }

    private void SetConnectionState(DeviceConnectionState nextState)
    {
        if (state == nextState)
            return;

        state = nextState;
        ConnectionStateChanged?.Invoke(this, state);
    }

    private void EmitInput(ControlId controlId, int rawValue)
    {
        lock (gate)
        {
            if (state == DeviceConnectionState.Connected)
                InputReceived?.Invoke(this, new HardwareInputEvent(controlId, rawValue, DateTimeOffset.UtcNow));
        }
    }
}
