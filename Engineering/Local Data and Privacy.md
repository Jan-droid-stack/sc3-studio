# Local data and privacy

Everything runs on the PC. No telemetry, no cloud, nothing leaves the machine.

- **Settings:** `%LOCALAPPDATA%\SC3 Studio\settings.json`. A damaged file is kept as `settings.corrupt-<timestamp>.json` next to it, and a file from a newer version is never overwritten.
- **Log:** `%LOCALAPPDATA%\SC3 Studio\logs\studio.jsonl`, one JSON object per line. At about 1 MiB it is renamed to `studio.previous.jsonl`, replacing the older one, so at most two files exist.
- **Diagnostic archives:** written to `logs\` (git-ignored) as a zip. Audio capture stores RMS levels and frequency peaks only, never raw audio.
- **Repository:** public, so it holds no personal data, other devices' serial numbers, credentials or raw logs ([Vault Maintenance](../Project/Vault%20Maintenance.md)).

[Home](../SC3%20Studio.md) · [System map](System%20Map.md) · [Hardware Safety](Hardware%20Safety.md)
