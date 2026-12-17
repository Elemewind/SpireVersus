param([Parameter(Mandatory)][string]$GameDir,
    [ValidatePattern('^[a-zA-Z0-9][a-zA-Z0-9.-]*$')][string]$ArtifactLabel = 'v0.115.0')
$ErrorActionPreference = 'Stop'
$manifest = Get-Content "$PSScriptRoot/SpireVersus.json" -Raw | ConvertFrom-Json
$game = Get-Content (Join-Path $GameDir release_info.json) -Raw | ConvertFrom-Json
if ($game.version -cne "v$($manifest.min_game_version)") {
    throw "Spire Versus $($manifest.version) packages require STS2 v$($manifest.min_game_version)."
}
& "$PSScriptRoot/Build.ps1" $GameDir
$dist = Join-Path $PSScriptRoot artifacts
$zip = Join-Path $dist ("SpireVersus-{0}-{1}.zip" -f $manifest.version, $ArtifactLabel)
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
