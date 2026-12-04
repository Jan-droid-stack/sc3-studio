# Changelog

## Unreleased

- Project started: repository, work queue and documentation skeleton.
- Hardware research: wrote up the first SC3 test run (device identity, interfaces, per-control results, compatibility matrix).
- Audio engine: lists devices and controls endpoint and per-app volume through standard Windows Core Audio (no UI yet).
- Volume curves (linear, logarithmic, custom), saved settings and a local log file for the mixer (logic only, not in the app yet).
- Mixer logic (channels, per-app assignment, device choice, meters, saved volumes) behind the empty window; apps keep their volume when the mixer starts.
- The chosen theme is remembered between app starts.
- Mixer window: four channel strips and a master with on-screen faders, meters, device pickers and app assignment, in four calm themes (Dark, Light, Graphite, Paper). Checked with fake audio only.
- Mixer redesign: the window now looks like a piece of graphite audio hardware, with carved fader tracks, tactile fader caps, dB marks, segmented meters and mute and solo keys with LEDs. Checked with fake audio only.
- Mixer modes on screen: each strip, including a new Mic strip, switches between Default (follows Windows, with an optional base level in dB) and Custom (SC3 Studio sets the volume). Checked with fake audio only.
- Diagnostic tool: `--pad-clips` saves short WAV clips of pad presses for analysis.
- Every slider can stay on the factory behaviour or take custom control; Mic channel and real Windows dB ranges of the SC3 (0 to +16 dB).
- Profiles: named snapshots of all mixer settings with five built-in starters (logic only, no window control yet).

- Profiles in the mixer window: pick a profile (Gaming, Discord, Streaming, Recording, Music or your own), see when it has unsaved changes, and save, rename or delete your own; switching asks before discarding changes. Checked with fake audio only.