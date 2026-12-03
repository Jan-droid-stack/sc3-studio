# System map

Windows 11, C#, .NET 10, WPF (MVVM). Packages: NAudio (Core Audio, WASAPI), HidSharp (HID). Source of truth for the audio engine details: [ARCHITECTURE.md](../ARCHITECTURE.md).

```mermaid
flowchart LR
    SC3[SC3 device] --> HW[SC3Studio.Hardware<br/>mock backend only]
    SC3 --> WIN[Windows audio]
    WIN --> AUD[SC3Studio.Audio<br/>NAudio engine]
    HW --> CORE[SC3Studio.Core<br/>ids, events, curves, settings, log]
    AUD --> CORE
    CORE --> APP[SC3Studio.App<br/>WPF shell]
    DIAG[SC3Studio.Diagnostics<br/>read-only tool] --> SC3
    TESTS[SC3Studio.Tests] -.-> HW
    TESTS -.-> AUD
```

## Projects

| Project | Role | State |
| --- | --- | --- |
| SC3Studio.Core | Control ids, input events, connection states, fader curves, settings, local log file | Built |
| SC3Studio.Hardware | Backend interface and mock; no real HID code | Built (mock only) |
| SC3Studio.Audio | Devices, volume, app sessions, peak meters; fake engine for tests | Built (P2-1) |
| SC3Studio.App | WPF shell, composition root, mixer view models (`--fake-audio` runs without real audio) | Mixer window built (P2-4, themes in `Themes/`); checked with fake audio only |
| SC3Studio.Diagnostics | Read-only device and capture tool | Built ([Diagnostic Utility](../Reference/Diagnostic%20Utility.md)) |
| SC3Studio.Tests | xUnit tests | Built |

## Threads

The Windows audio backend runs on one background MTA worker. Events (device, volume, session, peak, fault) are raised on the engine worker; UI code must dispatch to the UI thread. Peak sampling runs at about 30 Hz only while someone subscribes.

The app layer sits on the UI thread. `MixerViewModel` and `ChannelViewModel` change bindable state only there: engine events are posted through `IUiDispatcher`, and audio calls are asynchronous and their errors are logged. Meters publish only the latest sample.

## Rules

Hardware, audio and UI stay in separate projects. Device I/O is asynchronous, with error handling and reconnect. No admin rights unless truly needed.

[Home](../SC3%20Studio.md) · [Hardware Safety](Hardware%20Safety.md) · [Local Data and Privacy](Local%20Data%20and%20Privacy.md)
