# Roadmap

1. **Hardware discovery:** solution skeleton with mock backend, read-only diagnostic utility, test run on the real SC3, compatibility matrix.
2. **Digital mixer:** 4+ large virtual faders, fine and numeric input, live meters with peak hold, per-channel mute and names, per-application volume, device selection, master volume, automatic device detection.
3. **Hardware integration:** only capabilities verified in phase 1 (faders, buttons, mute sync, RGB, mic gain).
4. **Microphone processing and routing:** high-pass, parametric EQ, noise gate, compressor, limiter, gain, monitoring, presets. A virtual audio device for system-wide output needs Jan's OK first.
5. **Profiles and button actions:** Gaming, Discord, Streaming, Recording, Music, Custom, optional automatic switching; button actions if the buttons are readable.
6. **UI refinement and performance:** dark charcoal theme, accent colour, animations, visualisations, tray icon, compact mode.
7. **Installer and documentation.**

Fader customization (sensitivity, curves, min and max, dead zones, fine mode, sync, assignments) is hardware-backed only where phase 1 proves support; otherwise it is software-only and labelled as such.

Phases 2 onward are refined only from what the phase 1 data proves.
