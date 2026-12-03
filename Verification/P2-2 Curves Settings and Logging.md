# P2-2: curves, settings and logging

Commit `PENDING`, 2026-12-03. Design: [ARCHITECTURE.md](../ARCHITECTURE.md).

## What was built

All in `src/SC3Studio.Core/`, with no UI and nothing sent off the PC. The only new package is Microsoft.Extensions.Logging.Abstractions 10.0.0.

- `FaderCurve`: Linear, Logarithmic (taper `(f^(1-t) - f) / (1 - f)`, `f = 10^(floorDb/20)`, default -60 dB) and Custom (at least 2 points, X and Y strictly increasing). Minimum and maximum volume, bottom and top dead zones, fine step, and an inverse (`ToPosition`) that round-trips. Invalid options throw clear errors instead of being clamped.
- `StudioSettings` and `SettingsStore`: versioned JSON at `%LOCALAPPDATA%\SC3 Studio\settings.json` (path can be injected). Saving writes a temporary file in the same folder, flushes it, then moves it over the old file, so the old file stays until the new one is complete. A corrupt file is renamed to `settings.corrupt-<timestamp>.json` and defaults are used. A newer settings version is never overwritten.
- `JsonFileLoggerProvider`: JSON lines in `%LOCALAPPDATA%\SC3 Studio\logs\studio.jsonl`, rotated by size (1 MiB default) into one `studio.previous.jsonl`. Writes are serialised with a lock and errors never reach the caller.

## Verification

Reviewed by Claude outside the Codex sandbox against the brief: curve maths and validation, atomic save, corrupt and future-version handling, logger rotation and thread safety. No problems found, no code changed. The tests use temporary folders; the real `%LOCALAPPDATA%\SC3 Studio` folder was not created.

| Command | Result |
| --- | --- |
| `dotnet build SC3Studio.slnx -c Debug` (bin/obj deleted first) | 0 warnings, 0 errors |
| `dotnet test SC3Studio.slnx -c Debug` | 40 passed, 0 failed |

The Codex scratch folder `artifacts\` (local package feed, test results; git-ignored) was deleted.

## Not verified

- Power loss or a crash in the middle of a save, and antivirus or sync tools locking the file.
- Behaviour with the real `%LOCALAPPDATA%` path; only injected temporary paths were tested.
- Many threads or several processes writing the log at once (the lock covers one process only).
- Curves are not connected to a UI yet, so how they feel on screen is untested.
- Custom curves require strictly increasing Y, which is stricter than "monotonic".

[Verification index](Verification%20Index.md) · [Development timeline](../Changelog/Development%20Timeline.md) · [Volume curves](../Product/Volume%20Curves%20and%20Fine%20Control.md)
