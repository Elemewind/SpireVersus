param([Parameter(Mandatory)][string]$GameDir, [switch]$RunNativeEffects)
$ErrorActionPreference = 'Stop'
$pwsh = (Get-Process -Id $PID).Path
$failures = @()
foreach ($suite in 'DuelRules','CompetitionRules','CheckpointSaves','PairedRecovery','RaceLink','CustomRules','QuickDuel','Startup','NativeEffects') {
    Write-Output "Running $suite"
    $arguments = @('-NoProfile','-File',(Join-Path $PSScriptRoot "$suite.ps1"))
    if ($suite -notin 'DuelRules','CompetitionRules','CheckpointSaves') { $arguments += $GameDir }
    if ($suite -eq 'NativeEffects' -and !$RunNativeEffects) { $arguments += '-CompileOnly' }
    & $pwsh @arguments
    if ($LASTEXITCODE -ne 0) { $failures += $suite }
}
if ($failures.Count) { throw "Failed suites: $($failures -join ', ')" }
