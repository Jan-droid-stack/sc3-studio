# Diagnostic utility

Read-only console tool in `SC3Studio.Diagnostics`. See [P1-2 verification](../Verification/P1-2%20Diagnostic%20Utility.md) for what was checked.

```powershell
dotnet run --project .\src\SC3Studio.Diagnostics\SC3Studio.Diagnostics.csproj -- inventory
```

```powershell
dotnet run --project .\src\SC3Studio.Diagnostics\SC3Studio.Diagnostics.csproj -- capture --audio
```

During capture, type a label and press Enter before moving a control, press Enter again to end the segment, then `q` and Enter (or Ctrl+C) to finish. `--seconds 30` stops automatically; `--out <dir>` changes the output folder.

The archive path is printed at the end, by default `logs\diag-<yyyyMMdd-HHmmss>.zip`. It stays on the PC and is git-ignored. Audio capture saves RMS levels and frequency peaks only. Safety rules: [Hardware Safety](../Engineering/Hardware%20Safety.md).

[Home](../SC3%20Studio.md) · [Getting started](Getting%20Started.md) · [Hardware research](../HARDWARE_RESEARCH.md)
