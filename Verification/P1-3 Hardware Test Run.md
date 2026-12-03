# P1-3: hardware test run

Commit `77b457e`, 2026-12-03. Full data: [Hardware research](../HARDWARE_RESEARCH.md).

## What was done

Jan ran the [diagnostic utility](P1-2%20Diagnostic%20Utility.md) twice with the SC3 connected (`capture --audio`). Claude wrote up the results and a compatibility matrix.

- Run 1 (about 20:56): only "Fader 1" labelled; 0 HID reports.
- Run 2 (20:59): 158.6 s, 2 HID interfaces and 1 audio capture endpoint opened, 3170 audio blocks of 50 ms, 26 label markers; 0 HID reports.

## What it showed

- Device: USB 0x3142 / 0x0C33, "fifine SC3": one stereo playback and one stereo capture device (48 kHz), two HID interfaces (consumer control, vendor-defined).
- No HID report for any fader, pad or button.
- Each pad press made an audio burst in the capture stream (-46 to -16 dBFS), but not with the pad tone pairs from the prior art.
- Fader 2 gave one unexplained burst (about 209 Hz and 418 Hz); other faders and the mute and monitor buttons showed nothing.

## Not verified

- Pads were pressed once each, so repeatability and telling A to D apart are unknown.
- The capture stream was silent, so mute and monitor were not tested with a live microphone.
- HID was read in shared mode only; no exclusive read, no writes (LEDs, RGB, vendor reports) and no mic gain.
- No "Mute 3" segment was recorded.
- Raw logs are git-ignored and not part of the repository.

[Verification index](Verification%20Index.md) · [Development timeline](../Changelog/Development%20Timeline.md) · [Work queue](../WORK_QUEUE.md)
