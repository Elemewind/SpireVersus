param([Parameter(Mandatory)][string]$GameDir)
$ErrorActionPreference = 'Stop'
$meta = Get-Content (Join-Path $GameDir release_info.json) -Raw | ConvertFrom-Json
$targets = @{
    'v0.114.0' = @{ Commit = 'a7b9a9c0'; Symbol = 'STS2_114' }
    'v0.115.0' = @{ Commit = '5b7e59a8'; Symbol = 'STS2_115' }
}
$target = $targets[[string]$meta.version]
if ($null -eq $target -or $meta.commit -cne $target.Commit) {
    throw "Unsupported game build $($meta.version) ($($meta.commit))."
}
$data = Join-Path $GameDir data_sts2_windows_x86_64
Add-Type -Path "$PSHOME/Microsoft.CodeAnalysis.dll"
Add-Type -Path "$PSHOME/Microsoft.CodeAnalysis.CSharp.dll"
$refs = [Collections.Generic.List[Microsoft.CodeAnalysis.MetadataReference]]::new()
foreach ($file in Get-ChildItem $data -Filter '*.dll') {
    try { [void][Reflection.AssemblyName]::GetAssemblyName($file.FullName) }
    catch [System.BadImageFormatException] { continue }
    $refs.Add([Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile($file.FullName))
}
$trees = [Collections.Generic.List[Microsoft.CodeAnalysis.SyntaxTree]]::new()
$parse = [Microsoft.CodeAnalysis.CSharp.CSharpParseOptions]::Default.WithPreprocessorSymbols([string[]]@($target.Symbol))
foreach ($file in Get-ChildItem "$PSScriptRoot/Combat","$PSScriptRoot/Network","$PSScriptRoot/Save","$PSScriptRoot/Integration" -Recurse -Filter '*.cs') {
    $trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName), $parse, $file.Name))
}
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).WithDeterministic($true)
$project = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('SpireVersus', $trees, $refs, $options)
$out = New-Item -ItemType Directory "$PSScriptRoot/artifacts" -Force
$stream = [IO.MemoryStream]::new()
try {
    $result = $project.Emit($stream)
    if (!$result.Success) { throw ($result.Diagnostics -join [Environment]::NewLine) }
    [IO.File]::WriteAllBytes((Join-Path $out.FullName 'SpireVersus.dll'), $stream.ToArray())
} finally { $stream.Dispose() }
$manifest = Get-Content (Join-Path $PSScriptRoot SpireVersus.json) -Raw | ConvertFrom-Json
$manifest.min_game_version = $meta.version.TrimStart('v')
$manifest | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $out.FullName 'SpireVersus.json') -Encoding utf8
"Built SpireVersus.dll against $($meta.version) ($($meta.commit))."


