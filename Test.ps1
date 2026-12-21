$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force results/offline | Out-Null
Copy-Item bin/Synora.exe results/offline
& "$env:windir\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:exe /platform:x64 /out:results\offline\Test.exe /r:bin\Synora.exe tests\Offline.cs
if($LASTEXITCODE){throw 'Test compilation failed'}
Push-Location results/offline
try {
    .\Test.exe
    if($LASTEXITCODE){throw 'Tests failed'}
} finally { Pop-Location }
