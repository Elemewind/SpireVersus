param([Parameter(Mandatory)][string]$GameDir)
$ErrorActionPreference = 'Stop'
$testDir = $PSScriptRoot
. "$testDir/../Build.ps1" $GameDir
if ($target.Symbol -ne 'STS2_115') { Write-Output 'Paired recovery requires v0.115.0'; return }
foreach ($file in 'RunSnapshotChecks.cs','PairedRecovery.cs') {
    $trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText(
        [IO.File]::ReadAllText((Join-Path $testDir $file)), $parse, $file))
}
$probe = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('SpireVersusRecoveryTest', $trees, $refs,
    $options.WithOutputKind([Microsoft.CodeAnalysis.OutputKind]::ConsoleApplication))
$path = Join-Path $out.FullName SpireVersusRecoveryTest.dll
$stream = [IO.File]::Create($path)
try {
    $compiled = $probe.Emit($stream)
    if (!$compiled.Success) { throw ($compiled.Diagnostics -join [Environment]::NewLine) }
} finally { $stream.Dispose() }
python "$testDir/RunGameRuntime.py" $data (Join-Path $out.FullName SpireVersus.dll) $path
if ($LASTEXITCODE -ne 0) { throw "Paired recovery failed with $LASTEXITCODE" }
