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
| SC3Studio.Audio | Placeholder for Windows audio devices, sessions, and meters. |
| SC3Studio.App | WPF shell with an empty main window for the future MVVM UI. |
| SC3Studio.Diagnostics | Console stub for the hardware discovery utility. |
| SC3Studio.Tests | xUnit tests for mock connection, input, disconnection, and disposal. |

## Rules

- Hardware, audio and UI live in separate projects.
- Device I/O is asynchronous, with error handling and automatic reconnect.
- Settings and structured logs are stored locally.
- No admin rights unless truly needed.
