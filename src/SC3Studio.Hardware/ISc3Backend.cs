using SC3Studio.Core;

namespace SC3Studio.Hardware;

public interface ISc3Backend : IDisposable
{
    event EventHandler<DeviceConnectionState>? ConnectionStateChanged;
    event EventHandler<HardwareInputEvent>? InputReceived;

    Task ConnectAsync(CancellationToken cancellationToken = default);
    Task DisconnectAsync(CancellationToken cancellationToken = default);
}
