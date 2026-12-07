param([Parameter(Mandatory)][string]$GameDir)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/Build.ps1" $GameDir
$manifest = Get-Content "$PSScriptRoot/SpireVersus.json" -Raw | ConvertFrom-Json
$dist = Join-Path $PSScriptRoot artifacts
$zip = Join-Path $dist ("SpireVersus-{0}-native-duel-experimental.zip" -f $manifest.version)
$files = @('SpireVersus.dll', 'SpireVersus.json', 'INSTALL.md', 'TESTING_CHECKLIST.md', 'ARTWORK.md')
$inputs = "$dist/SpireVersus.dll", "$dist/SpireVersus.json", "$PSScriptRoot/INSTALL.md", "$PSScriptRoot/TESTING_CHECKLIST.md", "$PSScriptRoot/ARTWORK.md"
Compress-Archive -LiteralPath $inputs -DestinationPath $zip -Force
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    if ((($archive.Entries.FullName | Sort-Object) -join ',') -cne (($files | Sort-Object) -join ',')) {
        throw 'Unexpected package contents'
    }
} finally { $archive.Dispose() }
$zip
