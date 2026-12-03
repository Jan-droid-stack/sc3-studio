# Themes

The mixer window is black and white by default, calm and plain. The theme picker in the header switches themes instantly, and the choice is saved in settings and restored at start.

| Theme | Look |
| --- | --- |
| Dark (default) | Near-black background, white and grey text |
| Light | White background, black text |
| Graphite | Soft dark grey |
| Paper | Warm off-white |

Each theme uses grey tones plus one very muted highlight, used only for focus rings, the fader fill, the meter and pressed or on buttons. Text and borders pass WCAG AA contrast in every theme ([ratios](../Verification/P2-4%20Mixer%20Window.md#contrast-wcag-ratios)).

For developers: a theme is a resource dictionary in `src/SC3Studio.App/Themes/` that defines the same named colour brushes; control styles live in `Controls.xaml` and use only those names. Adding a theme means adding a file there and adding its name to `ThemeNames` in the view model.

[Home](../SC3%20Studio.md) · [Mixer and per-app volume](Mixer%20and%20Per-App%20Volume.md)
