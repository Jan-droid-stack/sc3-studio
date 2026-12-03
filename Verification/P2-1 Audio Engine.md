# P2-1: audio engine

Commit `26c4294`, 2026-12-03. Design: [ARCHITECTURE.md](../ARCHITECTURE.md).

## What was built

A UI-free audio engine in `src/SC3Studio.Audio/` on standard Windows Core Audio through NAudio. It never changes the Windows default device and sends nothing device-specific to the SC3.

- Interfaces: `IAudioDeviceService` (list devices, device changes), `IEndpointVolume` (read and set endpoint volume and mute), `IAudioSessionService` (per-app sessions grouped by process, session volume and mute), `IMeterService` (peak levels), and `IAudioEngine`, which combines them and adds `Faulted`.
- `WindowsAudioEngine`: all COM objects are created, used and released on one MTA background worker thread. Events fire on that thread. Volume is clamped to 0..1 (NaN is rejected).
- One shared meter timer that runs only while someone is subscribed to `PeaksChanged`.
- Vanished devices and sessions are reported through `Faulted` and removed, not thrown. Event handlers and COM callbacks are unregistered and disposed when an endpoint or session goes away and on engine disposal.
- `FakeAudioEngine`: in-memory engine for tests and UI work.

## Verification

Reviewed by Claude outside the Codex sandbox: threading, COM lifetime, event unregistering, meter timer and error handling matched the brief. No network calls, no default-device changes.

| Command | Result |
| --- | --- |
| `dotnet build SC3Studio.slnx -c Debug` (bin/obj deleted first) | 0 warnings, 0 errors |
| `dotnet test SC3Studio.slnx -c Debug` | 21 passed, 0 failed |

## Not verified

- Physical unplug and replug of a real device.
- Live creation and expiry of app audio sessions.
- Real volume writes on real devices (tests do not touch them).
- External volume change notifications from Windows.
- Long-running behaviour (leaks over hours) and meter load with many sessions.

[Verification index](Verification%20Index.md) · [Development timeline](../Changelog/Development%20Timeline.md) · [Work queue](../WORK_QUEUE.md)
