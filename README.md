<div align="center">

![SYNORA CONTINUM — Your hardware. One ecosystem.](./synora.svg)

**Your hardware. One ecosystem.**

**English** · [Русский](README.ru.md) · [Project principles (RU)](PRINCIPLES.md)

[**Download 0.8.0 Preview for Windows x64**](https://github.com/mindtered/SYNORA-CONTINUM/raw/refs/heads/main/downloads/Synora-0.8.0-win-x64.zip) · [SHA-256](downloads/SHA256SUMS.txt)

</div>

# SYNORA CONTINUM

> **You don’t install SYNORA on a device. You connect the device to SYNORA.**

SYNORA CONTINUM brings PC monitoring, addressable RGB lighting and cooling control into one local app. It works offline without an account or ads. This preview supports a limited set of devices.

## Getting started

1. Extract the **entire ZIP** into its own folder. Exit any older version from the system tray and run `bin\Synora.exe`. This unsigned preview requires Windows x64 and .NET Framework 4.8. To switch to English, open **Настройки → Язык** and select **English**.
2. Start with **Overview** and **Pulse**. Basic monitoring works without administrator privileges. Some CPU, motherboard and DDR features require a separate [PawnIO](https://pawnio.eu/) installation and the **Hardware access** setting.
3. Close other apps that control the same devices before applying changes. Run only one fan controller at a time.

On first launch, version 0.8 reads your previous settings and saves changes to `%LOCALAPPDATA%\SynoraContinum\settings-08.json`. You can enable startup manually in Settings.

## New in 0.8 · Optional Sync profiles

1. Enable **Sync** in Settings to show **Combined profiles** in Overview.
2. Set up lighting in RGB and, optionally, cooling curves in Pulse.
3. Choose **Save current**, select the components to include and name the profile.
4. Select the profile and choose **Apply**. Cooling changes require confirmation. Combined profiles never apply automatically.

Sync captures the current editor settings, including unsaved changes. It saves all DDR zones, selected NZXT lighting zones and selected Smart fan channels. Turning off Sync hides the panel and keeps your profiles.

If a required device is missing, SYNORA stops before applying the profile. If a connection fails during a write, some devices may already have changed. There is no automatic rollback.

## Hardware support

| Section | Features and limits |
| --- | --- |
| Overview | Windows system information, CPU, memory, storage and charts |
| Pulse | NVIDIA via NVML, available motherboard sensors via LibreHardwareMonitor and a dedicated Ryzen 7 5700X temperature adapter |
| RGB | NZXT Kraken X2 (170E), Smart Device V2 (2006), compatible accessories and four TOUGHRAM DDR4 modules on the tested ENE and SMBus configuration |
| Cooling | Hardware curves based on Kraken coolant temperature and experimental software curves for three Smart Device V2 PWM channels |

SYNORA ships with its adapters and loads them after hardware detection. A device can appear in the system inventory even when control is unavailable. See the [detection rules](src/Core.cs).

**Cooling.** Check actual RPM and temperatures after changing curves. Keep SYNORA running for Smart Device software curves. On exit or loss of sensor data, the helper requests 100% duty on controlled channels. The command may fail if USB disconnects, Windows freezes or both processes terminate. SYNORA cannot restore previous CAM curves. See the [guide in Russian](GUIDE.md).

## Development

Use PowerShell 7 on Windows x64. Run `.\Build.ps1` then `.\Test.ps1`. Restore downloads pinned NuGet packages and verifies their hashes. Offline tests cover adapter selection and profile serialization. Applying combined profiles to physical devices has not yet been tested.

[Dependencies and licenses](THIRD-PARTY.md) · [Issues](https://github.com/mindtered/SYNORA-CONTINUM/issues)

**Don't replace. Connect.**<br>
*Complexity within. Simplicity beyond.*
