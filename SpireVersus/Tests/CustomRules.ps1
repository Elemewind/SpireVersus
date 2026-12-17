param([Parameter(Mandatory)][string]$GameDir)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/NativeEndpoints.ps1" $GameDir
$assembly = [SpireVersus.Network.MatchRules].Assembly
$flags = [Reflection.BindingFlags]'Instance,Public,NonPublic'
function Model($name) { $assembly.GetType("SpireVersus.Integration.$name",$true) }
function InvokeMember($object,$name,[object[]]$arguments = @()) {
    for ($i=0; $i -lt $arguments.Length; $i++) { if ($null -ne $arguments[$i]) { $arguments[$i] = $arguments[$i].PSObject.BaseObject } }
    $object.GetType().GetMethod($name,$flags).Invoke($object,$arguments)
}
function Construct($type,[object[]]$arguments) {
    for ($i=0; $i -lt $arguments.Length; $i++) { if ($null -ne $arguments[$i]) { $arguments[$i] = $arguments[$i].PSObject.BaseObject } }
    $constructor = $type.GetConstructors($flags).Where({$_.GetParameters().Count -eq $arguments.Count})[0]
    $constructor.Invoke($arguments)
}
$options = Construct (Model VersusLobbyOptions) @()
$modes = (Model VersusMode).GetField('All').GetValue($null)
$dir = Join-Path ([IO.Path]::GetTempPath()) ("spire-versus-test-" + [Guid]::NewGuid())
$path = Join-Path $dir settings.json
if ((Get-Content "$GameDir/release_info.json" -Raw | ConvertFrom-Json).version -eq 'v0.115.0') {
    [void][IO.Directory]::CreateDirectory($dir)
    $reader = [Func[string]]{ if ([IO.File]::Exists($path)) { [IO.File]::ReadAllText($path) } else { throw [IO.FileNotFoundException]::new() } }
    $writer = [Action[string,bool]]{param($json,$damaged) [IO.File]::WriteAllText($path,$json)}
    [IO.File]::WriteAllText($path,'{"Schema":1}')
    $store = Construct (Model MatchSettingsStore) @($reader,$writer)
} else { $store = Construct (Model MatchSettingsStore) @($path) }
$rules = [SpireVersus.Network.MatchRules]::new(10,5,$true,3,120)
$rules.Arena = [SpireVersus.Combat.ArenaRules]::new("Randomized", 12)
try {
    InvokeMember $store Restore @($options,$modes[2])
    if ($options.Rules -ne [SpireVersus.Network.MatchRules]::Default) { throw 'Fresh install defaults' }
    $options.Rules = $rules
    $options.CustomSeed = ' oi-345 '
    $options.ReuseSeedOnRematch = $true
    InvokeMember $store Save @('first',$options)
    InvokeMember $store Rename @('first','renamed')
    InvokeMember $store Remember @($options)
    InvokeMember $store Restore @($options,$modes[0])
    $timed = [SpireVersus.Network.MatchRules]::new()
    $timed.Race = [SpireVersus.Combat.RaceRules]::new('TimedProgression',0,600)
    $options.Rules = $timed
    InvokeMember $store Save @('timer',$options)
    $options.Rules = [SpireVersus.Network.MatchRules]::Default
    InvokeMember $store Load @('timer',$options)
    if ($options.Rules -ne $timed) { throw 'Lost race objective in preset' }
    InvokeMember $store Delete @('timer')
    if ($options.Rules -eq $rules) { throw 'Cross-mode contamination' }
    if ($null -ne $options.CustomSeed -or $options.ReuseSeedOnRematch) { throw 'Shared seed leaked across modes' }
    InvokeMember $store Restore @($options,$modes[2])
    if ($options.Rules -ne $rules) { throw 'Lost last-used settings' }
    if ($options.CustomSeed -cne '01-345' -or !$options.ReuseSeedOnRematch) { throw 'Lost last-used seed settings' }
    $options.CustomSeed = $null
    $options.ReuseSeedOnRematch = $false
    InvokeMember $store Load @('renamed',$options)
    if ($options.CustomSeed -cne '01-345' -or !$options.ReuseSeedOnRematch) { throw 'Lost preset seed settings' }
    $options.Rules = [SpireVersus.Network.MatchRules]::Default
    InvokeMember $store Save @('renamed',$options)
    InvokeMember $store Load @('renamed',$options)
    if ($options.Rules -ne [SpireVersus.Network.MatchRules]::Default) { throw 'Overwrite failed' }
    InvokeMember $store Delete @('renamed')
    if (InvokeMember $store Names) { throw 'Delete failed' }
    InvokeMember $store Restore @($options,$modes[4])
    if ($options.Preparation.ToString() -ne 'Drafted') { throw 'Fresh Progressive Duel default' }
    [IO.File]::WriteAllText($path,'{"Schema":1,"LastUsed":{"ProgressiveDuel":{"Mode":"ProgressiveDuel","Preparation":0}},"Presets":{"legacy":{"Mode":"ProgressiveDuel","Preparation":0},"explicit":{"Mode":"ProgressiveDuel","Preparation":3}}}')
    InvokeMember $store Restore @($options,$modes[4])
    if ($options.Preparation.ToString() -ne 'Drafted') { throw 'Legacy last-used preparation was not migrated' }
    InvokeMember $store Load @('legacy',$options)
    if ($options.Preparation.ToString() -ne 'Drafted') { throw 'Legacy preset preparation was not migrated' }
    InvokeMember $store Load @('explicit',$options)
    if ($options.Preparation.ToString() -ne 'Randomized') { throw 'Explicit preset preparation was lost' }
    $classicProgressive = [SpireVersus.Combat.ProgressiveRules]::Default
    if ($options.Rules.Progressive -ne $classicProgressive) { throw 'A legacy preset lost the original deck and reward defaults' }
    $custom = [SpireVersus.Network.MatchRules]::new()
    $custom.Progressive = [SpireVersus.Combat.ProgressiveRules]::new(12,'UpgradeOnly')
    if (!$custom.IsValid($false,$true,$false) -or $custom.IsValid($true,$false,$false) -or
        $custom.IsValid($false,$true,$true) -or $custom.IsValid($false,$false,$false)) {
        throw 'Progressive rules escaped their mode'
    }
    $options.Rules = $custom
    InvokeMember $store Save @('progression',$options)
    InvokeMember $store Restore @($options,$modes[0])
    if ($options.Rules.Progressive -ne $classicProgressive) { throw 'Progressive rules leaked into race options' }
    InvokeMember $store Load @('progression',$options)
    if ($options.Rules.Progressive -ne $custom.Progressive) { throw 'Progressive settings were not restored from a named preset' }
    foreach ($bad in '{','{"Schema":99}') {
        [IO.File]::WriteAllText($path,$bad)
        $options.Rules = $rules
        $caught = $false
        try { InvokeMember $store Restore @($options,$modes[2]) } catch { $caught = $true }
        if (!$caught -or $options.Rules -ne [SpireVersus.Network.MatchRules]::Default) { throw 'Invalid file fallback failed' }
    }
} finally {
    if ([IO.File]::Exists($path)) { [IO.File]::Delete($path) }
    if ([IO.File]::Exists($path+'.lock')) { [IO.File]::Delete($path+'.lock') }
    if ([IO.Directory]::Exists($dir)) { [IO.Directory]::Delete($dir) }
}
'Passed configuration, named preset CRUD, per-mode memory, legacy preparation migration, and invalid settings files.'

$seedType = Model VersusSeed
$normalize = $seedType.GetMethod('TryNormalize',[Reflection.BindingFlags]'NonPublic,Static')
$rematchSeed = $seedType.GetMethod('ForRematch',[Reflection.BindingFlags]'NonPublic,Static')
$seedInput = [object[]]@(' oiL-AB 912 ', $null)
if (!$normalize.Invoke($null,$seedInput) -or $seedInput[1] -cne '01L-AB 912') { throw 'Native seed canonicalization' }
$seed = $seedInput[1]
foreach ($badSeed in @(('a' * 65), "BAD`nSEED", ([string][char]0xd800))) {
    if ($normalize.Invoke($null, [object[]]@($badSeed,$null))) { throw 'Accepted an invalid custom seed' }
}
$blank = [object[]]@('  ', $null)
if (!$normalize.Invoke($null,$blank) -or $null -ne $blank[1]) { throw 'Blank seed must use native randomness' }

$seedArgs = Construct (Model VersusLobbyOptions) @()
$seedArgs.Mode = $modes[0]
$seedArgs.CustomSeed = $seed
$seedHost = $seedArgs.ForHost()
if ($seedHost.CustomSeed -cne $seed -or $null -ne $rematchSeed.Invoke($null,@($seedHost,$seed)).CustomSeed) {
    throw 'Configured seed or fresh rematch was not honored'
}
$seedArgs.ReuseSeedOnRematch = $true
$seedHost = $seedArgs.ForHost()
if (($rematchSeed.Invoke($null,@($seedHost,'ACTUALHOSTSEED'))).CustomSeed -cne 'ACTUALHOSTSEED') {
    throw 'Same-seed rematch must reuse the actual native seed'
}
$native = [MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby.LobbyBeginRunMessage]::new()
$native.seed = $seedHost.CustomSeed
$native.act1 = ''
$native.playersInLobby = [Collections.Generic.List[MegaCrit.Sts2.Core.Entities.Multiplayer.StartRunLobbyPlayer]]::new()
$native.modifiers = [Collections.Generic.List[MegaCrit.Sts2.Core.Saves.Runs.SerializableModifier]]::new()
$writer = [MegaCrit.Sts2.Core.Multiplayer.Serialization.PacketWriter]::new()
$native.Serialize($writer)
$reader = [MegaCrit.Sts2.Core.Multiplayer.Serialization.PacketReader]::new()
$reader.Reset($writer.Buffer)
$received = [MegaCrit.Sts2.Core.Multiplayer.Messages.Lobby.LobbyBeginRunMessage]::new()
$received.Deserialize($reader)
if ($received.seed -cne $seed) { throw 'Native lobby start did not preserve the seed' }
$seedArgs.Mode = $modes[4]
$progressive = $seedArgs.ForHost()
if ($null -ne $progressive.CustomSeed -or $progressive.ReuseSeedOnRematch) {
    throw 'Progressive Duel must not inherit an exploration seed'
}
'Passed native seed canonicalization and launch packet, input bounds, mode isolation and same/fresh rematch decisions.'

$tick = [SpireVersus.Network.TurnClockMessage]::new()
$tick.Arena = 31
$tick.Actor = 11
$tick.Turn = 4
$tick.Seconds = 17
$next = $tick.PSObject.Copy()
$next.Seconds = 0
if (!$next.CanReplace($tick,31,4,30) -or $tick.CanReplace($next,31,4,30) -or
    $next.CanReplace($tick,32,4,30) -or $next.CanReplace($tick,31,5,30)) { throw 'Invalid turn clock acceptance' }
'Passed host countdown ordering, expiry, and stale arena and turn rejection.'
$a = Endpoint 11 ([MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType]::Host)
$b = Endpoint 22 ([MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType]::Client)
$mode = [MegaCrit.Sts2.Core.Runs.GameMode]::Standard
$type = Model MatchRematch
$newSession = (Model RaceController).GetMethod('NewSession',[Reflection.BindingFlags]'NonPublic,Static')
$sessions = @(1..3 | ForEach-Object { $newSession.Invoke($null,@()) })
if (($sessions | Select-Object -Unique).Count -ne 3 -or $sessions -contains 0) { throw 'Session generation' }
foreach ($session in $sessions) {
    $a.Packets.Clear()
    $b.Packets.Clear()
    $a.Disconnected = $false
    $left = Construct $type @($a.Proxy,[ulong]22,$session,$mode,$null,[Action]{})
    $right = Construct $type @($b.Proxy,[ulong]11,$session,$mode,$null,[Action]{})
    try {
        InvokeMember $left Vote
        InvokeMember $left Vote
        if ($a.Packets.Count -ne 1 -or (InvokeMember $left get_Consented)) { throw 'Duplicate or unilateral rematch' }
        $packet = $a.Packets[0].Message
        $packet.Session--
        $b.Handlers.RematchMessage.Invoke($packet,11)
        $packet.Session++
        $b.Handlers.RematchMessage.Invoke($packet,99)
        if ((InvokeMember $right get_Caption) -ne 'Rematch') { throw 'Stale or foreign vote accepted' }
        if ($session -eq $sessions[0]) {
            InvokeMember $right Decline
            $a.Handlers.RematchMessage.Invoke($b.Packets[0].Message,22)
            if ((InvokeMember $left get_Available)) { throw 'Decline ignored' }
        } else {
            InvokeMember $right Vote
            $a.Handlers.RematchMessage.Invoke($b.Packets[0].Message,22)
            $b.Handlers.RematchMessage.Invoke($packet,11)
            if (!(InvokeMember $left get_Consented) -or !(InvokeMember $right get_Consented)) { throw 'Missing mutual consent' }
            if ($session -eq $sessions[1]) {
                if (!(InvokeMember $left BeginHandoff)) { throw 'Connected handoff refused' }
                $left.Dispose()
                if (!$a.Handlers.ContainsKey('RematchMessage')) { throw 'Lost handshake handler during cleanup' }
                $retains = $type.GetMethod('Retains',[Reflection.BindingFlags]'NonPublic,Static')
                if (!$retains.Invoke($null,@($a.Proxy)) -or $retains.Invoke($null,@($b.Proxy))) { throw 'Incorrect retained transport' }
                InvokeMember $left EndHandoff
                if ($retains.Invoke($null,@($a.Proxy))) { throw 'Transport retained after native lobby transfer' }
            }
            $a.Disconnected = $true
            if ((InvokeMember $left get_Consented)) { throw 'Disconnected rematch accepted' }
        }
    } finally { $left.Dispose(); $right.Dispose() }
    if ($a.Handlers.Count -or $b.Handlers.Count) { throw 'Rematch handlers leaked' }
}
'Passed serialized rematch consent, simultaneous requests, duplicate votes, decline, disconnect, stale sessions and disposal across three sessions.'
