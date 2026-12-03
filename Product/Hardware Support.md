# Hardware support

Only what was seen on Jan's SC3 in two runs on 2026-12-03 counts as verified. Details and evidence: [Hardware research](../HARDWARE_RESEARCH.md) and [P1-3 note](../Verification/P1-3%20Hardware%20Test%20Run.md).

| Capability | Status |
| --- | --- |
| Identify the SC3 (USB 0x3142 / 0x0C33) | Verified |
| Windows playback and capture devices | Verified (listed; capture recorded for 158.6 s) |
| Pad presses visible as audio bursts | Verified that something happens; telling pads apart is untested |
| Faders, mute and monitor buttons over HID | Not observed (0 reports) |
| Windows volume range of the playback and capture devices | Verified (read only): 0 to +16 dB in steps of about 0.0039 dB, both currently at +16 dB |
| Mute state, LEDs, RGB, mic gain | Untested |
| Change how many dB a physical slider moves | Not possible: the range is in firmware and FIFINE publishes no protocol or software for it |

"Not observed" is not proof that it is impossible. Nothing writes to the device ([Hardware Safety](../Engineering/Hardware%20Safety.md)).

[Home](../SC3%20Studio.md) · [Pads](Pads.md) · [Volume curves and fine control](Volume%20Curves%20and%20Fine%20Control.md)
