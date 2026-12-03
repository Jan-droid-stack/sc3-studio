# P2-5b and P2-5c: slider modes, base level, Mic and real endpoint dB ranges

Commit `PENDINGB`, 2026-12-04. Builds on [P2-3](P2-3%20Mixer%20View%20Models.md) and [P2-5a](P2-5a%20Solo%20and%20dB.md). Design: [ARCHITECTURE.md](../ARCHITECTURE.md).

## What was built

- Every slider (app channels, Master and a new Mic channel) has a mode. **Default** is the factory behaviour: the app follows Windows and never writes, except an explicit base level (`BaseDb`) the user typed. **Custom** is the software curve, volume, mute and solo from the earlier tasks. Old settings files load every slider as Default.
- Master and Mic work in the endpoint's native dB range. The engine can now read an endpoint's dB value, minimum, maximum and step, and set the level in dB (`GetEndpointVolumeStateAsync`, `SetEndpointVolumeDbAsync`, with a matching fake).
- Settings schema version 4: per channel `mode` and `baseDb`, plus `master` and `mic` entries.

## Fix during verification: 0 dB is a real level

Codex used `BaseDb = 0` to mean "no base level". On the SC3 endpoints the range is 0 to +16 dB, so 0 dB is the quietest level and could never be set. `BaseDb` is now nullable: `null` means no base level (the default), and any number in range, including 0, is a real level. Settings files older than version 4 that contain 0 load as null; version 4 files keep 0 as a real value. New tests cover both cases and 0 dB on an endpoint with a 0 to 16 dB range.

## Verification

Reviewed by Claude against the Default-mode rules: Default never writes except an explicit `BaseDb`; it follows external changes; switching mode or starting the app does not change a volume; solo only affects Custom channels. `dotnet build` 0 warnings, 0 errors; `dotnet test` 88 passed (86 from Codex plus 2 new). A read-only probe on Jan's SC3 measured the endpoint range, see [Hardware research](../HARDWARE_RESEARCH.md). No real volume was written.

## Not verified

- Real writes on the SC3 endpoints in dB (only the fake engine and a read-only probe were used).
- A solo-muted channel that is switched to Default stays muted in Windows until unmuted.
- The window: it must bind to the nullable `BaseDb` (blank field means no base level); this is the UI session's change.

[Verification index](Verification%20Index.md) · [Development timeline](../Changelog/Development%20Timeline.md) · [Volume curves](../Product/Volume%20Curves%20and%20Fine%20Control.md)
