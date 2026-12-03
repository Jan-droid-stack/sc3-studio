# Project map

SC3 Studio is an unofficial Windows companion app for the FIFINE AmpliGame SC3 USB mixer, not affiliated with FIFINE. The SC3 stays as it is; the software adds fine digital control, volume curves, per-app volume and microphone processing. Licence: MIT. Task status lives only in [WORK_QUEUE.md](../WORK_QUEUE.md).

| Phase | Goal | Status |
| --- | --- | --- |
| 1 | Hardware discovery | Done |
| 2 | Digital mixer (software only) | In progress: audio engine done |
| 3 | Hardware integration (only what phase 1 proved; so far pad detection via audio) | Not started |
| 4 | Microphone processing and routing | Not started |
| 5 | Profiles and button actions | Not started |
| 6 | UI refinement and performance | Not started |
| 7 | Installer and documentation | Not started |

Key finding from phase 1: faders and buttons sent no HID reports, so fader compensation is software-only ([Hardware support](../Product/Hardware%20Support.md)). Full phase list: [ROADMAP.md](../ROADMAP.md).

[Home](../SC3%20Studio.md) · [Resume checkpoint](Resume%20Checkpoint.md) · [Needs Jan](Needs%20Jan.md) · [Vault maintenance](Vault%20Maintenance.md)
