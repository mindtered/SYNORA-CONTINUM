<div align="center">

![SYNORA CONTINUUM — Your hardware. One ecosystem.](./synora-continuum.svg)

**Your hardware. One ecosystem.**

**English** · [Russian](README.ru.md) · [Project principles (RU)](PRINCIPLES.md)

[**Download 0.9.10 Preview for Windows x64**](https://github.com/mindtered/SYNORA-CONTINUUM/raw/refs/heads/main/downloads/Synora-0.9.10-win-x64.zip) · [SHA-256](downloads/SHA256SUMS.txt)

</div>

# SYNORA CONTINUUM

> **You don’t install SYNORA on a device. You connect the device to SYNORA.**

SYNORA CONTINUUM brings PC monitoring, addressable RGB lighting and cooling control into one local app. It works offline without an account or ads. This preview supports a limited set of devices.

## Getting started

1. Extract the **entire ZIP** into its own folder. Exit any older version from the system tray and run `bin\Synora.exe`. This unsigned preview requires Windows x64 and .NET Framework 4.8. To switch to English, open **Настройки → Язык** and select **English**.
2. Start with **Overview** and **Pulse**. Basic monitoring works without administrator privileges. Some CPU, motherboard and DDR features require a separate [PawnIO](https://pawnio.eu/) installation and the **Hardware access** setting.
3. Close other apps that control the same devices before applying changes. Run only one fan controller at a time.

On first launch, version 0.9.10 reads your previous settings and saves changes to `%LOCALAPPDATA%\SynoraContinuum\settings-099.json`. You can enable startup manually in Settings.

## 0.9.10 · Cooling curves

Expand the radiator and pump separately. Both use the same Kraken sensor. Copy from the other channel to replace the current draft curve. The pump keeps a 60% minimum. Choose Idle, Balance or Game in Pulse. Click a device row to expand its curves. Drag the points and apply the whole profile, or save without changing hardware. Flow switches saved profiles. CPU clock is an estimated average. GPU clock follows live driver readings.

CPU, GPU and hotter-of-two curves have 14 points from 30 to 95 °C. Keep SYNORA running for software control. Kraken X2 stores radiator and pump curves with 5 coolant points from 30 to 50 °C and full output at 50 °C. The common scale extends to 95 °C. Coolant output stays at 100% beyond 50 °C. Software curves require at least 85% from 80 °C and 100% at 95 °C. Review migrated settings before applying.

## 0.9.7 · Desktop widgets

Enable **Pulse** or **Flow** in Settings. Both are off by default. These compact, borderless windows share the existing sensor poll and run inside SYNORA. Pulse shows CPU, GPU and memory. Flow shows coolant temperature, radiator and pump RPM. A dash means no reading.

Drag a heading to move a widget. Adjust background opacity, lock positions or enable always-on-top. Keep SYNORA running in the tray for live updates. At sign-in, enabled widgets keep the app in the tray. Exiting closes both windows.

## 0.9.6 · GeForce lighting preview

**RGB → GPU** appears on a single NVIDIA GPU from ASUS, Gigabyte, MSI or Palit only when [NVIDIA NVAPI](https://github.com/NVIDIA/nvapi/blob/main/nvapi.h) reports accessible RGB or RGBW zones. ROG, AORUS and Gaming branding alone does not establish compatibility. Cards requiring proprietary lighting controllers, Radeon cards and multi-NVIDIA systems are outside this preview.

Choose one zone or all color zones. Set a static color, brightness and RGBW white level, turn the selection off or restore its original values before rescan or exit. GPU presets store color and levels locally. Hardware Report includes the PCI subsystem model code when available. No lighting polling or startup writes. Tested with synthetic zones and a real no-zone card. Physical LED output remains unverified.

## 0.9.5 · USB motherboard lighting preview

| Controller | USB IDs |
| --- | --- |
| ASUS Aura | `0B05:19AF`, `0B05:1939`, `0B05:18F3` |
| Gigabyte RGB Fusion | `048D:8297`, `048D:8950`, `048D:5702`, `048D:5711` |
| ASRock Polychrome | `26CE:01A2` |

**RGB → board brand** appears when the board vendor, one matching controller and a compatible HID interface agree. Hardware Report shows the detection result. Apply a static color, breathing or off to all available zones together. Board profiles are local. Only **Apply** sends lighting commands. No automatic rollback or per-LED control for these boards.

Experimental. Tested with synthetic inventories and protocol frames only. Real LED output still needs confirmation. Protocol references include [ASUS Aura](https://github.com/liquidctl/liquidctl/blob/main/liquidctl/driver/aura_led.py) · [Gigabyte RGB Fusion](https://github.com/CalcProgrammer1/OpenRGB/tree/master/Controllers/GigabyteRGBFusion2USBController) · [ASRock Polychrome](https://github.com/CalcProgrammer1/OpenRGB/tree/master/Controllers/ASRockPolychromeUSBController).

## 0.9.4 · Appearance and RGB conflicts

Choose a light or dark theme in **Settings**. Pick one of six accents or use **+** for a custom color. Interface contrast adjustments leave LED colors unchanged.

Opening **RGB** checks running processes once for known apps that may compete for detected hardware. Close the relevant app and select **Recheck**. The notice uses process names, so it cannot confirm device ownership. It adds no background polling and never closes other programs.

## 0.9.3 · MSI motherboard lighting preview

**RGB → MSI board** is enabled for MSI X470 GAMING PRO MAX (MS-7B79), revision 4.0. Board lighting and JRGB share a color sequence. Pick a static color, breathing, a two-color cycle or off. Each channel has 16 levels. The preview shows the nearest hardware color. These are shared RGB controls with no per-LED addressing.

Close competing RGB software, enable Hardware access and choose **Check chip**. The helper requires a Nuvoton NCT6795D (D352) on the expected port. Checking the chip reads the lighting configuration without applying an effect. Only **Apply** and **Restore original** change lighting. Saved profiles load into the editor for manual application. The original state is held in the helper until restored, disconnected or closed. Restore before disabling access if you want to undo the change. A failed transfer can prevent rollback.

Board detection and the editor were tested on the target PC. Output and rollback were tested against simulated registers. Physical color output is unverified. Protocol references include [MSIRGB](https://github.com/ixjf/MSIRGB/blob/master/MSIRGB.DLL/logic/Lighting.cpp) and [msi-rgb](https://github.com/nagisa/msi-rgb/blob/master/src/main.rs).

## 0.9.2 · Experimental DDR4 lighting

**RGB → DDR** supports a static color per module, group selection, off and local presets for one to four identical DDR4 UDIMMs on AMD SMBus 1022:790B. The following paths have synthetic tests only. A matching part number is only a candidate.

| Family | Required controller check |
| --- | --- |
| Kingston FURY Beast RGB DDR4 | Passive FURY signature and model 21 or 23 hex. Controllers requiring a write before identification remain unavailable. |
| G.SKILL Trident Z RGB DDR4 | GTZR / GTZRX, ENE DIMM_LED-0102 with five zones |
| Corsair Vengeance RGB DDR4 | Original CMR series with BA hex controller response |

Close competing RGB software, enable Hardware access with PawnIO installed and use **Apply selected**. Bus order may differ from physical slots. The preview shows editor values. Color changes are manual only. The new presets are separate from Sync, sign-in restore and TOUGHRAM profiles. Discovery and Hardware Report do not write to the bus. Applying a color may assign ENE lighting addresses. A failed operation may leave partial changes. DDR5, Vengeance RGB Pro, other controller revisions and mixed kits cannot use these write paths.

Protocol references include [Kingston](https://github.com/CalcProgrammer1/OpenRGB/tree/master/Controllers/KingstonFuryDRAMController), [ENE](https://github.com/CalcProgrammer1/OpenRGB/tree/master/Controllers/ENESMBusController) and [Corsair CMR](https://github.com/liquidctl/liquidctl/blob/main/liquidctl/driver/ddr4.py). No additional software is bundled.

## 0.9.1 · Experimental USB support

The new paths below were tested with synthetic reports. Physical validation is pending. USB IDs identify families, not radiator size. The app allows one supported Kraken and one supported NZXT fan controller at a time. Multiple candidates in either group disable that group. A matching HID descriptor is required.

| Family | USB product IDs (NZXT 1E71) | Enabled features |
| --- | --- | --- |
| Kraken X42 / X52 / X62 / X72 | 170E | Existing RGB, telemetry and hardware curves |
| Kraken M22 | 1715 | RGB only |
| Kraken X53 / X63 / X73 | 2007, 2014 | Logo and ring effects, coolant temperature and pump RPM / duty |
| Kraken Z53 / Z63 / Z73 | 3008 | Coolant, pump and fan telemetry |
| Kraken 2023, Elite and Plus | 300C, 300E, 3012, 3014 | Coolant, pump and fan telemetry |
| Smart Device V2 and RGB & Fan Controller (3+2) | 2006, 200D, 200F, 2009, 200E, 2010 | Two RGB channels, RPM and experimental software PWM |
| RGB & Fan Controller (3+6) | 2011, 2019, 201F, 2020 | RPM and experimental software PWM only |

No display control or modern Kraken curve writes. X3 uses whole zones. For software PWM, check fan RPM first and monitor temperatures. Automatic lighting restore and Sync check the saved product IDs. Legacy profiles assume 170E and 2006.

**Pulse → Advanced → Read** takes a single sensor snapshot on Corsair Commander Pro and Aquacomputer D5 Next, Quadro, Octo, Farbwerk and Farbwerk 360. Lighting Node Pro/Core and Commander Core/Core XT/ST appear in inventory only. No Corsair or Aquacomputer control settings are changed.

Protocol references include [Kraken 2](https://github.com/liquidctl/liquidctl/blob/main/liquidctl/driver/kraken2.py), [Kraken 3](https://github.com/liquidctl/liquidctl/blob/main/liquidctl/driver/kraken3.py), [Smart Device](https://github.com/liquidctl/liquidctl/blob/main/liquidctl/driver/smart_device.py), [Commander Pro](https://github.com/liquidctl/liquidctl/blob/main/liquidctl/driver/commander_pro.py), [Aquacomputer](https://github.com/liquidctl/liquidctl/blob/main/liquidctl/driver/aquacomputer.py) and [Linux hwmon](https://github.com/torvalds/linux/blob/master/drivers/hwmon/nzxt-kraken3.c). No additional runtime dependency is required.

## Device discovery and Hardware Report

SYNORA refreshes the inventory at launch, after Windows reports hardware changes and on resume. A two-second delay groups bursts of notifications. Discovery waits for ongoing operations and Smart Device software fan control to finish. Use **Settings → Rescan devices** to request a refresh manually. Discovery does not apply profiles or add support for unknown devices.

Open **Settings → Hardware Report** to review the last scan, then copy it or save a TXT file. The report lists USB model IDs, selected PCI IDs, memory module count, adapter names, match status and error count. It excludes device instance paths, serial numbers, computer names and profiles. Model combinations can still identify a setup. Review before sharing. Nothing is uploaded automatically.

## Optional Sync profiles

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
| Cooling | Kraken X2 hardware curves and three software PWM channels on compatible NZXT fan controllers |

SYNORA ships with its adapters and loads them after hardware detection. A device can appear in the system inventory even when control is unavailable. See the [detection rules](src/Core.cs).

**Cooling.** Check actual RPM and temperatures after changing curves. Keep SYNORA running for NZXT software curves. On exit or loss of sensor data, the helper requests 100% duty on controlled channels. The command may fail if USB disconnects, Windows freezes or both processes terminate. SYNORA cannot restore previous CAM curves. See the [guide in Russian](GUIDE.md).

## Development

Use PowerShell 7 on Windows x64. Run `.\Build.ps1` then `.\Test.ps1`. Restore downloads pinned NuGet packages and verifies their hashes. Offline tests cover adapter selection and profile serialization. Applying combined profiles to physical devices has not yet been tested.

[Dependencies and licenses](THIRD-PARTY.md) · [Issues](https://github.com/mindtered/SYNORA-CONTINUUM/issues)

**Don't replace. Connect.**<br>
*Complexity within. Simplicity beyond.*
