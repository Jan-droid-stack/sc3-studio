# Hardware safety

Rules for every tool and feature that touches the SC3:

- Read and observe only.
- No firmware flashing, no undocumented or vendor-specific commands, no changes to persistent device settings.
- Every later write to the device (LEDs, RGB, vendor reports) needs a documented reason and Jan's OK first.
- The app only claims features that were verified on a real device ([Hardware support](../Product/Hardware%20Support.md)).

The diagnostic tool follows this: it opens HID with a shared read handle, sends no output or feature reports, and changes no Windows audio setting ([Diagnostic Utility](../Reference/Diagnostic%20Utility.md)).

Source: [HARDWARE_RESEARCH.md](../HARDWARE_RESEARCH.md).

[Home](../SC3%20Studio.md) · [System map](System%20Map.md)
