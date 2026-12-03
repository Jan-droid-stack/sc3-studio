# P2-5 Mixer redesign

Task P2-5 · commit: `a3a21de` · checked 2026-12-03

## What was built

Jan's brief turned the calm P2-4 window into a dark graphite control surface: a piece of audio hardware in software. The brief is written down as the design system in [DESIGN.md](../DESIGN.md), which later UI work follows.

- One continuous plate instead of boxed strips. Controls are either raised (keys, fader caps: bevelled edge, soft shadow below) or recessed (fader tracks, meters, readouts, pickers: dark upper lip). Light comes from the top. Depth is drawn with static gradient brushes only; no `DropShadowEffect` or `BlurEffect`.
- Each channel: a spaced uppercase label (click to rename), a carved fader track with a thin lit level line, a tactile cap with grip lines and a lit indicator, dB marks (0 to −48) beside a segmented level meter with a peak-hold segment, a monospaced percent readout (editable) with the volume in dB under it, fine + and − keys, and mute (M) and solo (S) keys with small LEDs that fade on. A channel silenced by another channel's solo is dimmed.
- Master: the same parts with a larger cap and track and a larger readout; no solo.
- Below an engraved seam: output and input pickers and the apps playing audio, each with a channel picker. The honest note stays at the bottom: these are on-screen faders and the SC3's own faders are not read by the PC.
- The title bar takes the plate colour on Windows 11.
- Themes: Graphite is the new look; Dark, Light and Paper reuse the same materials with their own tokens. See [Themes](../Product/Themes.md).
- `--fake-audio` now also adds four demo apps (Discord, Spotify, chrome, notepad) with moving levels, so the app list, the channel pickers and the meters can be seen working without real audio. This is in the app start-up only; the engine was not changed.

Fixed from the P2-4 review: screenshots now match their theme (the capture script checks the selected theme and the background colour before saving; the P2-4 "Dark" screenshot really showed Paper), the app-to-channel picker is visible, the empty area at the bottom is gone, and channel app lists no longer show a scroll bar for three apps.

## Second pass: modes, Mic strip and base levels (2026-12-04)

Built on Codex's P2-5b/c view-model members. Commit `592f199`.

- **Default / Custom switch** under every strip name (Mic, channels, Master): a quiet LED that is lit in Custom. In **Default** the fader cap becomes a flat outline with no lit line and cannot be dragged or focused (it follows the real level), the percent and dB readouts are read-only, and mute and solo are disabled because the view model ignores them in Default. In **Custom** the fader, fine keys, mute and solo work, and the dB reading can be typed (for example "−12" or "−∞").
- **Base level** (Default only): a dB box that reads "Factory" when no base is set (null), + and − keys in 0.5 dB steps (starting from the current level, staying inside the strip's dB range; the step grows if the endpoint's own dB increment snaps it back), the mouse wheel on the box, and a × that clears it back to Factory. Typing an empty value or "factory" also clears it.
- **Mic strip** for the selected input, leftmost behind its own seam, with no solo and no apps.
- **dB range marks:** the fader's range is printed at its ends (`MaxDb` at the top, `MinDb` at the bottom: 0 and −∞ for app channels, 0 and +16 for Master and Mic on the SC3). The ticks next to the meter are its −60 to 0 dB signal scale and are no longer labelled. Intermediate fader marks are not drawn because the position-to-dB mapping depends on each channel's curve.
- Key rows line up across strips in both modes. The window is now 1060 × 860 by default and at least 620 × 820, so six strips fit without clipping.
- `--fake-audio` gives the fake speakers and microphone an SC3-like range of 0 to +16 dB (demo values only).
- The quiet note now also says the SC3's own fader range can only be changed by its firmware, and what Default and Custom mean.

## How it was verified

- `dotnet build`: 0 warnings. `dotnet test`: 68 tests pass (including Codex's P2-5a tests for solo and dB).
- Second pass: `dotnet build` 0 warnings; `dotnet test` 88 tests. Ten runs: nine passed fully, one had `MixerViewModelTests.DefaultEndpointBaseDbAppliesOnStartupAndReconnect` fail once (timing-sensitive; view-model tests are Codex's area and were not changed here).
- Second pass screenshots: each run set Chat to Custom and soloed it, and pressed "Music base level down" four times (Music: −5.2 dB to a −7.2 dB base, and its outline fader followed to 43.7 %), all through UI Automation. Mic and Master show the +16 dB range.
- App run only with `--fake-audio`, once per screenshot. Each run started from no settings file, selected the theme through the theme picker (Windows UI Automation), checked the selected theme and the background pixel, then closed the window and confirmed the process had exited. The test settings folder was deleted afterwards.
- Solo was toggled on the Chat channel through UI Automation for the close-up: its LED is lit and the other channels are dimmed.

### Contrast (lowest WCAG ratio in each theme)

| Theme | Text on any surface | Secondary text on the plate | Secondary text in wells | Accent (non-text) |
| --- | --- | --- | --- | --- |
| Graphite | 7.9 | 5.2 | 6.3 | 6.9 |
| Dark | 11.8 | 5.8 | 6.4 | 9.4 |
| Light | 11.0 | 5.3 | 4.7 | 4.3 |
| Paper | 10.3 | 5.4 | 4.8 | 3.4 |

Text needs 4.5 and the accent (focus ring, LEDs, meter) needs 3. The brief's secondary text colour `#858B94` measures 4.25 on the plate, so it is used only for non-text marks and secondary text uses `#9AA0A9` (see DESIGN.md).

### Screenshots

Fake audio only; no private data.

| Theme | Normal (1060 px) | Compact (620 px) |
| --- | --- | --- |
| Graphite | ![Graphite normal](../Attachments/P2-5-graphite-normal.png) | ![Graphite compact](../Attachments/P2-5-graphite-compact.png) |
| Dark | ![Dark normal](../Attachments/P2-5-dark-normal.png) | ![Dark compact](../Attachments/P2-5-dark-compact.png) |
| Light | ![Light normal](../Attachments/P2-5-light-normal.png) | ![Light compact](../Attachments/P2-5-light-compact.png) |
| Paper | ![Paper normal](../Attachments/P2-5-paper-normal.png) | ![Paper compact](../Attachments/P2-5-paper-compact.png) |

Close-ups (Graphite): a Default strip with a base level, and a Custom strip (soloed).

| Default with base level | Custom |
| --- | --- |
| ![Default strip close-up](../Attachments/P2-5-default-closeup.png) | ![Custom strip close-up](../Attachments/P2-5-custom-closeup.png) |

## Not verified

- No real audio: nothing was checked against real apps or devices.
- The default theme at first start is still Dark, because the default name lives in `StudioSettings.Theme` and the view model (Codex's area). Graphite needs a one-line change there.
- Mouse dragging, the wheel, keyboard use, the focus ring, renaming, typing a percent or dB value (and their error messages), typing a base level, the × reset and the LED fade were not tried by hand; the screenshots are static.
- Fader dB marks show only the range ends, not intermediate values (they would need a position-to-dB function from the view model).
- The real SC3 dB range (0 to +16 dB) was not seen in this window; only the fake devices were given that range.
- Windows 10 does not support the coloured title bar; it was not checked there.
- No screen reader run; automation names were set and used by the capture script.

[Home](../SC3%20Studio.md) · [Verification index](Verification%20Index.md) · [Design system](../DESIGN.md) · [P2-4 mixer window](P2-4%20Mixer%20Window.md)
