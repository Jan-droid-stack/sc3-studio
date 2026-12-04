# Development timeline

Newest first. [CHANGELOG.md](../CHANGELOG.md) is the short, user-facing list; this table adds evidence and limits.

| Date | What changed | Evidence | Limits |
| --- | --- | --- | --- |
| 2026-12-04 · P5-2 | Profile selector in the mixer window with a Modified mark, Save, Save as, Rename, Delete and an unsaved-changes prompt (see the commit log) | [P5-2 note](../Verification/P5-2%20Profile%20Picker.md) | Fake audio only; button clicks and keyboard flow not tried by hand |
| 2026-12-04 · P5-1 | Profiles: named snapshots of all mixer settings, five built-ins, save, rename, delete, switch (logic only) (`ba14f76`) | [P5-1 note](../Verification/P5-1%20Profiles.md) · [Profiles](../Product/Profiles.md) | 91 tests pass; fake audio only; no UI yet |
| 2026-12-04 · P2-5d | Made the mic reconnect test reliable; the brief stale level after a device switch is cosmetic (`3ef421f`) | [P2-5b/c note](../Verification/P2-5b%20and%20P2-5c%20Slider%20Modes.md) | 30 repeated runs and 88 tests pass |
| 2026-12-04 · P2-5 | Mixer window: Default / Custom switch, follow-only fader, Mic strip, base level in dB, fader dB range marks (`592f199`) | [P2-5 note](../Verification/P2-5%20Mixer%20Redesign.md#second-pass-modes-mic-strip-and-base-levels-2026-12-04) | Fake audio only; dragging, keyboard and typing not tried by hand; one flaky view-model test seen once |
| 2026-12-04 · P2-5b/c | Every slider can stay on factory behaviour (Default) or take custom control; Mic channel; real endpoint dB ranges; 0 dB is a real base level (`3b6419d`) | [P2-5b/c note](../Verification/P2-5b%20and%20P2-5c%20Slider%20Modes.md) | 88 tests pass; fake audio and read-only probe only |
| 2026-12-04 · P1-4a | Diagnostic tool can save short WAV clips of pad presses (`5c722ab`) | [P1-4a note](../Verification/P1-4a%20Pad%20Clips.md) | Not run with real pad presses |
| 2026-12-03 · P2-5 | Mixer redesigned as a dark graphite control surface; design system in DESIGN.md (`a3a21de`) | [P2-5 note](../Verification/P2-5%20Mixer%20Redesign.md) | Fake audio only; default theme still Dark; dragging, keyboard and focus not tried by hand |
| 2026-12-03 · P2-5a | Solo for one channel and dB values for volume and level (`3d3e5a5`) | [P2-5a note](../Verification/P2-5a%20Solo%20and%20dB.md) | 68 tests pass; fake audio only; solo mutes stay if the app is killed |
| 2026-12-03 · P2-4 | Calm black-and-white mixer window with four switchable themes (`ea2f322`) | [P2-4 note](../Verification/P2-4%20Mixer%20Window.md) | Fake audio only; live meter, wheel, keyboard and real apps not checked |
| 2026-12-03 · P2-4a | The chosen theme is saved in settings and restored at start (`1e659ee`) | [P2-3 note, P2-4a section](../Verification/P2-3%20Mixer%20View%20Models.md) | 58 tests pass; no visual check |
| 2026-12-03 · P2-3 | Mixer view models and app start-up; fixed apps jumping to full volume (settings version 2) (`1f76999`) | [P2-3 note](../Verification/P2-3%20Mixer%20View%20Models.md) · [Architecture](../ARCHITECTURE.md) | 56 tests pass; fake audio only, no visible UI |
| 2026-12-03 · P2-2 | Volume curves, versioned settings file and local JSON log (`77a14b1`) | [P2-2 note](../Verification/P2-2%20Curves%20Settings%20and%20Logging.md) · [Architecture](../ARCHITECTURE.md) | 40 tests pass; not yet shown in the app; no crash-during-save test |
| 2026-12-03 · P2-1 | Audio engine: device list, endpoint and per-app volume, meters, in-memory fake (`fadfdfb`) | [P2-1 note](../Verification/P2-1%20Audio%20Engine.md) · [Architecture](../ARCHITECTURE.md) | 21 tests pass; no real unplug, session expiry or volume write tested |
| 2026-12-03 · P1-3 | Wrote up the first SC3 test run: device identity, interfaces, per-control results, compatibility matrix (`77b457e`) | [P1-3 note](../Verification/P1-3%20Hardware%20Test%20Run.md) · [Hardware research](../HARDWARE_RESEARCH.md) | 0 HID reports; pads once each; no writes tested |
| 2026-12-03 · Licence | Published the project under the MIT licence (`c83737e`) | [LICENSE](../LICENSE) | Not a verification task |
| 2026-12-03 · P1-2 | Read-only diagnostic tool: device inventory, HID and audio capture (`cb5287f`) | [P1-2 note](../Verification/P1-2%20Diagnostic%20Utility.md) | 15 tests pass; HID capture never saw a real report |
| 2026-12-03 · P1-1 | Six-project solution and a simulated SC3 (`2a45ee9`) | [P1-1 note](../Verification/P1-1%20Solution%20Skeleton.md) | 4 tests pass; no real device |
| 2026-12-03 · P1-0 | Project start: work queue and documentation (`43394d9`) | [Work queue](../WORK_QUEUE.md) | Docs only |

[Home](../SC3%20Studio.md) · [Verification index](../Verification/Verification%20Index.md)
