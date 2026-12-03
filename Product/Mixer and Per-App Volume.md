# Mixer and per-app volume

**Status: phase 2, in progress.** Audio engine (P2-1), curves and settings (P2-2), the mixer logic (P2-3) the mixer window (P2-4) and its redesign with Default and Custom modes (P2-5) are done. The window is checked only with the fake audio engine so far, not against real apps. Still software-only.

## What it is for

A digital mixer on screen with 4 or more large virtual faders, so volume can be set finely even though the SC3's faders have short travel. It does not depend on the SC3 being connected.

## Planned

- Per-application volume and mute (Windows audio sessions).
- Master volume and mute, device pickers, automatic device detection.
- Live meters with peak hold, channel names, numeric input.

## What exists today

The mixer window ([P2-5 redesign](../Verification/P2-5%20Mixer%20Redesign.md), [P2-4 note](../Verification/P2-4%20Mixer%20Window.md), [themes](Themes.md), [design system](../DESIGN.md)): a Mic strip for the selected input, four channel strips and a master with faders, percent and dB readouts, fine keys, mute and solo, segmented meters with peak hold and dB marks, and assigned apps; device pickers; a list of running apps with a channel picker. Every strip has a **Default** mode (follows Windows and changes nothing, with an optional base level in dB; "Factory" means none) and a **Custom** mode (SC3 Studio sets the volume with the fader, fine keys and dB input). These are on-screen faders; the SC3's own faders are not read by the PC, and their range can only be changed by its firmware.

The mixer view models in `SC3Studio.App` ([P2-3 note](../Verification/P2-3%20Mixer%20View%20Models.md)): channels with app assignment, master, device choice with fallback to the Windows default, meters, saved settings. A channel never overwrites an app's volume until it knows one (saved, chosen on screen, or read from the app).

The audio engine in `SC3Studio.Audio`: device lists and watching, volume, mute, per-app sessions and peak meters, with an in-memory fake for tests. See [System Map](../Engineering/System%20Map.md). Tasks and status are in [WORK_QUEUE.md](../WORK_QUEUE.md).

[Home](../SC3%20Studio.md) · [Volume curves and fine control](Volume%20Curves%20and%20Fine%20Control.md) · [Project map](../Project/Project%20Map.md)
