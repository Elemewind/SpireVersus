param([Parameter(Mandatory)][string]$GameDir, [switch]$CompileOnly)
$ErrorActionPreference = 'Stop'
$testDir = $PSScriptRoot
. "$testDir/../Build.ps1" $GameDir
$mod = Join-Path $out.FullName SpireVersus.dll
$refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($mod))
$trees.Clear()
$source = [IO.File]::ReadAllText((Join-Path $testDir NativeEffects.cs))
$trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($source))
$harness = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('NativeEffectsTest', $trees, $refs,
    $options.WithOutputKind([Microsoft.CodeAnalysis.OutputKind]::ConsoleApplication))
$testDll = Join-Path $out.FullName NativeEffectsTest.dll
$stream = [IO.File]::Create($testDll)
try {
    $compiled = $harness.Emit($stream)
    if (!$compiled.Success) { throw ($compiled.Diagnostics -join [Environment]::NewLine) }
} finally { $stream.Dispose() }
if ($CompileOnly) {
    'Compiled NativeEffectsTest.dll. Runtime execution skipped.'
    return
}
python "$testDir/RunGameRuntime.py" $data $mod $testDll
if ($LASTEXITCODE -ne 0) { throw "Native combat test exited with $LASTEXITCODE" }
