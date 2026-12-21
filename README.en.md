<div align="center">

![SYNORA CONTINUM — Your hardware. One ecosystem.](./synora.svg)

[Русский](README.md) · **English**

[**Download 0.8.0 Preview for Windows x64**](https://github.com/mindtered/SYNORA-CONTINUM/raw/refs/heads/main/downloads/Synora-0.8.0-win-x64.zip) · [SHA-256](downloads/SHA256SUMS.txt)

</div>

# SYNORA CONTINUM

> You don’t install SYNORA on a device. You connect the device to SYNORA.

A single local app for monitoring, lighting and cooling. No account, cloud service or ads. Device support is limited in this preview.

## Getting started

Extract the entire ZIP into its own folder. Exit older copies from the system tray and run `bin\Synora.exe` on Windows x64 with .NET Framework 4.8. This preview is unsigned. Choose English under Настройки → Язык.

Start with Overview and Pulse. Base monitoring works without elevation. Some CPU, motherboard and DDR functions require [PawnIO](https://pawnio.eu/) installed separately and Hardware access enabled. Close competing controllers before writing settings. On first run the app reads previous settings. It saves changes to a separate `settings-08.json` in the local SynoraContinum app data folder.

## Optional profiles

Enable Sync in Settings to show Combined profiles in Overview. Prepare the desired lighting in RGB and optional cooling curves in Pulse. Choose **Save current**, select components and enter a name. The snapshot includes editor changes, all DDR zones, selected NZXT lighting zones and selected Smart fan channels. Choose Apply to send a profile. Cooling needs confirmation. Missing devices block application. A connection failure can leave partial changes. There is no automatic rollback. Disabling Sync keeps your profiles.

## Hardware

Windows inventory and system metrics are built in. Other adapters start after detection. Supported paths include NVIDIA NVML, motherboard sensors via LibreHardwareMonitor, Ryzen 7 5700X temperature, specific ENE TOUGHRAM DDR4 kits and NZXT Kraken X2 (170E) and Smart Device V2 (2006). See [detection rules](src/Core.cs).

Kraken curves use coolant temperature. Experimental Smart Device PWM curves require SYNORA running. On stop or missing data the helper requests 100% on controlled channels. This cannot be guaranteed if USB fails, Windows freezes or both processes terminate. CAM settings cannot be restored automatically. Monitor temperatures and RPM after changes.

## Development

Use PowerShell 7 on Windows x64. Run `.\Build.ps1` then `.\Test.ps1`. Restore downloads pinned NuGet packages and verifies their hashes. Offline tests cover adapter selection and profile serialization. Applying combined profiles to physical devices has not yet been tested.

[Principles](PRINCIPLES.md) · [Dependencies and licenses](THIRD-PARTY.md) · [Issues](https://github.com/mindtered/SYNORA-CONTINUM/issues)

**Don't replace. Connect.**  
*Complexity within. Simplicity beyond.*
