# Hardware research: FIFINE AmpliGame SC3

Status: no data yet. Filled in from the P1-2 diagnostic run on Jan's device (task P1-3).

## Safety rules for discovery

- Read and observe only.
- No firmware flashing, no undocumented or vendor-specific commands, no changes to persistent device settings.
- Every later write to the device needs a documented reason and Jan's OK.

## Device identity

| Field | Value |
| --- | --- |
| USB vendor id | untested |
| USB product id | untested |
| Interfaces | untested |

## Compatibility matrix

Values: **verified** (observed on Jan's device), **not possible** (shown not to work), **untested**.

| Capability | Status | Evidence |
| --- | --- | --- |
| Fader positions readable over HID | untested | |
| Button presses readable over HID | untested | |
| Mute state readable | untested | |
| Mute LED / state writable | untested | |
| RGB lighting controllable | untested | |
| Mic gain readable or controllable | untested | |
| USB Audio Class playback device | untested | |
| USB Audio Class capture device | untested | |

## Prior art

### DiegoVill15/fifine-sc3-pads

https://github.com/DiegoVill15/fifine-sc3-pads, MIT licence, Python 3.10+, Windows only. Reviewed 2026-12-03 (README, audio.py, detector.py, LICENSE). No code reused.

- States the SC3 has two HID interfaces: a media-keys interface and a vendor interface. The author read both passively and found nothing usable for the pads; no report layout is published.
- Detects the pads through audio instead: each pad injects a two-tone signal into the SC3 capture stream (WASAPI device "fifine SC3"). Pad A 1047/1568 Hz, B 1175/1760 Hz, C 1319/1976 Hz, D 1397/2093 Hz, classified in 40 ms blocks.
- Never writes to the device.
- No VID/PID, mute, RGB or mic gain information.

Implications for P1-2 (claims from a third party, not yet verified on Jan's device): log both HID interfaces, and also record the SC3 capture stream while the pads are pressed.
