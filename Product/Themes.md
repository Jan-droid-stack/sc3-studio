# Themes

The mixer window looks like one piece of matte audio hardware. The default look is **Graphite**; the theme picker in the header switches themes instantly, and the choice is saved and restored at start.

| Theme | Look |
| --- | --- |
| Graphite | Matte graphite with a muted ice-blue accent (Jan's design brief) |
| Dark | Near-black |
| Light | Pale aluminium |
| Paper | Warm off-white |

All themes share the same materials, geometry and controls and differ only in colour tokens. The accent appears only where something is lit: the fader level line and cap indicator, the meters, the mute, solo and Custom-mode LEDs, and the keyboard focus ring. In Default mode a fader cap is drawn as an unlit outline, because it follows the real level instead of setting it. Text passes WCAG AA in every theme ([ratios](../Verification/P2-5%20Mixer%20Redesign.md#contrast-lowest-wcag-ratio-in-each-theme)).

Note: until the default theme name in settings is changed from Dark to Graphite, a fresh install starts in Dark.

For developers: the rules are in [DESIGN.md](../DESIGN.md). A theme is a resource dictionary in `src/SC3Studio.App/Themes/` that defines the token names listed there; control styles live in `Controls.xaml` and use only those names. Adding a theme means adding a file and adding its name to `ThemeNames` in the view model.

[Home](../SC3%20Studio.md) · [Mixer and per-app volume](Mixer%20and%20Per-App%20Volume.md) · [P2-4 mixer window](../Verification/P2-4%20Mixer%20Window.md)
