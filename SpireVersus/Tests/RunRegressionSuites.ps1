param([Parameter(Mandatory)][string]$GameDir)
$ErrorActionPreference = 'Stop'
$pwsh = (Get-Process -Id $PID).Path
$failures = @()
foreach ($suite in 'DuelRules','RaceLink','QuickDuel','NativeEffects') {
    $arguments = @('-NoProfile','-File',(Join-Path $PSScriptRoot "$suite.ps1"))
    if ($suite -ne 'DuelRules') { $arguments += $GameDir }
    & $pwsh @arguments
    if ($LASTEXITCODE -ne 0) { $failures += $suite }
}
if ($failures.Count) { throw "Failed suites: $($failures -join ', ')" }
