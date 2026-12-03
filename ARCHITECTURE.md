# Architecture

Status: planned. Filled in as the solution skeleton (P1-1) lands.

## Stack

- Windows 11, C#, .NET 10, WPF with MVVM.
- NAudio for Core Audio and WASAPI (devices, sessions, meters).
- HidSharp for HID access.

## Planned projects

| Project | Responsibility |
| --- | --- |
| SC3Studio.Core | Shared models, settings, logging, volume curves. No hardware or UI references. |
| SC3Studio.Hardware | SC3 device access over HID, plus a mock backend with the same interface. |
| SC3Studio.Audio | Windows audio: devices, per-application sessions, meters, later DSP. |
| SC3Studio.App | WPF user interface (MVVM). |
| SC3Studio.Diagnostics | Read-only console utility for hardware discovery. |
| SC3Studio.Tests | Unit and integration tests. |

## Rules

- Hardware, audio and UI live in separate projects.
- Device I/O is asynchronous, with error handling and automatic reconnect.
- Settings and structured logs are stored locally.
- No admin rights unless truly needed.
