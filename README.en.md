<div align="center">

![SYNORA CONTINUM — Your hardware. One ecosystem.](./synora.svg)

**Your hardware. One ecosystem.**

**English** · [Русский](README.md)

</div>

# SYNORA CONTINUM

> **You don’t install SYNORA on a device. You connect the device to SYNORA.**

It started with four sticks of RAM. We wanted to pick one or all four, set a color, save a profile and close the app. That became Nord RAM. The same idea now guides how we bring other PC components into SYNORA.

SYNORA CONTINUM brings hardware monitoring and lighting controls into one window. Settings stay on your PC. The app works offline without an account.

**Windows 11 x64 · Version 0.3.1 is in local testing.** This repository currently contains project information only. Source code and public builds are not available yet.

## One window for your PC

| View | What you can do |
| --- | --- |
| **Overview** | Check your hardware, copy the configuration and review the last 60 CPU, GPU and memory samples. |
| **RGB** | Select memory modules and lighting zones, preview colors, save a profile and restore it at sign-in. |
| **Pulse** | Check CPU and GPU temperatures, GPU power, coolant temperature and pump speed. |
| **Settings** | Choose a language, accent color, polling interval and tray behavior. Transfer settings using JSON. |

## Compatibility

We verify discovery and control separately. Support currently depends on the exact hardware and controller.

| Hardware | Verified in local testing |
| --- | --- |
| Thermaltake TOUGHRAM DDR4 on MSI X470 Gaming Pro Max | Lighting for four ENE modules with five zones each. Effects apply to a whole module. |
| AMD Ryzen 7 5700X | Load, Windows-reported clock and Tctl/Tdie temperature via PawnIO. |
| NVIDIA GeForce RTX 2070 SUPER | Load, temperature, clock, power and VRAM usage via NVML. |
| NZXT Kraken X2 | Coolant temperature, radiator fan speed and pump speed. |
| NZXT Smart Device V2 | Detection only. Controls are pending. |

**Hardware access.** Ryzen temperature readings and memory lighting require PawnIO. Windows asks for UAC approval once per session. You can turn access off in the app and keep basic monitoring running.

The fan curve is a preview only. It does not change fan speeds. Missing readings appear as “Unavailable.”

## Up next

- Test ring and logo lighting on the Kraken X2.
- Identify available lighting channels on the Smart Device V2.
- Reduce tray memory use and test recovery after sleep.

[Request a device or report an issue](https://github.com/mindtered/SYNORA-CONTINUM/issues) · Include the model and the feature you need. Please omit serial numbers and computer names.

---

<div align="center">

**Don't replace. Connect.**

*Complexity within. Simplicity beyond.*

<sub>SYNTHARIDA Research Division · 2026</sub>

</div>

