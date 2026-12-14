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
$store = Construct (Model MatchSettingsStore) @($path)
$rules = [SpireVersus.Network.MatchRules]::new(10,5,$true,3,120)
try {
    InvokeMember $store Restore @($options,$modes[2])
    if ($options.Rules -ne [SpireVersus.Network.MatchRules]::Default) { throw 'Fresh install defaults' }
    $options.Rules = $rules
    InvokeMember $store Save @('first',$options)
    InvokeMember $store Rename @('first','renamed')
    InvokeMember $store Remember @($options)
    InvokeMember $store Restore @($options,$modes[0])
    if ($options.Rules -eq $rules) { throw 'Cross-mode contamination' }
    InvokeMember $store Restore @($options,$modes[2])
    if ($options.Rules -ne $rules) { throw 'Lost last-used settings' }
    InvokeMember $store Load @('renamed',$options)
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
