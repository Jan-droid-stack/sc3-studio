# Hardware research: FIFINE AmpliGame SC3

Status: phase 1 data from Jan's device (task P1-3). Source: two `capture --audio` runs of the diagnostic tool on 2026-12-03 (raw logs are git-ignored and not part of the repository).

- Run 1, about 20:56: only "Fader 1" labelled. 0 HID reports.
- Run 2, 20:59: 158.6 s, 2 HID interfaces opened, 1 audio capture endpoint opened, 3170 audio blocks of 50 ms, 26 label markers (Fader 1 to 4, Pad A to D, Mute 1, Mute 2, Mic Monitor, Mute 4, idle). 0 HID reports.

"Observed" means seen in these two runs. "Not observed" means we did not see it; that is not proof that it is impossible.

## Safety rules for discovery

- Read and observe only.
- No firmware flashing, no undocumented or vendor-specific commands, no changes to persistent device settings.
- Every later write to the device needs a documented reason and Jan's OK.

## Device identity

| Field | Value | Source |
| --- | --- | --- |
| USB vendor id | 0x3142 | inventory |
| USB product id | 0x0C33 | inventory |
| Manufacturer string | MV-SILICON | inventory |
| Product string | fifine SC3 | inventory |
| USB serial string | 20190808 (looks like a generic value, not unique per unit) | inventory |

## Interfaces

| Interface | Windows name / class | Details |
| --- | --- | --- |
| Composite parent | USB Composite Device | `USB\VID_3142&PID_0C33` |
| MI_00 | "fifine SC3", class MEDIA | USB audio function. Provides the two audio endpoints below. MI_01 and MI_02 are not listed as separate devices; they are probably audio streaming interfaces (inference, not checked). |
| MI_03 | HID-compliant consumer control device | Application collection page 0x0C, usage 0x01. One input report, no report ID, 1 byte: 8 single-bit fields for usages 0xE9, 0xEA, 0xB5, 0xB6, 0xE2, 0xB3, 0xCD, 0xB7. No output or feature report. |
| MI_04 | HID-compliant vendor-defined device | Application collection page 0xFF00, usage 0x55AA. Input report 256 bytes, output report 256 bytes, feature report 8 bytes, all report ID 0, all usage 0xFF00:0x0001. The descriptor says nothing about what the bytes mean. |

Standard meanings of the MI_03 usages (from the USB HID usage tables, not observed on the device): 0xE9 Volume Up, 0xEA Volume Down, 0xB5 Scan Next Track, 0xB6 Scan Previous Track, 0xE2 Mute, 0xB3 Fast Forward, 0xCD Play/Pause, 0xB7 Stop. These are a hint about what the descriptor is able to report, nothing more. No such event was seen.

Audio endpoints (both Active, mix format 48000 Hz, 2 channels, 32 bit):

| Direction | Windows name |
| --- | --- |
| Render | Speakers (fifine SC3) |
| Capture | Microphone (fifine SC3) |

Windows exposes one stereo playback device and one stereo capture device. No separate per-channel or per-fader endpoints were seen.

## Per-control results (run 2)

Capture level is RMS in dBFS per 50 ms block. -120 dBFS is the tool's floor for digital silence. The idle segment (242 blocks) and the whole run outside the pad segments stayed at -120 dBFS except for the one burst in the Fader 2 segment. HID reports: 0 for every segment.

| Control | Blocks | Max level | Blocks above -80 dBFS | What the capture stream showed | HID reports |
| --- | --- | --- | --- | --- | --- |
| Fader 1 | 275 | -95.7 | 0 | No change from idle. Second run: same, no change. | 0 |
| Fader 2 | 146 | -56.5 | 59 | One smooth burst of about 3.2 s (fade in, plateau near -57 dBFS, fade out) with strong peaks at about 209 Hz and 418 Hz. Cause unknown; not seen in the other faders. | 0 |
| Fader 3 | 154 | -120 | 0 | No change from idle. | 0 |
| Fader 4 | 148 | -120 | 0 | No change from idle. | 0 |
| Pad A | 80 | -46.1 | 16 | Burst of about 0.8 s. Broadband content, peaks jump between bins from block to block. | 0 |
| Pad B | 74 | -16.0 | 20 | Burst of about 1.0 s, loudest of all pads. Broadband content. | 0 |
| Pad C | 79 | -31.5 | 34 | Burst of about 1.7 s. Broadband content. | 0 |
| Pad D | 106 | -29.5 | 39 | Burst of about 2.0 s. Broadband content, steady low peaks near 50 and 100 Hz in the second half. | 0 |
| Mute 1 | 159 | -120 | 0 | No change from idle. | 0 |
| Mute 2 | 91 | -120 | 0 | No change from idle. | 0 |
| Mic Monitor | 54 | -120 | 0 | No change from idle. | 0 |
| Mute 4 | 71 | -120 | 0 | No change from idle. | 0 |
| idle | 242 | -120 | 0 | Digital silence. | 0 |

Each pad was pressed once per segment as far as the data shows; it was not repeated, so repeatability is unknown. A "Mute 3" segment was not recorded.

### Check of the prior-art claim about pad tones

The claim: each pad injects a two-tone signal into the capture stream (A 1047/1568 Hz, B 1175/1760, C 1319/1976, D 1397/2093).

- Not confirmed. In all four pad bursts the two reported FFT peaks vary from block to block and are mostly outside those frequencies; no pad shows a stable pair. Across the whole run, 20 of about 6300 reported peaks fall within 25 Hz of any of the eight claimed tones, with no pattern.
- What was observed instead: each pad press puts a short audible-level burst into the capture stream (-46 to -16 dBFS) that is absent at idle. The bursts differ in length and level between pads A to D. That looks like pad audio (a sound or tone sequence) rather than a fixed two-tone marker, but this run did not record the audio itself, so the content is unknown.
- Possible reasons for the mismatch: the pads play device-stored sounds, the SC3 pad function sends a different signal than the other author's unit, firmware differs, or the 50 ms block FFT with two peaks is too coarse for this signal. None of these was tested.

## Compatibility matrix

Values: **verified** (observed on Jan's device), **not possible** (shown not to work), **untested** (not tested, or the test was inconclusive). Nothing is marked "not possible", because a null result in shared read mode cannot prove that.

| Capability | Status | Evidence |
| --- | --- | --- |
| Device identified by USB VID/PID | verified | 0x3142 / 0x0C33 in inventory. |
| USB Audio Class playback device | verified | "Speakers (fifine SC3)", Active, 48 kHz, 2 ch, 32 bit. Listed only; no audio was played to it. |
| USB Audio Class capture device | verified | "Microphone (fifine SC3)", Active, 48 kHz, 2 ch, 32 bit. Opened and recorded for 158.6 s. |
| Pad presses visible as audio in the capture stream | verified (that something happens); pad identity untested | Every one of the four pads produced a burst above -50 dBFS that idle does not have. Whether A to D can be told apart reliably is untested (one press each, differing length and level, no matching tones). |
| Pad tone pairs of the prior art (1047/1568 Hz and so on) | not observed | See the check above. |
| Fader positions readable over HID | not observed | 0 reports in 2 runs while each fader was moved. Could be explained by: Windows or the driver consuming the consumer-control reports before shared readers see them; the fader data living on the vendor interface and only being sent after a vendor command we are not allowed to send; faders being handled purely inside the device (audio mixing in hardware). Not distinguished. |
| Fader position visible in the capture level | not observed | Faders 1, 3 and 4 gave no signal at all. The Fader 2 burst is unexplained and was a single event. The capture stream was digital silence without any source, so fader travel on the capture path would not have been visible either way. |
| Button presses readable over HID (consumer control MI_03) | not observed | 0 reports while pads, mute buttons and the monitor button were pressed. The descriptor allows 8 standard media bits, but none were seen. The shared read may not get the reports, or none of these buttons use those usages. |
| Vendor interface MI_04 sends input unprompted | not observed | 0 reports during the whole run. The device may need a host command first. |
| Mute state readable | untested | No HID report; the capture stream was silent whether Mute 1, 2 or 4 were pressed, so the mic path gave no way to see a mute. Neither the audio muting behaviour nor the HID path was shown to work. |
| Mic Monitor state readable | not observed | 0 reports, no capture change. |
| Change the physical fader's dB range | not possible (2026-12-03) | FIFINE offers no control software for the SC3: its [FAQ](https://fifinemicrophone.com/blogs/news/sc3-faqs) says the SC3 is not compatible with fifine genie software, and its [input/output tutorial](https://intercom.help/fifine/en/articles/13608879-sc3-tutorial-how-fifine-sc3-s-input-output-work) says per-app control is done on the PC. Phase 1 saw no HID data from the faders. The range therefore lives in firmware with no documented protocol, and changing it would mean modifying firmware, which the safety rules forbid. |
| Mute LED / state writable | untested | No output report was sent (read-only rule). The vendor interface has a 256-byte output report, purpose unknown. |
| RGB lighting controllable | untested | No write was attempted. |
| Windows endpoint dB range of the SC3 playback and capture devices | verified (read only) | Read with the Windows endpoint volume API on 2026-12-04: both endpoints run from 0 dB (quietest) to +16 dB, in steps of about 0.0039 dB, and both were at +16 dB. Nothing was written. |
| Mic gain readable or controllable | readable (Windows capture level); writing untested | The capture endpoint's Windows level is readable (see the row above). Whether it changes the SC3's own mic gain is untested; no write was tried. |
| Software volume per app via Windows audio sessions | untested | Not part of phase 1; no device-specific part is needed to try it. |

## Prior art

### DiegoVill15/fifine-sc3-pads

https://github.com/DiegoVill15/fifine-sc3-pads, MIT licence, Python 3.10+, Windows only. Reviewed 2026-12-03 (README, audio.py, detector.py, LICENSE). No code reused.

- States the SC3 has two HID interfaces: a media-keys interface and a vendor interface. The author read both passively and found nothing usable for the pads; no report layout is published.
- Detects the pads through audio instead: each pad injects a two-tone signal into the SC3 capture stream (WASAPI device "fifine SC3"). Pad A 1047/1568 Hz, B 1175/1760 Hz, C 1319/1976 Hz, D 1397/2093 Hz, classified in 40 ms blocks.
- Never writes to the device.
- No VID/PID, mute, RGB or mic gain information.

Compared with Jan's device (this document): the two HID interfaces and the passive-read result with nothing usable agree. The pad tone pairs were not reproduced.

## What this means for phase 2 and 3

Plain facts, limited to what the data shows.

- The only signal from the controls that reached software in these runs was audio from the pads. Faders, mute buttons and the monitor button produced no HID report and no capture-level change.
- Reading fader positions from the device was not observed, so an app that follows the physical fader travel is not supported by data. If the faders do not report to the PC, compensating for fader travel in software cannot be based on reading them.
- Software volume per app (Windows audio sessions) does not depend on the SC3 at all and can be built without any device data. Whether it makes sense as a replacement for fader travel is a design decision, not something the data decides.
- Pad detection through the capture stream looks possible in principle (each pad press made a clear burst), but not with the prior-art tone pairs. A reliable detector needs a new recording of the raw audio of repeated presses per pad to see whether the pads can be told apart.
- The unexplained 209/418 Hz burst in the Fader 2 segment should be repeated before anything is built on it. It may be an external sound.
- The mute and monitor buttons were tested only for visible effects. The capture stream was digital silence the whole time, so the test says nothing about whether muting works on a live microphone.
- The dB range of the physical faders cannot be changed by software (see the matrix). The app instead offers, per slider, Default (factory behaviour, the app writes nothing) or Custom (a software curve on Windows volumes), plus a Mic channel that sets the SC3 microphone's Windows input level in dB on top of the physical slider. Planned (P2-5b).
- Writing to the device (LEDs, RGB, vendor reports) remains untested; each attempt needs a documented reason and Jan's OK first.

## Still untested

- Raw audio of repeated pad presses, to judge whether A to D can be separated.
- Repeat of Fader 2, and the same faders with a live signal in the capture path (microphone or audio played to the device).
- Mute and monitor buttons with a live microphone connected.
- HID reading in exclusive mode or with a different method than shared reads, and the missing "Mute 3" button.
- Any write to the device, including output and feature reports.
