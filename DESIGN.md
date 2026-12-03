# SC3 Studio design system

The mixer window is a piece of precision audio hardware translated into software: one matte graphite control surface, lit softly from above, with controls carved into it or raised from it. It is not a dashboard, a website or a DAW. Identity comes from material, light, typography and geometry, not colour.

Influences: Teenage Engineering, Braun and high-end studio gear, without copying any of them. Mode: Operate. The user is setting volumes; precision, legibility and calm come first.

This file is the source of truth for every UI task. Tokens live in `src/SC3Studio.App/Themes/<Theme>.xaml`; control styles and materials live in `Themes/Controls.xaml` and use only token names.

## Principles

1. **One surface.** The window is a single continuous plate. No cards, no boxed panels. Groups are separated by space; a single engraved seam is allowed where two physical sections meet (between the channels and the master, and above the routing drawer).
2. **Two materials, one light.** Everything is either *raised* (keys, fader caps) or *recessed* (fader tracks, meters, readouts, pickers). Light comes from the top: raised parts have a lighter top edge and a soft shadow below; recessed parts have a dark upper lip and a faint light lower lip.
3. **Colour is a signal.** The ice-blue accent appears only where something is lit: the fader level line, the indicator on a fader cap, LEDs on mute and solo, the meter, and the keyboard focus ring. Nothing else is coloured.
4. **Numbers are instruments.** Volume and dB readings are monospaced and sit in recessed readouts or beside the controls they describe.
5. **Precision over spectacle.** Animations are short, physical and never on the critical path of a drag. No per-frame effects.

## Palette (default theme: Graphite)

| Token | Value | Use |
| --- | --- | --- |
| Base | `#26292E` (gradient `#2A2D32` to `#222529`, top to bottom) | The plate |
| Surface | `#30343A` (raised gradient `#383C43` to `#2D3136`) | Keys, fader caps, popups |
| Recessed | `#1C1F23` | Tracks, meters, readouts, pickers |
| Text | `#D7DADF` | Primary text, values |
| Muted | `#9AA0A9` | Secondary text and labels |
| Engrave | `#858B94` | Scale ticks and other non-text marks |
| Accent | `#9BBCCB` (muted ice blue) | Lit things only (see principle 3) |

Deviation from the brief: the brief's secondary text `#858B94` measures 4.25:1 on Base and 3.65:1 on Surface, below WCAG AA for small text. It is kept for non-text marks (Engrave), and secondary *text* uses `#9AA0A9` (about 5.4:1 on Base).

Every theme defines the same tokens:

`BaseBrush`, `SurfaceBrush` (raised gradient), `SurfaceFlatBrush`, `RecessedBrush`, `RecessedShadeBrush` (inner shadow at the top of wells), `RaisedEdgeBrush` (bevel: light top, dark bottom), `RecessedEdgeBrush` (dark top, light bottom), `ShadowBrush` (soft fall-off under raised parts), `GrooveDarkBrush` and `GrooveLightBrush` (engraved seams and cap grip lines), `TextBrush`, `MutedBrush`, `EngraveBrush`, `AccentBrush`, `AccentGlowBrush` (accent at low alpha), `OnAccentBrush`, `HoverBrush` and `PressedBrush` (overlays), and the colour `BaseTopColor` (title bar).

Themes: **Graphite** (default look), **Dark** (near-black), **Light** (pale aluminium) and **Paper** (warm off-white). They share every material and geometry rule and differ only in tokens.

## Depth recipe (no effects)

WPF `DropShadowEffect` and `BlurEffect` are expensive and are not used. Depth is built from static brushes:

- **Raised:** a shadow layer (`ShadowBrush`, vertical gradient from about 40 % black to transparent) offset 2 to 3 px below the part; the part itself uses `SurfaceBrush` with a 1 px `RaisedEdgeBrush` border. Pressed keys move down 1 px and their shadow shrinks.
- **Recessed:** `RecessedBrush` fill, 1 px `RecessedEdgeBrush` border, and a `RecessedShadeBrush` layer over the top 30 to 40 % of the well.
- **Engraved seam:** two 1 px lines, `GrooveDarkBrush` then `GrooveLightBrush`.
- **Lit:** accent fill; a lit LED adds a larger `AccentGlowBrush` ellipse behind it.

## Geometry and spacing

- Spacing scale: 2, 4, 8, 12, 16, 24, 32 px. Window padding 16 px. Space between channel strips 8 px.
- Corner radii: keys and caps 4 to 5 px, wells 4 px, fader tracks fully rounded. No large rounded rectangles.
- Fader: recessed track 8 px wide (master 10 px), cap 40 × 34 px (master 56 × 40 px) with three engraved grip lines and an accent indicator line through its centre.
- Meter: 6 px recessed slot, segmented in 3 px steps (2 px lit, 1 px gap), on a fixed −60 to 0 dB scale with marks at 0, −6, −12, −24, −36 and −48 dB beside it.
- Keys: minimum 28 px high; mute and solo keys carry a 6 px LED.
- Targets: every interactive element is at least 24 × 24 px.

## Typography

- Sans: Segoe UI (ships with Windows). Mono: Consolas (ships with Windows). No bundled fonts.
- Channel labels: 11 px, semibold, uppercase, letter-spaced (WPF has no letter-spacing, so labels insert hair spaces for display; the underlying name is untouched).
- Section labels: 10 px uppercase spaced, Muted.
- Readouts: Consolas 13 px (percent), 11 px (dB). The master readout is 15 px.
- Body and notes: 12 px Muted. Nothing below 10 px.
- Use the true minus sign (−) in dB values.

## Interaction

- Fader: drag the cap; the mouse wheel is one fine step; arrow keys are small steps (1 %), PageUp/PageDown are large steps (10 %); Tab moves between controls. Clicking the track moves one large step toward the click, never jumps.
- The percent readout is editable; Enter or leaving the field applies it. Invalid input shows a short message under the readout.
- Channel names are edited in place by clicking the label.
- Focus: a 2 px accent ring with 3 px offset on every focusable control, keyboard only.
- A channel silenced by another channel's solo is dimmed (fader and meter at reduced opacity).
- Modes: every strip has a quiet Default / Custom switch (an LED that is lit in Custom). In Default the fader cap is an unlit outline that follows the real level and cannot be moved; readouts are read-only; mute and solo are disabled; the + and − keys and a dB box set the optional base level ("Factory" when none, × clears it). In Custom the fader, fine keys, mute, solo and dB input work.
- Fader dB marks show the strip's range at the ends only (MaxDb at the top, MinDb at the bottom); meter ticks are unlabelled.
- Motion: LEDs fade in 150 ms and out 200 ms; keys depress 1 px instantly on press. No animation on fader drags or meter updates (the meter's peak hold and fall come from the view model).

## Do not

Generic dashboard cards, large rounded cards, glassmorphism, blur, bright RGB or any second accent, oversized icons, heavy gradients (gradients only model light on material), DAW-style chrome, flat lifeless controls, or decoration that costs legibility or precision. Do not add controls that are not bound to a real view-model member.
