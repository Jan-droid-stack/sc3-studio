# P5-2 Profile picker

Task P5-2 · commit: see the [timeline](../Changelog/Development%20Timeline.md) · checked 2026-12-04

## What was built

The profile logic from [P5-1](P5-1%20Profiles.md) is now visible in the mixer window, in the same materials as the rest of the [design system](../DESIGN.md) (no new colours).

- A **profile row** under the window title, built like a hardware preset selector: a recessed display with the profile name, previous and next keys, and a **Modified** mark (a lit LED and a quiet label) that appears when the profile has unsaved changes.
- Keys: **Save** (into the current profile), **Save as** (inline name entry, creates your own profile and selects it), **Rename** and **Delete**. Rename and Delete are disabled for the built-in profiles (Gaming, Discord, Streaming, Recording, Music, Default); they follow the view model's own rules instead of a copy of the list.
- **Switching discards unsaved changes**, so when the profile is modified and you pick another one (from the list, or with the previous and next keys), an inline prompt asks: **Save** (saves, then switches), **Discard** (switches), or **Cancel** (stays on the current profile with its changes). Escape cancels. When the profile is not modified, it switches straight away.
- Save as and Rename use the same inline bar with a name box: Enter confirms, Escape cancels, and the confirm key stays disabled while the name is empty or already used. Delete asks "This cannot be undone" first.
- Keyboard: every control is a normal tab stop with the 2 px accent focus ring; the prompt moves focus to its first action (Save, the name box, or Cancel for Delete). Every control has an automation name.
- The window is now 1060 × 900 by default (minimum 620 × 880) so the extra rows do not squeeze the strips.
- Code-behind: only the prompt logic and the picker hook. It adds no view-model members and edits no view model, Core, Audio or tests.

## How it was verified

- `dotnet build`: 0 warnings. `dotnet test`: 107 tests pass.
- App run only with `--fake-audio`, closed and confirmed gone after each run; the settings folder from the test runs was deleted. Everything was driven through Windows UI Automation by the controls' automation names.
- Flow checks by screenshot: set Chat to Custom (profile shows Modified) and open the picker; choose Music, which shows the unsaved-changes prompt while the picker snaps back to Gaming; Save as "Stage", which creates and selects Stage with Rename and Delete enabled; Delete shows its confirmation. Compact width (620 px, Light theme) with the prompt open does not clip.

![Profile selector, closed and open](../Attachments/P5-2-profiles.png)

![Unsaved-changes prompt](../Attachments/P5-2-unsaved-prompt.png)

## Not verified

- The Save, Discard and Cancel buttons, Rename, Delete and the keyboard flow (Tab, Enter, Escape) were not clicked or typed through; only the prompts and their results for Save as were checked by screenshot.
- Switching profiles was not checked against real audio.
- With very many profiles the list scrolls inside the picker; not tried.
- Only Graphite and Light were looked at with the new row; Dark and Paper use the same tokens.

[Home](../SC3%20Studio.md) · [Verification index](Verification%20Index.md) · [Profiles](../Product/Profiles.md) · [P5-1 profiles](P5-1%20Profiles.md)
