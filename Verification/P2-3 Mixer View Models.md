# P2-3: mixer view models

Commit `1f76999`, 2026-12-03. Design: [ARCHITECTURE.md](../ARCHITECTURE.md).

## What was built

The mixer logic for the WPF app, with no visible screen yet (the window is still empty until P2-4). In `src/SC3Studio.App/`:

- `App.xaml.cs`: composition root. It loads settings, starts the Windows audio engine (or the in-memory fake with `--fake-audio`, and also when Windows audio fails to start) and shows the main window. On exit it flushes settings and disposes the mixer, the audio worker and the logger.
- `ViewModels/MixerViewModel`: channels, master, output and input device lists with fallback to the Windows default (the Windows default is never changed), running apps, assign and unassign commands, debounced settings save (1 s) and flush on exit.
- `ViewModels/ChannelViewModel`: fader position (through the curve), volume percent with validation, mute, fine up and down, meter level and peak hold, assigned apps.
- `IUiDispatcher`: engine events are posted to the UI thread; view-model state is only changed there. Meters keep only the latest sample.

Bindable members for P2-4: `MixerViewModel` has `Channels`, `Master`, `OutputDevices`, `InputDevices`, `SelectedOutputDevice`, `SelectedInputDevice`, `RunningApps`, `AssignAppCommand` and `UnassignAppCommand`. `ChannelViewModel` has `Name`, `Mute`, `FaderPosition`, `VolumePercent` (with `HasErrors`), `FineUpCommand`, `FineDownCommand`, `MeterLevel`, `PeakHold` and `AssignedProcessNames`. No member changed from the list Codex gave.

## Problem found and fixed: apps jumped to full volume

Codex's version started every channel at its curve maximum and wrote that value to each assigned app's session as soon as the session appeared. Starting the app would have set an assigned app (for example a chat app) to 100 %.

Fix, minimal:

- Settings version 2 adds an optional `volume` per channel (empty means unknown). Version 1 files still load (volume unknown) and are rewritten as version 2 on the next save. A file from a newer version is still never overwritten.
- A channel whose volume is unknown adopts the current volume of its first assigned session and writes nothing. Once a volume is known (saved, chosen on screen, or adopted) it is applied to new sessions and saved.
- New tests: an unknown volume is adopted and not overwritten, a saved volume is applied, and a version 1 file loads and upgrades.

## Verification

Reviewed by Claude: dispatcher use, no direct state changes from engine callbacks, no write-back loop for external changes (revision checks), device fallback, faults only logged, disposal, no device-specific traffic to the SC3. `MainWindow.xaml` is unchanged. The Codex scratch folder `artifacts\` did not exist.

| Command | Result |
| --- | --- |
| `dotnet build SC3Studio.slnx -c Debug` (bin/obj deleted first) | 0 warnings, 0 errors |
| `dotnet test SC3Studio.slnx -c Debug` | 56 passed (53 from Codex plus 3 new), 0 failed |
| Start the app with `--fake-audio`, then close the main window | Window "SC3 Studio" opened; process exited by itself |

## Not verified

- Real Windows audio: the app was started with the fake engine only, so no real session was read or written.
- What the mixer feels like on screen (no UI yet) and WPF binding behaviour.
- Mute: a muted saved channel with an unknown volume adopts the app's current mute state once; a known channel writes its mute state to new sessions.
- Two sessions of one channel appearing at the same moment before a volume is known: the channel adopts one of them, and neither is overwritten.
- Process-wide exit while a save is failing (the failure is logged only).

## P2-4a: saved theme (commit `1e659ee`)

Settings gain a `theme` field (default `Dark`; the schema stays version 2, so older files without it load as Dark). `MixerViewModel` has a two-way `Theme` and a read-only `ThemeNames` (Dark, Light, Graphite, Paper). An unknown saved name is logged and replaced by Dark; changes save after the usual 1 s debounce. Reviewed by Claude. `dotnet build` gave 0 warnings and 0 errors and `dotnet test` passed 58 (2 new theme tests plus assertions in the settings tests). Not verified: that the theme actually restyles the window (done in the UI work) and a restart with a hand-edited theme name in the real settings file.

[Verification index](Verification%20Index.md) · [Development timeline](../Changelog/Development%20Timeline.md) · [Mixer and per-app volume](../Product/Mixer%20and%20Per-App%20Volume.md)
