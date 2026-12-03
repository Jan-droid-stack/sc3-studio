# Vault maintenance

This repository is also an Obsidian vault. Open the repository folder as a vault; `.obsidian/` is git-ignored, so settings stay private. Links are standard relative Markdown links, so they work in Obsidian and on GitHub. Use `%20` or `<angle brackets>` for spaces.

## After each verified task

1. Add a note in `Verification/` (what was built, how it was verified, commit, what was not verified).
2. Add a row to [Development timeline](../Changelog/Development%20Timeline.md).
3. Update the [Verification index](../Verification/Verification%20Index.md) and the handoff in [WORK_QUEUE.md](../WORK_QUEUE.md).
4. Update the [Product](../SC3%20Studio.md#browse-by-area) and [Engineering](../Engineering/System%20Map.md) notes the task affects (feature status, system map, safety and privacy rules). Mark planned features as planned, never as working.
5. Add a line to the short [CHANGELOG.md](../CHANGELOG.md) if users would care.
6. Link every new note from an index and from at least one related note.

## Public repository rules

Never put these in the vault or anywhere in the repo: personal data, serial numbers of other devices, credentials, or raw diagnostic logs. Private material stays in the git-ignored `logs/`. Keep only the numbers and conclusions that help someone verify a result.

[Home](../SC3%20Studio.md) · [Verification index](../Verification/Verification%20Index.md)
