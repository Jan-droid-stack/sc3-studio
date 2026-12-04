# Work queue

## Next session

- Session ended 2026-12-04. Done and pushed: P2-5 redesign with Default/Custom, BaseDb (nullable), Mic strip, real SC3 dB range 0..+16 dB, solo, profiles logic (P5-1) and profile picker (P5-2), pad clips (P1-4a).
- P3-1 (offline ACP client with allowlist, only the approved version query) is written by Codex but UNCOMMITTED and UNVERIFIED: files in `src/SC3Studio.Hardware/**`, `src/SC3Studio.Diagnostics/Program.cs`, `tests/SC3Studio.Tests/AcpTests.cs`, README NOTICE, ARCHITECTURE "ACP client". Missing: one ProjectReference from Diagnostics.csproj to Hardware (Codex used a temporary import under artifacts\). Next: the "Audio engine, mixer & hardware checks" session (Sonnet/high) adds that reference, deletes artifacts\, verifies the lock (no device opened without `--i-approve-sending-one-version-query`, only CTRL 0x00 allowed), commits. Then Jan runs the version query himself.
- Waiting for Jan at his PC: try the app with real audio, the P1-4a hardware test (`capture --audio --pad-clips`), then the approved version query.

- STOPPED 2026-12-03 (usage limit). Codex runs for P2-5b (slider modes, base dB, Mic, endpoint dB range) and P1-4a (pad clips) were stopped mid-task: their partial edits are uncommitted in the working tree, next to the UI session's uncommitted P2-5 redesign (DESIGN.md, Themes, MainWindow, Attachments). Briefs are saved in `Progress/briefs/`. Restart: rerun the P2-5b and P1-4a briefs with Codex (tell it partial work exists), verify each in the "Audio engine & mixer" session, then the "UI & design" session finishes P2-5 (screenshots, docs, commit).
- R1 research done 2026-12-04 (report: `Progress/briefs/r1-mvsilicon-report.md`, git-ignored; key source verified: github.com/dank0i/sc3, MIT). The SC3's MI_04 vendor interface speaks MV-Silicon's ACP tuning protocol (frames `A5 5A CTRL LEN body 16`, output report then input report). On stock V22 firmware: live, volatile DSP writes (revert on power cycle), mic gain and EQ nodes, line-in fader position readable (node 0xB6); other faders only with a flashed firmware patch (brick risk, never). Jan APPROVED on 2026-12-04 exactly one version-only query (`A5 5A 00 00 16`) on MI_04, nothing else; any other command needs a new, specific OK. Jan runs it himself at his PC once P3-1 (offline ACP client with allowlist) is verified and committed.
- After P1-4a: Jan's extra hardware test (mic slider with live mic, each pad 5 times with --pad-clips, Fader 2, Mute 3, mute buttons with live mic).

- Phase 1 is done and pushed (https://github.com/Jan-droid-stack/sc3-studio, public, MIT). Key result (HARDWARE_RESEARCH.md): no HID reports from any control in shared read mode; faders, mute and monitor buttons are invisible to the PC; pads produce audio bursts in the capture stream (not the prior-art tone pairs). So the app cannot read the faders; fader compensation must be software-only and labelled as such.
- graphify graph built 2026-12-03 from code only (AST, no doc extraction): tell every verify or UI session to run `graphify query "<question>"` first (with `$env:GRAPHIFY_NO_AUTO_REFRESH='1'`), refresh it with `graphify update .` after large changes. Load the ponytail skill before writing coding briefs.
- Standing sessions (Endpoint Lab style): reuse "Verify and commit P2-1 audio engine" as the "Audio engine & mixer" session via SendMessage for later backend checks; app refuses new sessions on background-event turns.
- Next: phase 2 (digital mixer), which needs no SC3 data. Start with P2-1. Route Claude tasks to their own sessions (start_session), Codex for all code.
- Inventory already seen (2026-12-03, read-only): SC3 is VID 3142 / PID 0C33 (MV-SILICON chip). Interface MI_03 is a consumer-control (media keys) HID collection with 1-byte reports: volume up/down, mute, play/pause, next, previous, stop, fast forward. Interface MI_04 is a vendor HID collection (usage page 0xFF00, usage 0x55AA) with 256-byte input and output reports and an 8-byte feature report. Only reading is allowed.
- Codex sandbox notes: parallel MSBuild fails there (use -m:1) and NuGet restore needs a local feed in the git-ignored artifacts\ folder. Delete artifacts\ when verifying.
- Commit hashes changed on 2026-12-03 when the author email was switched to the GitHub noreply address before the first push.

## Phase 1: hardware discovery

| Id | Task | Worker | Status | Commit |
| --- | --- | --- | --- | --- |
| P1-0 | Repo, queue, progress folder and docs skeleton | Coordinator | done | 43394d9 |
| P1-1 | Solution skeleton: Core, Hardware, Audio, App, Diagnostics and Tests projects plus a mock hardware backend | Codex | done | 2a45ee9 |
| P1-2 | Read-only diagnostic console utility: detect the SC3 (USB vendor and product ids), list all interfaces (HID, USB Audio Class), descriptors, report sizes and usages, log every HID input report with timestamps to a file | Codex | done | cb5287f |
| P1-3 | Jan runs the diagnostic with the SC3 connected; write HARDWARE_RESEARCH.md with the compatibility matrix | Jan, then Claude | done | 77b457e |

## Phase 2: digital mixer (software only)

| Id | Task | Worker | Status | Commit |
| --- | --- | --- | --- | --- |
| P2-1 | Audio engine in SC3Studio.Audio: list and watch output and input devices (auto-detect plug and unplug), master volume and mute, per-application audio sessions with volume and mute, peak meters; async, with tests against an abstraction | Codex | done | fadfdfb |
| P2-2 | Volume curves and fine control in Core: linear, logarithmic, custom curve, min and max, dead zone, fine step; persistent local settings and structured local logging | Codex | done | 77a14b1 |
| P2-3 | Mixer view models (MVVM) wiring P2-1 and P2-2: channels with name, mute, numeric value, meter with peak hold, app-to-channel assignment | Codex | done | 1f76999 | |
| P2-4 | WPF mixer UI: 4+ large vertical faders, numeric input, meters, device pickers, dark charcoal theme | Claude session | done | `ea2f322` |

| P2-5a | Solo per channel and dB values for display | Codex | verifying | |
| P2-5b | Per-slider Default / Custom mode, base dB in Default mode, two-way dB input, Mic channel, endpoint dB range (mic may allow above 0 dB) | Codex | next | |
| P2-5 | Mixer redesign from Jan's brief (DESIGN.md): dark graphite control surface | Claude "UI & design" | running | |

## Boost above 0 dB (Jan wants it, 2026-12-03)

- Windows volumes can only attenuate. A base level above 0 dB for apps or the mic needs the app to process the audio itself: apps play into a virtual audio device, SC3 Studio applies gain with a limiter, then outputs to the SC3 (mic: capture SC3 mic, boost, expose as a virtual microphone for Discord and games).
- Needs a virtual audio driver: ask Jan before installing anything and before choosing one. Planned with phase 4 (mic processing and routing). The physical SC3 fader range itself cannot be changed (firmware only).

## Optional extra hardware tests (before phase 3)

- Raw audio of repeated pad presses (needs a tool change to save short WAV clips, with Jan's OK), Fader 2 repeat, mute and monitor buttons with a live mic, the missing "Mute 3". Exclusive-mode HID reads only after checking that they are still read-only.

## Later phases

Phases 3 to 7: see ROADMAP.md. Phase 3 (hardware integration) is limited to pad detection via audio unless further tests show more.

## Waiting for Jan

- Go-ahead for phase 2.
