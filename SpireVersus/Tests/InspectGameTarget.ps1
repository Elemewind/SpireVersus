param(
    [Parameter(Mandatory)][string]$GameDir,
    [string]$ExpectedVersion = 'v0.115.0'
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $GameDir).Path
$meta = Get-Content -LiteralPath (Join-Path $root 'release_info.json') -Raw | ConvertFrom-Json
if ($meta.version -cne $ExpectedVersion -or [string]::IsNullOrWhiteSpace($meta.commit)) {
    throw "Expected $ExpectedVersion with a commit identifier in release_info.json. Found $($meta.version) ($($meta.commit))."
}

$data = Join-Path $root 'data_sts2_windows_x86_64'
$path = Join-Path $data 'sts2.dll'
[void][Reflection.Assembly]::LoadFrom((Join-Path $data 'GodotSharp.dll'))
$game = [Reflection.Assembly]::LoadFrom($path)
[pscustomobject]@{
    Version = $meta.version
    Commit = $meta.commit
    MainAssemblyHash = $meta.main_assembly_hash
    AssemblySha256 = (Get-FileHash -LiteralPath $path).Hash
}

# Enumerate signatures only. This probe does not instantiate game models or launch the game.
$flags = [Reflection.BindingFlags]'DeclaredOnly,Public,NonPublic,Static,Instance'
$contracts = @{
    ModStorage = '.*'
    ModHelper = '^GetGameVersion$'
    SerializableRun = '^(Serialize|Deserialize|[gs]et_(SerializableRng|SchemaVersion|PreFinishedRoom))$'
    RunManager = '^(ToSave|SetUpSavedSingleplayer|SetUpSavedMultiplayer|InitializeSavedRun|InitializeShared|InitializeRunLobby|EnterNextAct|CleanUp)$'
    RunState = '^FromSerializable$'
    NGame = '^(LoadRun|StartNewMultiplayerRun|ReturnToMainMenu|ReturnToMainMenuAfterRun)$'
    NPauseMenu = '^(OnSaveAndQuitButtonPressed|CloseToMenu)$'
    StartRunLobby = '^(SetSeed|AdmitClientsConnectedBeforeLobbyExisted)$'
    SeedHelper = '.*Seed$'
    CombatManager = '^(StartTurn|CheckWinCondition|CancelCombat|EndEnemyTurnInternal)$'
    GoForTheEyes = '^(OnPlay|get_ShouldGlowGoldInternal)$'
    ThornsPower = '^BeforeDamageReceived$'
    TemporaryThornsPower = '^AfterSideTurnEnd$'
    IntangiblePower = '^AfterSideTurnEnd$'
}
$types = $game.GetTypes()
foreach ($name in ($contracts.Keys | Sort-Object)) {
    $typesWithName = @($types | Where-Object Name -CEQ $name)
    if (!$typesWithName.Count) { "Missing type: $name"; continue }
    foreach ($type in $typesWithName) {
        $type.FullName
        $type.GetMethods($flags) | Where-Object Name -CMatch $contracts[$name] |
            ForEach-Object { "  $($_.ToString())" }
    }
}
