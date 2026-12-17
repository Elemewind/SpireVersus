param([Parameter(Mandatory)][string]$GameDir)
$ErrorActionPreference = 'Stop'
$testDir = $PSScriptRoot
. "$testDir/../Build.ps1" $GameDir
$mod = Join-Path $out.FullName SpireVersus.dll
$refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($mod))
$trees.Clear()
foreach ($file in 'Startup.cs','LanHandshake.cs','DirectIpChecks.cs','CheckpointHudChecks.cs','ResultsChecks.cs','RunSnapshotChecks.cs') {
    $trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText(
        [IO.File]::ReadAllText((Join-Path $testDir $file)), $parse))
}
foreach ($file in Get-ChildItem "$testDir/../Save/*.cs") {
    $trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText(
        [IO.File]::ReadAllText($file.FullName), $parse, $file.Name))
}
$probe = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('SpireVersusStartupTest', $trees, $refs,
    $options.WithOutputKind([Microsoft.CodeAnalysis.OutputKind]::ConsoleApplication))
$probePath = Join-Path $out.FullName SpireVersusStartupTest.dll
$stream = [IO.File]::Create($probePath)
try {
    $compiled = $probe.Emit($stream)
    if (!$compiled.Success) { throw ($compiled.Diagnostics -join [Environment]::NewLine) }
} finally { $stream.Dispose() }

python "$testDir/RunGameRuntime.py" $data $mod $probePath
if ($LASTEXITCODE -ne 0) { throw "Startup probe exited with $LASTEXITCODE" }
