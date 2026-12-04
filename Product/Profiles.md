# Profiles

**Status: logic done and tested (P5-1), UI next.** There is no profile picker in the window yet. See the [P5-1 note](../Verification/P5-1%20Profiles.md).

A profile is a named snapshot of every channel's settings (mode, base level, curve, assigned apps, mute) plus Master and Mic. Five built-in profiles exist from the first start: Gaming, Discord, Streaming, Recording and Music. They start as identical copies of the starting settings, with no volumes invented. You can save the current state into a profile, save it under a new name, and rename or delete your own profiles (built-in ones cannot be renamed or deleted, and one profile always remains).

Switching a profile follows each slider's mode: a Default slider keeps the factory behaviour and only gets an explicit base level; a Custom slider takes the saved software volume. Everything stays software-only on the PC ([Mixer and per-app volume](Mixer%20and%20Per-App%20Volume.md)).

Open point for the UI: switching replaces unsaved edits, so the window should warn or offer to save when the profile is shown as modified.

[Home](../SC3%20Studio.md) · [Volume curves and fine control](Volume%20Curves%20and%20Fine%20Control.md) · [Themes](Themes.md)
