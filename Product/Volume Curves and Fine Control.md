# Volume curves and fine control

**Status: logic done and tested (task P2-2, 40 tests pass), not yet visible in the app.** The sliders and settings screen come with P2-3 and P2-4. Still software-only.

## Software-only

The test run found no HID reports from the faders, so the app cannot read their position ([Hardware research](../HARDWARE_RESEARCH.md)). Curves and fine control therefore act on the on-screen faders and are labelled as software-only. They do not change how the physical SC3 faders behave.

## What exists

- Curves: linear, logarithmic (default floor -60 dB) and custom points. Invalid options are rejected with an error, not silently clamped.
- Minimum and maximum volume, bottom and top dead zones, fine step.
- An inverse, so the screen can show a volume that changed elsewhere.
- Settings saved locally ([Local Data and Privacy](../Engineering/Local%20Data%20and%20Privacy.md)). Details: [P2-2 note](../Verification/P2-2%20Curves%20Settings%20and%20Logging.md).

## Physical faders

The SC3's physical faders keep their factory dB range; software cannot change it ([Hardware research](../HARDWARE_RESEARCH.md)). **Planned (P2-5b, in progress):** each slider is either Default (factory behaviour, the app writes nothing) or Custom (a software curve on Windows volumes). A Mic channel would set the SC3 microphone's Windows input level in dB on top of the physical slider.

[Home](../SC3%20Studio.md) · [Mixer and per-app volume](Mixer%20and%20Per-App%20Volume.md) · [Hardware support](Hardware%20Support.md)
