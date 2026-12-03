# P2-5a: solo and dB values

Commit `3d3e5a5`, 2026-12-03. Builds on [P2-3 mixer view models](P2-3%20Mixer%20View%20Models.md).

## What was built

- `ChannelViewModel`: two-way `Solo`, read-only `IsSoloMuted`, `VolumeDb` and `PeakDb` (`20 * log10(value)`, and 0 shows as -96 dB). `PeakDb` follows the live meter level and changes with it, not the peak-hold marker.
- `MixerViewModel`: while any channel is soloed, the other channels' apps are muted in Windows. A channel's own `Mute` is never changed or saved by solo; clearing solo writes the real mute state back, also to apps that started during solo. Sessions that appear, move to another channel or are unassigned during solo are handled. Solo is not saved in settings and has no effect on Master. When the mixer shuts down or the output device changes, solo mutes are undone.

## Verification

Reviewed by Claude: solo cannot change the saved mute, external mute changes do not loop back, state changes happen on the UI thread, and meter notifications reuse event arguments. `dotnet build` gave 0 warnings and 0 errors (including the UI session's unfinished files, which compiled), and `dotnet test` passed 68.

## Not verified

- Real Windows apps: only the in-memory engine was used, so no real session was muted.
- If the app is killed or crashes during solo, the soloed-out apps stay muted in Windows until unmuted by hand or the mixer runs again.
- Toggling solo writes each channel's mute state to its apps, which overrides a mute set outside the app at that moment.
- Whether the UI shows solo and dB as intended (UI session's work).

[Verification index](Verification%20Index.md) · [Development timeline](../Changelog/Development%20Timeline.md)
