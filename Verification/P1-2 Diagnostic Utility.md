# P1-2: diagnostic utility

Commit `cb5287f`, 2026-12-03.

## What was built

A console tool in `SC3Studio.Diagnostics` with two commands: `inventory` (HID and audio endpoint list, using HidSharp, WMI with a Configuration Manager fallback) and `capture` (HID input reports through a shared `GENERIC_READ` handle, plus optional shared-mode WASAPI capture that stores RMS and frequency peaks only, never raw audio). Output is a zip in `logs\` (git-ignored). New packages: HidSharp 2.6.4, NAudio 3.3.0, System.Management 11.0.0.

It only reads. It sends no output or feature reports and no vendor commands, and changes no device or Windows audio setting.

## How it was verified

```powershell
dotnet test SC3Studio.slnx -c Debug
dotnet run --project .\src\SC3Studio.Diagnostics\SC3Studio.Diagnostics.csproj -- inventory
```

- Commit message: 15 tests pass (new `DiagnosticDataTests`).
- The tool was then run on Jan's real SC3 for [P1-3](P1-3%20Hardware%20Test%20Run.md); `inventory` found the device and `capture --audio` ran for 158.6 s.

## Not verified

- HID capture never received a report on the real device, so the report-logging path was never exercised with real data.
- The audio analysis (RMS and frequency peaks) was not checked against a known test signal.
- Only one SC3 and one PC were used.

[Verification index](Verification%20Index.md) · [Development timeline](../Changelog/Development%20Timeline.md) · [Hardware research](../HARDWARE_RESEARCH.md)
