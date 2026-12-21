<div align="center">

![SYNORA CONTINUM — Your hardware. One ecosystem.](./synora.svg)

**Your hardware. One ecosystem.**

**English** · [Русский](README.md)

</div>

# SYNORA CONTINUM

> **You don’t install SYNORA on a device. You connect the device to SYNORA.**

SYNORA CONTINUM brings PC monitoring and lighting controls into one window. It automatically detects hardware at startup and keeps settings on your PC. It works offline without an account.

The idea grew out of Nord RAM. We wanted to pick a color, save a profile and close the app. Our goal is to keep that experience just as simple across popular PC components from different manufacturers.

**Windows 11 x64 · Version 0.3.1 is in local testing.** This repository currently contains project information only. Source code and public builds are not available yet.

## One window for your PC

| View | What you can do |
| --- | --- |
| **Overview** | Check your hardware, copy the configuration and review the last 60 CPU, GPU and memory samples. |
| **RGB** | Select memory modules and lighting zones, preview colors, save a profile and restore it at sign-in. |
| **Pulse** | Check CPU and GPU temperatures, GPU power, coolant temperature and pump speed. |
| **Settings** | Choose a language, accent color, polling interval and tray behavior. Transfer settings using JSON. |

## How hardware discovery works

SYNORA identifies components at startup. After a hardware change, you can scan again from Settings. There’s no need to select a manufacturer or model manually.

**Discovery, monitoring and control are verified separately.** For example, SYNORA may detect a cooler and read its pump speed before we can safely adjust it. The fan curve in version 0.3.1 is a preview only.

Lighting control has been tested on a limited set of memory modules. Available readings depend on the sensors in your PC. Some features require PawnIO and Windows approval once per session. Basic monitoring works without elevated access.

## More devices, the same simple interface

We aim to support popular CPUs, graphics cards, motherboards, memory, cooling systems and RGB controllers inside the PC. Three principles guide each new integration.

- **Show what matters.** Offer controls that work with the hardware in your PC.
- **Keep it lightweight.** Modules share one source of readings. Sensor polling pauses when the window is minimized.
- **Verify compatibility.** First confirm that the device is detected and reports accurate data. Then test control commands separately.

## Platform roadmap

We currently test SYNORA on Windows 11 x64. We plan to support *nix systems, starting with Linux, including NixOS. There is no release date yet.

[Request a device or report an issue](https://github.com/mindtered/SYNORA-CONTINUM/issues) · Include the model and the feature you need. Please omit serial numbers and computer names.

---

<div align="center">

**Don't replace. Connect.**

*Complexity within. Simplicity beyond.*

<sub>SYNTHARIDA Research Division · 2026</sub>

</div>
