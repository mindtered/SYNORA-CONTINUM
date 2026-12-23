$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
.\Build.ps1
.\Test.ps1
New-Item -ItemType Directory -Force downloads | Out-Null
$version = '0.9.10'
$archive = "Synora-$version-win-x64.zip"
$files = @(Get-Item bin/Synora.exe)
foreach ($line in Get-Content packages.lock) {
    $files += Get-Item ("bin/" + (Split-Path $line.Split(' ')[3] -Leaf))
}
$stage = Join-Path "$PSScriptRoot/results" ([guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force "$stage/bin" | Out-Null
Copy-Item -LiteralPath $files.FullName -Destination "$stage/bin"
Copy-Item GUIDE.md,README.md,README.ru.md,THIRD-PARTY.md,PRINCIPLES.md,synora-continuum.svg,notices -Destination $stage -Recurse
Compress-Archive -Path "$stage/*" -DestinationPath "downloads/$archive" -Force
$hash=(Get-FileHash "downloads/$archive").Hash.ToLowerInvariant()
"$hash  $archive" | Set-Content downloads/SHA256SUMS.txt -Encoding ascii
Expand-Archive "downloads/$archive" "$stage/check"
foreach ($file in $files) {
    if ((Get-FileHash "$stage/check/bin/$($file.Name)").Hash -ne (Get-FileHash $file.FullName).Hash) {throw $file.Name}
}
Get-Content downloads/SHA256SUMS.txt
