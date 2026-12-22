# Third-party components

The Windows package contains the following unmodified components. License texts are in notices. Source links for the MPL packages point to the revisions specified by their NuGet manifests.

- [LibreHardwareMonitorLib 0.9.6](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor/tree/3d331e3370efb858411f19511373eff65a218701), MPL-2.0
- [DiskInfoToolkit 1.1.2](https://github.com/Blacktempel/DiskInfoToolkit/tree/25319eae5781e75bcf141e844ceab2afe94d40ea), MPL-2.0
- [RAMSPDToolkit-NDD 1.4.2](https://github.com/Blacktempel/RAMSPDToolkit/tree/3b47b960e0830fef344624ad5e389675d5f0a1ce), MPL-2.0
- [HidSharp 2.6.4](https://www.nuget.org/packages/HidSharp/2.6.4), James F. Bellinger, Apache-2.0
- [Microsoft .NET libraries](https://github.com/dotnet/maintenance-packages) System.Memory 4.6.3, System.Buffers 4.6.1, System.Numerics.Vectors 4.6.1, System.Runtime.CompilerServices.Unsafe 6.1.2 and [System.Threading.AccessControl 10.0.3](https://github.com/dotnet/dotnet/tree/c2435c3e0f46de784341ac3ed62863ce77e117b4), MIT
- Embedded AMDFamily17.bin, LpcIO.bin and SmbusPIIX4.bin from [PawnIO.Modules 0.2.11](https://github.com/namazso/PawnIO.Modules/releases/tag/0.2.11), copyright namazso, LGPL-2.1-or-later. Corresponding source archive included in notices. The optional PawnIO driver is installed separately. To rebuild with replacement modules, replace their files in src, update the expected hashes in Build.ps1 and rebuild. The driver requires signed modules.

Protocol references include liquidctl [Kraken X2](https://github.com/liquidctl/liquidctl/blob/main/liquidctl/driver/kraken2.py) and [Smart Device V2](https://github.com/liquidctl/liquidctl/blob/main/liquidctl/driver/smart_device.py). SYNORA does not require liquidctl. All device names and trademarks belong to their respective owners.
