# Architecture

Status: planned. Filled in as the solution skeleton (P1-1) lands.

## Stack

- Windows 11, C#, .NET 10, WPF with MVVM.
- NAudio for Core Audio and WASAPI (devices, sessions, meters).
- HidSharp for HID access.

## Planned projects

| Project | Responsibility |
| --- | --- |
| SC3Studio.Core | Shared control IDs, input events, and device connection states. |
| SC3Studio.Hardware | Backend interface and an on-demand mock that simulates fader and pad events. |
| SC3Studio.Audio | Windows Core Audio endpoints, volume, application sessions, and peak meters, with an in-memory backend. |
| SC3Studio.App | WPF shell with an empty main window for the future MVVM UI. |
| SC3Studio.Diagnostics | Console stub for the hardware discovery utility. |
| SC3Studio.Tests | xUnit tests for mock connection, input, disconnection, and disposal. |

## Audio engine

`WindowsAudioEngine.CreateAsync()` opens the NAudio backend. `FakeAudioEngine` provides the same interfaces and lets tests simulate audio changes in memory. Device snapshots include the default roles for each active input or output. Reading or setting endpoint volume starts its volume watch. Listing a render endpoint's sessions starts its session watch and returns groups by process name. Watches resume when the same endpoint ID becomes active again.

The Windows backend owns Core Audio objects and callback registrations on one background MTA worker. Both backends raise device, volume, session, peak, and fault events on their engine worker. UI subscribers dispatch to the UI thread and can queue asynchronous engine calls from handlers. Volume events cover both local writes and external changes. Reads and writes for unavailable targets return null or false. Native failures also raise `Faulted`.

`BaseDb` is nullable: null means no base level, and 0 dB is a real level. Settings version 4 stores it; older files with 0 load as null.

Endpoint volume snapshots include the native dB level, minimum, maximum, and increment alongside scalar volume and mute. Master and Mic clamp live dB edits to the endpoint range, reject out-of-range BaseDb edits, and snap accepted dB values to the endpoint increment.

The first peak subscriber starts a shared timer at about 30 Hz by default. It samples active endpoints and watched sessions. The last unsubscribe stops sampling. Await `DisposeAsync()` to stop the worker and release audio resources.

## Curves, settings and logging

Core curves and fine control act only on the app's on-screen faders. The PC cannot read the SC3's physical faders. The UI can send the mapped volume scalar to the audio engine and use the inverse to display external changes.

Active travel maps to `t` from 0 to 1 after removing the end dead zones. Linear uses `t`. Logarithmic uses `(f^(1 - t) - f) / (1 - f)`, where `f = 10^(floorDb/20)` and the default floor is -60 dB. Custom curves interpolate strictly increasing points, scaling each axis from its first and last point to 0 and 1. The curve result scales to the channel's minimum and maximum volume. The inverse uses the inner edges of the dead zones for boundary volumes and for external volumes outside the channel range. Fine steps add or subtract a fixed amount of the volume scalar within the channel limits.

Settings live in `%LOCALAPPDATA%\SC3 Studio\settings.json`. Saves replace the file atomically. Invalid files are preserved as `settings.corrupt-<timestamp>.json` when the filesystem permits the rename. A future settings version stays on disk while the app uses defaults in memory. Default process names are examples. Logs stay in the local `logs` directory as JSON lines, with one previous file kept on rotation. There is no telemetry.

## Mixer view models

`App.xaml.cs` composes the WPF shell with the Windows audio engine, or the in-memory engine with `--fake-audio`. `MixerViewModel` tracks sessions on the selected output. Process assignments are case-insensitive, and a process belongs to at most one channel. A missing preferred device falls back to the Windows default for its flow until the saved ID reappears. Device selection is local to the app.

On-screen volume edits fan out to assigned sessions. A channel with a known volume (saved, set on screen or read from an app) applies it and its mute to new sessions; a channel with no known volume adopts the first session's volume and writes nothing. External volume and mute changes update the channel display without writing back. Channel volumes are saved in settings version 2 (version 1 files still load). The master uses a linear fader and the selected endpoint's volume and mute.

Engine notifications post to the UI dispatcher. The UI consumes the latest pending sample at the configured engine meter rate, using the loudest assigned session per channel. Peaks hold for 1.5 seconds before falling. Settings edits save after one second of inactivity, and shutdown flushes pending edits before disposing the audio worker and logger.

## Profiles

Settings version 5 stores named snapshots of all app channels, Master and Mic alongside the live mixer settings. Fresh settings start with five identical built-in snapshots, and older files get one snapshot named Default. The mixer starts from its live settings and remembers the active profile name. An explicit switch replaces unsaved edits and follows the channel's Default or Custom audio rules. Mixer edits mark the profile as modified until saved or replaced. Custom profiles can be renamed or deleted while at least one profile remains.

## Rules

- Hardware, audio and UI live in separate projects.
- Device I/O is asynchronous, with error handling and automatic reconnect.
- Settings and structured logs are stored locally.
- No admin rights unless truly needed.
