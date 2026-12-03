# P1-4a: pad clips in the diagnostic tool

Commit `PENDINGA`, 2026-12-04. Background: [P1-3 hardware test run](P1-3%20Hardware%20Test%20Run.md), [Diagnostic utility](../Reference/Diagnostic%20Utility.md).

## What was built

`capture --audio --pad-clips` saves the SC3 capture stream as a WAV file (`clip-<n>-<label>.wav`, native format) for every labelled segment whose label contains "pad" (any case), from the segment start to its end, at most 10 s each. The clips are in the session folder and the zip. The summary also gets a per-segment table: blocks, maximum and median RMS, blocks above -80 dBFS, and the most frequent FFT peak pairs. The tool prints one line at start saying clips are saved only for "pad" segments. `--pad-clips` without `--audio` is rejected.

## Verification

Reviewed by Claude: the tool is still read-only towards the device (same HID and audio capture readers, no output or feature reports, no setting changes); without the flag nothing is saved as audio; segments without "pad" in the label are never saved; the 10 s cap is applied per clip. The `artifacts\` folder held only Codex scratch and was deleted. `dotnet build` 0 warnings, 0 errors; `dotnet test` all 88 tests pass (including the new pad clip tests for the WAV writer and the label filter).

## Not verified

- A real capture with the SC3 and real pad presses (needs Jan to run it: `dotnet run --project .\src\SC3Studio.Diagnostics\SC3Studio.Diagnostics.csproj -- capture --audio --pad-clips`).
- Clip timing against the label markers on real hardware (packet timestamps are only tested with synthetic data).
- Only the first SC3 capture endpoint is recorded.

[Verification index](Verification%20Index.md) · [Development timeline](../Changelog/Development%20Timeline.md) · [Hardware research](../HARDWARE_RESEARCH.md)
