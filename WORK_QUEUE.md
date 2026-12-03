# Work queue

## Next session

- Waiting for Jan: install the .NET 10 SDK (command in the coordinator chat), then confirm.
- After that: route P1-1 to Codex (`gpt-6.2-sol`/high), verify and commit, then P1-2.

## Phase 1: hardware discovery

| Id | Task | Worker | Status | Commit |
| --- | --- | --- | --- | --- |
| P1-0 | Repo, queue, progress folder and docs skeleton | Coordinator | done | see git log |
| P1-1 | Solution skeleton: Core, Hardware, Audio, App, Diagnostics and Tests projects plus a mock hardware backend | Codex | blocked (needs .NET 10 SDK) | |
| P1-2 | Read-only diagnostic console utility: detect the SC3 (USB vendor and product ids), list all interfaces (HID, USB Audio Class), descriptors, report sizes and usages, log every HID input report with timestamps to a file | Codex | pending (after P1-1) | |
| P1-3 | Jan runs the diagnostic with the SC3 connected; write HARDWARE_RESEARCH.md with the compatibility matrix | Jan, then Claude | pending | |

## Later phases

Phases 2 to 7 are planned only from what the P1-3 diagnostic data proves. See ROADMAP.md.

## Waiting for Jan

- .NET 10 SDK install.
