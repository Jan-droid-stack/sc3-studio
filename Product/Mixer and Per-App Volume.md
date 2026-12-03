# Mixer and per-app volume

**Status: phase 2, in progress.** The audio engine exists (P2-1 done); the mixer screen does not yet.

## What it is for

A digital mixer on screen with 4 or more large virtual faders, so volume can be set finely even though the SC3's faders have short travel. It does not depend on the SC3 being connected.

## Planned

- Per-application volume and mute (Windows audio sessions).
- Master volume and mute, device pickers, automatic device detection.
- Live meters with peak hold, channel names, numeric input.

## What exists today

The audio engine in `SC3Studio.Audio`: device lists and watching, volume, mute, per-app sessions and peak meters, with an in-memory fake for tests. See [System Map](../Engineering/System%20Map.md). Tasks and status are in [WORK_QUEUE.md](../WORK_QUEUE.md).

[Home](../SC3%20Studio.md) · [Volume curves and fine control](Volume%20Curves%20and%20Fine%20Control.md) · [Project map](../Project/Project%20Map.md)
