# P1-1: solution skeleton

Commit `2a45ee9`, 2026-12-03.

## What was built

Six projects: `SC3Studio.Core`, `SC3Studio.Hardware` (HidSharp 2.6.4), `SC3Studio.Audio` (NAudio 3.3.0), `SC3Studio.App` (WPF), `SC3Studio.Diagnostics` and `SC3Studio.Tests` (xUnit v3 4.0.3). The hardware project only has a simulated backend (`MockSc3Backend`), so the app can run without the SC3. No real HID code yet.

## How it was verified

From the repository root in PowerShell (commands from the [README](../README.md)):

```powershell
dotnet build SC3Studio.slnx -c Debug
dotnet test SC3Studio.slnx -c Debug
```

Result recorded in the commit message: 4 tests, all passing (mock backend tests in `tests/SC3Studio.Tests/MockSc3BackendTests.cs`).

## Not verified

- No real SC3 involved; the mock backend only shows the code works against itself.
- The WPF window was only a placeholder; no UI was checked.
- Build and test output was not saved, only the commit message count.

[Verification index](Verification%20Index.md) · [Development timeline](../Changelog/Development%20Timeline.md) · [Architecture](../ARCHITECTURE.md)
