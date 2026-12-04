# P5-1: profiles (logic only)

Commit `ba14f76`, 2026-12-04. Design: [ARCHITECTURE.md](../ARCHITECTURE.md). Product note: [Profiles](../Product/Profiles.md).

## What was built

- Settings version 5 stores named profiles: a snapshot of every app channel plus Master and Mic (name, mode, base level, curve, assigned apps, mute, saved volume), next to the live mixer settings, with the active profile name and a modified flag.
- First run creates five built-in profiles (Gaming, Discord, Streaming, Recording, Music), identical copies of the starting settings with no invented volumes. Files from versions 1 to 4 keep every setting and get one profile named "Default". A file from a newer version is still never overwritten.
- `MixerViewModel`: read-only `Profiles`, two-way `ActiveProfile`, `IsProfileModified`, and `SaveProfileCommand`, `SaveProfileAsCommand`, `RenameProfileCommand`, `DeleteProfileCommand`. Names must be unique ignoring case and not blank. Built-in profiles cannot be renamed or deleted, and at least one profile always remains. Saving over a built-in profile is allowed.
- Switching a profile goes through the normal channel rules: a Default-mode channel never gets a volume written except an explicit base level; Custom channels apply their saved volume and mute; solo is cleared and solo mutes are undone first.

## Verification

Reviewed by Claude. `dotnet build` and `dotnet test` were run on a clean copy of the last commit plus only the P5-1 files (the main tree contains unfinished ACP work from another task whose project does not build yet): 0 warnings, 0 errors, 91 tests passed (88 before plus 3 new profile tests, with the settings tests extended for migration).

## Not verified

- Real Windows audio on profile switch (fake engine only).
- Switching a profile replaces unsaved mixer edits without asking. The window must warn or offer to save when `IsProfileModified` is true.
- Switching to a profile with Custom Master or Mic writes that profile's saved level to the Windows device.
- Which profile a user expects to see modified after external volume changes: those are saved as live settings but do not set the modified flag.

[Verification index](Verification%20Index.md) · [Development timeline](../Changelog/Development%20Timeline.md) · [Mixer and per-app volume](../Product/Mixer%20and%20Per-App%20Volume.md)
