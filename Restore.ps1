$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
Add-Type -AssemblyName System.IO.Compression.FileSystem
New-Item -ItemType Directory -Force bin,deps | Out-Null
foreach ($line in Get-Content packages.lock) {
    $id,$v,$hash,$path,$dllHash = $line.Split(' ')
    $archive = "deps/$id.zip"
    if (!(Test-Path $archive)) {
        Invoke-WebRequest "https://api.nuget.org/v3-flatcontainer/$id/$v/$id.$v.nupkg" -OutFile "$archive.tmp"
        if ((Get-FileHash "$archive.tmp").Hash -ne $hash) { throw "Invalid package $id" }
        Move-Item -LiteralPath "$archive.tmp" -Destination $archive
    }
    if ((Get-FileHash $archive).Hash -ne $hash) { throw "Invalid package $id" }
    $zip = [IO.Compression.ZipFile]::OpenRead((Resolve-Path $archive).Path)
    try {
        $entry = $zip.GetEntry($path.Replace('\','/'))
        $target = Join-Path "$PSScriptRoot/bin" (Split-Path $path -Leaf)
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$target,$true)
        if ((Get-FileHash $target).Hash -ne $dllHash) { throw "Invalid assembly $id" }
    } finally { $zip.Dispose() }
}
