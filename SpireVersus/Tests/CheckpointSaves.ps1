$ErrorActionPreference = 'Stop'
$sources = @((Get-ChildItem "$PSScriptRoot/../Save/*.cs").FullName)
$sources += "$PSScriptRoot/CheckpointSavesFixture.cs"
Add-Type -Path $sources
[SpireVersus.Tests.CheckpointSavesFixture]::Run()
