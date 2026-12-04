# Verification index

One note per finished task: what was built, how it was checked, and what was not checked. "Verified" here means a command was run or a device was observed, not that someone read the code.

| Task | Note | Commit | Result in short |
| --- | --- | --- | --- |
| P1-1 | [Solution skeleton](P1-1%20Solution%20Skeleton.md) | `2a45ee9` | 6 projects, mock SC3, 4 tests pass |
| P1-2 | [Diagnostic utility](P1-2%20Diagnostic%20Utility.md) | `cb5287f` | Read-only tool, 15 tests pass |
| P1-3 | [Hardware test run](P1-3%20Hardware%20Test%20Run.md) | `77b457e` | 2 runs on Jan's SC3; 0 HID reports; pads seen as audio |
| P2-1 | [Audio engine](P2-1%20Audio%20Engine.md) | `fadfdfb` | Core Audio engine plus fake, 21 tests pass |
| P2-2 | [Curves, settings and logging](P2-2%20Curves%20Settings%20and%20Logging.md) | `77a14b1` | Curves, settings file, log file; 40 tests pass |
| P2-3 | [Mixer view models](P2-3%20Mixer%20View%20Models.md) | `1f76999` | Mixer logic; start-up volume bug fixed; 56 tests pass |
| P2-5a | [Solo and dB](P2-5a%20Solo%20and%20dB.md) | `3d3e5a5` | Solo and dB values; 68 tests pass |
| P2-5 | [Mixer redesign](P2-5%20Mixer%20Redesign.md) | `a3a21de` | Graphite control surface, 4 themes, 9 screenshots with fake audio; 68 tests pass; no real audio |
| P1-4a | [Pad clips](P1-4a%20Pad%20Clips.md) | `5c722ab` | Tool saves WAV clips for pad segments only; not run on real pads |
| P2-5b/c | [Slider modes](P2-5b%20and%20P2-5c%20Slider%20Modes.md) | `3b6419d` | Default or Custom per slider, Mic, nullable base level; 88 tests pass |
| P5-2 | [Profile picker](P5-2%20Profile%20Picker.md) | (this commit) | Profile row with modified mark and unsaved-changes prompt; fake audio only; 107 tests pass |
| P5-1 | [Profiles](P5-1%20Profiles.md) | `ba14f76` | Profile logic and settings version 5; 91 tests pass |
| P2-4 | [Mixer window](P2-4%20Mixer%20Window.md) | `ea2f322` | Window and 4 themes; screenshots with fake audio; 58 tests pass; no real audio |

Task P1-0 (project start, `43394d9`) created the docs and work queue; it has no code to verify.

[Home](../SC3%20Studio.md) · [Development timeline](../Changelog/Development%20Timeline.md) · [Vault maintenance](../Project/Vault%20Maintenance.md)
