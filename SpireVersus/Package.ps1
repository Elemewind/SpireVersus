param([Parameter(Mandatory)][string]$GameDir)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/Build.ps1" $GameDir
$manifest = Get-Content "$PSScriptRoot/SpireVersus.json" -Raw | ConvertFrom-Json
$dist = Join-Path $PSScriptRoot artifacts
$zip = Join-Path $dist ("SpireVersus-{0}.zip" -f $manifest.version)
Compress-Archive -LiteralPath "$dist/SpireVersus.dll","$dist/SpireVersus.json" -DestinationPath $zip -Force
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    if ((($archive.Entries.FullName | Sort-Object) -join ',') -ne 'SpireVersus.dll,SpireVersus.json') { throw 'Unexpected package contents' }
} finally { $archive.Dispose() }
$zip
