param([Parameter(Mandatory)][string]$GameDir)
$ErrorActionPreference = 'Stop'
$meta = Get-Content (Join-Path $GameDir release_info.json) -Raw | ConvertFrom-Json
if ($meta.version -ne 'v0.114.0' -or $meta.commit -ne 'a7b9a9c0') { throw 'Expected v0.114.0 (a7b9a9c0).' }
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
foreach ($file in Get-ChildItem "$PSScriptRoot/Combat","$PSScriptRoot/Network","$PSScriptRoot/Integration" -Recurse -Filter '*.cs') {
    $trees.Add([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText([IO.File]::ReadAllText($file.FullName), $null, $file.Name))
}
$options = [Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary).WithDeterministic($true)
$project = [Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('SpireVersus', $trees, $refs, $options)
$out = New-Item -ItemType Directory "$PSScriptRoot/artifacts" -Force
$stream = [IO.MemoryStream]::new()
try {
    $assets = [Collections.Generic.List[Microsoft.CodeAnalysis.ResourceDescription]]::new()
    foreach ($slot in 'Multiplayer','StandardRace','BlitzRace','StandardPvp','BlitzPvp','ProgressiveDuel') {
        $file = (Resolve-Path "$PSScriptRoot/Artwork/$slot.png").Path
        $provider = { [IO.File]::OpenRead($file) }.GetNewClosure()
        $assets.Add([Microsoft.CodeAnalysis.ResourceDescription]::new("SpireVersus.Artwork.$slot.png",$provider,$true))
    }
    $result = $project.Emit($stream, $null, $null, $null, $assets)
    if (!$result.Success) { throw ($result.Diagnostics -join [Environment]::NewLine) }
    [IO.File]::WriteAllBytes((Join-Path $out.FullName 'SpireVersus.dll'), $stream.ToArray())
} finally { $stream.Dispose() }
Copy-Item (Join-Path $PSScriptRoot SpireVersus.json) $out.FullName -Force
'Built SpireVersus.dll against game-supplied .NET 9 references.'


