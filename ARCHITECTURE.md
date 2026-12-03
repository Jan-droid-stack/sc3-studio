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

The first peak subscriber starts a shared timer at about 30 Hz by default. It samples active endpoints and watched sessions. The last unsubscribe stops sampling. Await `DisposeAsync()` to stop the worker and release audio resources.

## Rules

- Hardware, audio and UI live in separate projects.
- Device I/O is asynchronous, with error handling and automatic reconnect.
- Settings and structured logs are stored locally.
- No admin rights unless truly needed.
