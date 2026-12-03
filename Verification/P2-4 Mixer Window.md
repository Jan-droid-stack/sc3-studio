# P2-4 Mixer window

Task P2-4 · commit: `ea2f322` · checked 2026-12-03

## What was built

The first visible screen: a calm black-and-white mixer window on top of the P2-3 view models, in `SC3Studio.App`.

- Four channel strips (`Channels`) plus a Master strip. Each has an editable name, a tall vertical fader, a percent box that shows validation errors, fine up and down buttons, a mute toggle, a slim level meter with a peak-hold tick, and the apps assigned to the channel (each with a remove button).
- Below the strips: output and input device pickers, the list of apps playing audio with a channel picker per app, and a quiet note that these are on-screen faders and the SC3's own faders are not read by the PC.
- A theme picker in the header. Four themes, see [Themes](../Product/Themes.md).
- The mouse wheel on a fader is one fine step. Tab, arrow keys and PageUp/PageDown work on the faders. Enter commits a typed name or percent.
- Code-behind is limited to theme swap, wheel handling, Enter-to-commit and the app-to-channel picker. Two small controls (`LevelMeter`, `ZeroToVisibleConverter`) draw the meter and the empty-list message. View models, Core, Audio and tests were not changed.

## How it was verified

- `dotnet build` with 0 warnings; `dotnet test`: 58 tests pass.
- App run only with `--fake-audio` (never against real audio), once per theme at normal width (980 px) and compact width (520 px). Each time the process was closed and confirmed gone.
- Theme switching was done through the on-screen theme picker (driven by Windows UI Automation), which also shows the controls have accessible names.
- Contrast computed with the WCAG formula (all pass AA, see below).

### Contrast (WCAG ratios)

| Theme | Text on window | Muted text on window | Muted text on strip | Control borders on window | Accent on window | Text on accent |
| --- | --- | --- | --- | --- | --- | --- |
| Dark | 16.8 | 8.3 | 7.6 | 4.6 | 8.9 | 8.9 |
| Light | 18.9 | 7.0 | 6.3 | 4.5 | 6.4 | 6.4 |
| Graphite | 12.2 | 7.5 | 6.4 | 4.3 | 7.1 | 8.2 |
| Paper | 14.9 | 6.6 | 5.9 | 4.1 | 5.9 | 6.6 |

Text needs 4.5 and borders and the focus ring need 3.

### Screenshots

Fake audio only, no private data on screen. Fake mode has no running apps, so that list shows its empty message; the channel app lists come from the default settings.

| Theme | Normal | Compact |
| --- | --- | --- |
| Dark | ![Dark normal](../Attachments/P2-4-dark-normal.png) | ![Dark compact](../Attachments/P2-4-dark-compact.png) |
| Light | ![Light normal](../Attachments/P2-4-light-normal.png) | ![Light compact](../Attachments/P2-4-light-compact.png) |
| Graphite | ![Graphite normal](../Attachments/P2-4-graphite-normal.png) | ![Graphite compact](../Attachments/P2-4-graphite-compact.png) |
| Paper | ![Paper normal](../Attachments/P2-4-paper-normal.png) | ![Paper compact](../Attachments/P2-4-paper-compact.png) |

## Correction (2026-12-03)

The Dark screenshot at this commit actually shows the Paper theme: the capture script reused a saved theme from an earlier run. The window was redesigned in [P2-5](P2-5%20Mixer%20Redesign.md), whose screenshots are checked per theme.

## Not verified

- No real audio: faders were never moved against real apps or devices.
- The live meter and peak-hold tick were only seen at zero (fake engine sends no peaks).
- The running-apps list was only seen empty, so the per-app channel picker was not exercised on screen.
- Mouse wheel, keyboard use, focus ring look and the percent error message were not tested by hand; only the build and static screenshots.
- Narrower than 520 px and very short windows are not supported (minimum 520 by 720).
- A screen reader was not run; only automation names were set.

[Home](../SC3%20Studio.md) · [Verification index](Verification%20Index.md) · [Mixer and per-app volume](../Product/Mixer%20and%20Per-App%20Volume.md)
