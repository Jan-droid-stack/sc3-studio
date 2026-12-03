# Mixer and per-app volume

**Status: phase 2, in progress.** Audio engine (P2-1), curves and settings (P2-2) and the mixer logic (P2-3) are done and tested. There is no visible mixer screen until P2-4. Still software-only.

## What it is for

A digital mixer on screen with 4 or more large virtual faders, so volume can be set finely even though the SC3's faders have short travel. It does not depend on the SC3 being connected.

## Planned

- Per-application volume and mute (Windows audio sessions).
- Master volume and mute, device pickers, automatic device detection.
- Live meters with peak hold, channel names, numeric input.

## What exists today

The mixer view models in `SC3Studio.App` ([P2-3 note](../Verification/P2-3%20Mixer%20View%20Models.md)): channels with app assignment, master, device choice with fallback to the Windows default, meters, saved settings. A channel never overwrites an app's volume until it knows one (saved, chosen on screen, or read from the app).

The audio engine in `SC3Studio.Audio`: device lists and watching, volume, mute, per-app sessions and peak meters, with an in-memory fake for tests. See [System Map](../Engineering/System%20Map.md). Tasks and status are in [WORK_QUEUE.md](../WORK_QUEUE.md).

[Home](../SC3%20Studio.md) · [Volume curves and fine control](Volume%20Curves%20and%20Fine%20Control.md) · [Project map](../Project/Project%20Map.md)
