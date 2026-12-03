# SC3 Studio

An unofficial Windows companion app for the FIFINE AmpliGame SC3 USB audio mixer. It is not affiliated with or endorsed by FIFINE.

Documentation: start at [SC3 Studio.md](<SC3 Studio.md>) (also an Obsidian vault home note).

The SC3 hardware stays as it is. The software compensates for the short fader travel with fine digital control, configurable sensitivity and volume curves, per-application volume and microphone processing.

## Status

Phase 1 (hardware discovery) has started. The diagnostic utility collects data for hardware research. See ROADMAP.md and WORK_QUEUE.md.

## Principles

- Everything runs locally. No telemetry, no cloud, nothing leaves the PC.
- The app only claims hardware features that were verified on a real device (see HARDWARE_RESEARCH.md).
- Discovery is read-only: no firmware flashing, no vendor commands, no changes to device settings.
- A mock hardware backend lets the app run without the SC3.

## Build

Requires Windows 11 and the .NET 10 SDK. Run these commands from the repository root in PowerShell.

```powershell
dotnet build SC3Studio.slnx -c Debug
dotnet test SC3Studio.slnx -c Debug
dotnet run --project .\src\SC3Studio.App\SC3Studio.App.csproj
```

## Diagnostic utility

From the repository root in PowerShell, run these commands to inventory devices or capture HID input and audio measurements.

```powershell
dotnet run --project .\src\SC3Studio.Diagnostics\SC3Studio.Diagnostics.csproj -- inventory
dotnet run --project .\src\SC3Studio.Diagnostics\SC3Studio.Diagnostics.csproj -- capture --audio
dotnet run --project .\src\SC3Studio.Diagnostics\SC3Studio.Diagnostics.csproj -- capture --audio --pad-clips
```

During capture, type a label and press Enter before moving a control, then press Enter again to end the segment. Type `q` and press Enter, or press Ctrl+C, to finish. Add `--seconds 30` to stop automatically after 30 seconds.

The utility prints the full path of the archive at the end. By default it lands in `logs\diag-<yyyyMMdd-HHmmss>.zip` under the repository root. Use `--out <dir>` to change the output directory.

`--audio` logs RMS levels and frequency peaks. The summary shows per-segment block counts, maximum and median RMS, counts above -80 dBFS, and the most frequent FFT peak pairs from blocks above that threshold. Add `--pad-clips` to save a native-format WAV for each label containing `pad` (case-insensitive). Each clip starts at the segment marker and lasts up to 10 seconds. The session folder and ZIP both contain the `clip-<n>-<label>.wav` files.

The descriptor hex in the inventory comes from HidSharp's reconstruction of Windows HID metadata.
