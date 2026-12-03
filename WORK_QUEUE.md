# Work queue

## Next session

- P1-2 (diagnostic utility) is with Codex. Next: verify and commit it, then give Jan the commands to run it with the SC3 connected (P1-3).
- Codex sandbox notes: parallel MSBuild fails there (use -m:1) and NuGet restore needs a local feed in the git-ignored artifacts\ folder. Delete artifacts\ when verifying.

## Phase 1: hardware discovery

| Id | Task | Worker | Status | Commit |
| --- | --- | --- | --- | --- |
| P1-0 | Repo, queue, progress folder and docs skeleton | Coordinator | done | see git log |
| P1-1 | Solution skeleton: Core, Hardware, Audio, App, Diagnostics and Tests projects plus a mock hardware backend | Codex | done | 272f3f3 |
| P1-2 | Read-only diagnostic console utility: detect the SC3 (USB vendor and product ids), list all interfaces (HID, USB Audio Class), descriptors, report sizes and usages, log every HID input report with timestamps to a file | Codex | running | |
| P1-3 | Jan runs the diagnostic with the SC3 connected; write HARDWARE_RESEARCH.md with the compatibility matrix | Jan, then Claude | pending | |

## Later phases

Phases 2 to 7 are planned only from what the P1-3 diagnostic data proves. See ROADMAP.md.

## Waiting for Jan

- Nothing right now.
