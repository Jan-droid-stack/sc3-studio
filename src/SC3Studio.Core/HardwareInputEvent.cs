namespace SC3Studio.Core;

public sealed record HardwareInputEvent(ControlId ControlId, int RawValue, DateTimeOffset Timestamp);
