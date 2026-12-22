$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
.\Restore.ps1
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
if((Get-FileHash src\SmbusPIIX4.bin).Hash -ne '91F9B4B1C39E3D399CE48477A89D8F6BD3E58A2241064A4DAEC3A1513DFF56E5'){ throw 'Unexpected PawnIO module' }
if((Get-FileHash src\AMDFamily17.bin).Hash -ne 'DAE74615761B78BDF064DFB3E136252DDCC6FC727D88F14738D0E5800D427A91'){throw 'Unexpected CPU module'}
if((Get-FileHash src\LpcIO.bin).Hash -ne 'B3896A1CAB0D808FCA31FE2EBCAE045D59DAC690DA87B17C858BB8DA357EB45E'){throw 'Unexpected LPC module'}
& "$fx\csc.exe" /nologo /target:winexe /platform:x64 /codepage:65001 /optimize /win32icon:src\Synora.ico /out:bin\Synora.exe /resource:src\AMDFamily17.bin,AMDFamily17.bin /resource:src\SmbusPIIX4.bin,SmbusPIIX4.bin /resource:src\LpcIO.bin,LpcIO.bin /resource:src\Theme.xaml,Theme.xaml "/lib:$fx\WPF" /r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Windows.Forms.dll,System.Drawing.dll,System.Management.dll,System.Runtime.Serialization.dll src\App.cs src\Appearance.cs src\Widgets.cs src\RgbApps.cs src\Ene.cs src\State.cs src\Core.cs src\Discovery.cs src\HardwareCatalog.cs src\SensorSnapshot.cs src\Pages.cs src\Test.cs src\Session.cs src\Access.cs src\Nzxt.cs src\Lighting.cs src\Flow.cs src\Pulse.cs src\Board.cs src\MsiBoard.cs src\BoardPanel.cs src\BoardUsb.cs src\GpuLight.cs src\GpuPanel.cs src\Palette.cs src\Wheel.cs src\Marks.cs src\Pixels.cs src\Smart.cs src\Case.cs src\Check06.cs src\Ddr.cs src\MemoryKit.cs src\MemoryPanel.cs src\Check07.cs src\Check08.cs src\Sync.cs /r:bin\LibreHardwareMonitorLib.dll
if($LASTEXITCODE){throw 'Build failed'}
