# Work queue

## Next session

- P1-2 is committed and the repo is on GitHub (https://github.com/Jan-droid-stack/sc3-studio, public, MIT).
- Next: Jan runs `capture --audio` with the SC3 and labels each control (P1-3). Then a Claude session writes HARDWARE_RESEARCH.md and the compatibility matrix from his zip.
- Inventory already seen (2026-12-03, read-only): SC3 is VID 3142 / PID 0C33 (MV-SILICON chip). Interface MI_03 is a consumer-control (media keys) HID collection with 1-byte reports: volume up/down, mute, play/pause, next, previous, stop, fast forward. Interface MI_04 is a vendor HID collection (usage page 0xFF00, usage 0x55AA) with 256-byte input and output reports and an 8-byte feature report. Only reading is allowed.
- Codex sandbox notes: parallel MSBuild fails there (use -m:1) and NuGet restore needs a local feed in the git-ignored artifacts\ folder. Delete artifacts\ when verifying.
- Commit hashes changed on 2026-12-03 when the author email was switched to the GitHub noreply address before the first push.

## Phase 1: hardware discovery

| Id | Task | Worker | Status | Commit |
| --- | --- | --- | --- | --- |
| P1-0 | Repo, queue, progress folder and docs skeleton | Coordinator | done | 43394d9 |
| P1-1 | Solution skeleton: Core, Hardware, Audio, App, Diagnostics and Tests projects plus a mock hardware backend | Codex | done | 2a45ee9 |
| P1-2 | Read-only diagnostic console utility: detect the SC3 (USB vendor and product ids), list all interfaces (HID, USB Audio Class), descriptors, report sizes and usages, log every HID input report with timestamps to a file | Codex | done | cb5287f |
| P1-3 | Jan runs the diagnostic with the SC3 connected; write HARDWARE_RESEARCH.md with the compatibility matrix | Jan, then Claude | waiting for Jan | |

## Later phases

Phases 2 to 7 are planned only from what the P1-3 diagnostic data proves. See ROADMAP.md.

## Waiting for Jan

- P1-3 capture run and the zip file.
