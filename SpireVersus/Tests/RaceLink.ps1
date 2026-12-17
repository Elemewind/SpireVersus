param([Parameter(Mandatory)][string]$GameDir)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/NativeEndpoints.ps1" $GameDir
$a = Endpoint 11 ([MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType]::Host)
$b = Endpoint 22 ([MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType]::Client)
$hostLink = [SpireVersus.Network.RaceLink]::new($a.Proxy,22,12345)
$clientLink = [SpireVersus.Network.RaceLink]::new($b.Proxy,11,12345)
$received = [Collections.Generic.List[string]]::new()
$listener = { param($act,$floor,$status) $received.Add("$act/$floor/$status") }.GetNewClosure()
$clientLink.add_OpponentAdvanced($listener)
try {
    $hostLink.Publish(0,8,'AtCheckpoint')
    $clientLink.Publish(0,3,'Exploring')
    $p = $a.Packets[0]
    if ($p.Target -ne 22 -or $p.Message.Session -ne 12345 -or $p.Message.Revision -ne 1) { throw 'Wire header' }
    $b.Handlers.ProgressMessage.Invoke($p.Message,99)
    $stale = [SpireVersus.Network.ProgressMessage]::new()
    $stale.Session = 7
    $b.Handlers.ProgressMessage.Invoke($stale,11)
    if ($received.Count -or $clientLink.RequiresResync) { throw 'Session isolation' }
    $b.Handlers.ProgressMessage.Invoke($p.Message,11)
    $b.Handlers.ProgressMessage.Invoke($p.Message,11)
    $a.Handlers.ProgressMessage.Invoke($b.Packets[0].Message,22)
    if ($received.Count -ne 1 -or $received[0] -ne '0/8/AtCheckpoint') { throw 'Delivery or duplicate' }
    $hostLink.Publish(1,0,'Exploring')
    $hostLink.Publish(1,1,'Exploring')
    $b.Handlers.ProgressMessage.Invoke($a.Packets[2].Message,11)
    if (!$clientLink.RequiresResync -or $received.Count -ne 1) { throw 'Gap handling' }
} finally { $hostLink.Dispose(); $clientLink.Dispose() }
if ($a.Handlers.Count -or $b.Handlers.Count) { throw 'Leaked handler' }
'Passed two simulated lobby endpoints with native packet round trip, divergent floors, sender/session checks, duplicate and gap handling, and cleanup.'

$a.Packets.Clear()
$b.Packets.Clear()
$custom = [SpireVersus.Network.MatchRules]::new(5,6,$true,2,60)
$custom.Arena = [SpireVersus.Combat.ArenaRules]::new('Randomized', 5)
if ($custom.IsValid($false,$true,$false)) { throw 'Checkpoint rules leaked into Progressive Duel' }
$invalid = [SpireVersus.Network.MatchRules]::new()
$invalid.Arena = [SpireVersus.Combat.ArenaRules]::new('Alternating', 51)
if ($invalid.IsValid($true,$false,$false)) { throw 'Invalid round limit accepted' }
$offer = [SpireVersus.Network.RaceAgreement]::new($a.Proxy,22,88,$true,$false,3,$false,$custom,0)
$join = [SpireVersus.Network.RaceAgreement]::new($b.Proxy,11,0)
try {
    $old = [SpireVersus.Network.RaceLobbyMessage]::new()
    $old.Protocol = [SpireVersus.Network.ProgressMessage]::CurrentProtocol - 1
    $b.Handlers.RaceLobbyMessage.Invoke($old,11)
    if ($join.Ready -or !$join.Error) { throw 'Incompatible protocol accepted' }
    $join.Announce()
    $a.Handlers.RaceLobbyMessage.Invoke($b.Packets[0].Message,22)
    $b.Handlers.RaceLobbyMessage.Invoke($a.Packets[0].Message,11)
    if ($offer.Ready -or $join.Ready) { throw 'Early launch' }
    $wrong = $b.Packets[1].Message.PSObject.Copy()
    $wrong.Rules = [SpireVersus.Network.MatchRules]::Default
    $a.Handlers.RaceLobbyMessage.Invoke($wrong,22)
    if ($offer.Ready -or $join.Rules -ne $custom) { throw 'Unconfirmed host rules' }
    $a.Handlers.RaceLobbyMessage.Invoke($b.Packets[1].Message,22)
    $b.Handlers.RaceLobbyMessage.Invoke($a.Packets[1].Message,11)
    if (!$offer.Ready -or !$join.Ready -or !$join.Checkpoints -or $join.HpMultiplier -ne 3) { throw 'Handshake failed' }
    $join.Link.Publish(2,47,'Exploring','SILENT',13,72)
    $a.Handlers.ProgressMessage.Invoke($b.Packets[2].Message,22)
    $join.Link.Publish(2,48,'Finished')
    $a.Handlers.ProgressMessage.Invoke($b.Packets[3].Message,22)
    if ($offer.Link.OpponentCharacter -ne 'SILENT' -or $offer.Link.OpponentHp -ne 13 -or
        $offer.Link.OpponentMaxHp -ne 72 -or $offer.Link.OpponentFloor -ne 48) { throw 'Terminal stats were erased' }
    $offer.Link.Publish(2,50,'Finished')
    $b.Handlers.RaceResult.Invoke($a.Packets[2].Message,11)
    if ($offer.Link.Winner -ne 22 -or $join.Link.Winner -ne 22 -or $a.Packets.Count -ne 3) { throw 'Conflicting winners' }
} finally { $offer.Dispose(); $join.Dispose() }
if ($a.Handlers.Count -or $b.Handlers.Count) { throw 'Handshake handlers leaked' }
'Passed negotiated start, original winner retention and explicit host result delivery.'

$a.Packets.Clear()
$b.Packets.Clear()
$offer = [SpireVersus.Network.RaceAgreement]::new($a.Proxy,22,89,$false,$true,1,$true)
$join = [SpireVersus.Network.RaceAgreement]::new($b.Proxy,11,0)
try {
    $offer.Invite()
    $b.Handlers.RaceLobbyMessage.Invoke($a.Packets[0].Message,11)
    $a.Handlers.RaceLobbyMessage.Invoke($b.Packets[0].Message,22)
    $b.Handlers.RaceLobbyMessage.Invoke($a.Packets[1].Message,11)
    $invalid = $b.Packets[1].Message.PSObject.Copy()
    $invalid.NativeDuel = $false
    $a.Handlers.RaceLobbyMessage.Invoke($invalid,22)
    if ($offer.Ready) { throw 'Native host accepted a different duel engine' }
    $a.Handlers.RaceLobbyMessage.Invoke($b.Packets[1].Message,22)
    $b.Handlers.RaceLobbyMessage.Invoke($a.Packets[2].Message,11)
    if (!$offer.Ready -or !$join.Ready -or !$join.NativeDuel -or !$join.Progressive -or
        $join.Checkpoints -or $join.HpMultiplier -ne 1) { throw 'Native duel agreement failed' }
} finally { $offer.Dispose(); $join.Dispose() }
if ($a.Handlers.Count -or $b.Handlers.Count) { throw 'Native duel handlers leaked' }
'Passed native duel agreement, engine mismatch rejection, unscaled HP and cleanup.'

# Construct the series without entering Godot. Each seat must bind its deck
# preparation from the same wire agreement, with no later local picker.
$flags = [Reflection.BindingFlags]'Instance,NonPublic'
$seriesType = [SpireVersus.Network.RaceAgreement].Assembly.GetType('SpireVersus.Integration.NativeSeries', $true)
$seriesConstructor = $seriesType.GetConstructors($flags)[0]
$preparationField = $seriesType.GetField('preparation',$flags)
$modeField = $preparationField.FieldType.GetField('mode',$flags)
$rulesField = $preparationField.FieldType.GetField('rules',$flags)
$runType = [MegaCrit.Sts2.Core.Runs.RunState]
$solo = [Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject($runType)
$players = [Collections.Generic.List[MegaCrit.Sts2.Core.Entities.Players.Player]]::new()
$players.Add([Runtime.CompilerServices.RuntimeHelpers]::GetUninitializedObject([MegaCrit.Sts2.Core.Entities.Players.Player]))
$runType.GetField('_players',$flags).SetValue($solo,$players)
foreach ($method in 1,2,3) {
    $a.Packets.Clear()
    $b.Packets.Clear()
    $rules = [SpireVersus.Network.MatchRules]::new()
    $rules.Progressive = [SpireVersus.Combat.ProgressiveRules]::new((3 + $method),($method - 1))
    $offer = [SpireVersus.Network.RaceAgreement]::new($a.Proxy,22,[ulong](100+$method),$false,$true,1,$false,$rules,$method)
    $join = [SpireVersus.Network.RaceAgreement]::new($b.Proxy,11,0)
    $left = $right = $null
    try {
        $offer.Invite()
        $b.Handlers.RaceLobbyMessage.Invoke($a.Packets[0].Message,11)
        $a.Handlers.RaceLobbyMessage.Invoke($b.Packets[0].Message,22)
        $missing = $a.Packets[1].Message.PSObject.Copy()
        $missing.Preparation = 0
        $b.Handlers.RaceLobbyMessage.Invoke($missing,11)
        if ($join.Session -ne 0 -or !$join.Error) { throw 'Guest accepted the former local chooser' }
        $b.Handlers.RaceLobbyMessage.Invoke($a.Packets[1].Message,11)
        $changed = $b.Packets[1].Message.PSObject.Copy()
        $changed.Preparation = $method % 3 + 1
        $a.Handlers.RaceLobbyMessage.Invoke($changed,22)
        if ($offer.Ready -or !$offer.Error) { throw 'Host accepted a different guest method' }
        $changed = $b.Packets[1].Message.PSObject.Copy()
        $changed.Rules = [SpireVersus.Network.MatchRules]::Default
        $a.Handlers.RaceLobbyMessage.Invoke($changed,22)
        if ($offer.Ready) { throw 'Host accepted different deck progression rules' }
        $a.Handlers.RaceLobbyMessage.Invoke($b.Packets[1].Message,22)
        $b.Handlers.RaceLobbyMessage.Invoke($a.Packets[2].Message,11)
        if (!$offer.Ready -or !$join.Ready -or $offer.Preparation -ne $method -or $join.Preparation -ne $method -or
            $join.Rules.Progressive -ne $rules.Progressive) {
            throw 'Progressive Duel preparation was not agreed'
        }
        $left = $seriesConstructor.Invoke([object[]]@($a.Proxy,[ulong]22,$offer,$null,$solo))
        $right = $seriesConstructor.Invoke([object[]]@($b.Proxy,[ulong]11,$join,$null,$solo))
        foreach ($series in $left,$right) {
            $preparation = $preparationField.GetValue($series)
            if ([int]$modeField.GetValue($preparation) -ne $method -or
                $rulesField.GetValue($preparation) -ne $rules.Progressive) {
                throw 'Series did not use the shared preparation and progression rules'
            }
        }
    } finally {
        if ($null -ne $left) { $left.Dispose() }
        if ($null -ne $right) { $right.Dispose() }
        $offer.Dispose()
        $join.Dispose()
    }
    if ($a.Handlers.Count -or $b.Handlers.Count) { throw 'Progressive preparation handlers leaked' }
}
'Passed negotiated Drafted, Constructed, and Randomized preparation on both seats, with missing and mismatched choices rejected.'

foreach ($step in 'Build','Armed','Result') {
    $packet = [SpireVersus.Network.CheckpointReady]::new()
    $packet.Session = 12345
    $packet.Act = 2
    $packet.Round = 4
    $packet.Final = $true
    $packet.Step = $step
    if ($step -eq 'Result') { $packet.Winner = 22 }
    else {
        $size = if ($step -eq 'Build') { 8193 } else { 64 }
        $packet.Roster = [byte[]]::new($size)
        [Random]::new(42).NextBytes($packet.Roster)
    }
    $writer = [MegaCrit.Sts2.Core.Multiplayer.Serialization.PacketWriter]::new()
    # Buffer growth logs through Godot.OS, which requires a live engine in this build.
    $writer.GetType().GetProperty('Buffer').SetValue($writer, [byte[]]::new(16384))
    $packet.Serialize($writer)
    $reader = [MegaCrit.Sts2.Core.Multiplayer.Serialization.PacketReader]::new()
    $reader.Reset($writer.Buffer)
    $copy = [SpireVersus.Network.CheckpointReady]::new()
    $copy.Deserialize($reader)
    if ($copy.Session -ne 12345 -or $copy.Act -ne 2 -or $copy.Round -ne 4 -or
        !$copy.Final -or $copy.Abort -or $copy.Step -ne $step -or $copy.Winner -ne $packet.Winner -or
        [Convert]::ToBase64String($copy.Roster) -cne [Convert]::ToBase64String(($packet.Roster ?? [byte[]]::new(0)))) {
        throw "Native round packet mismatch at $step"
    }
}
'Passed native build, ordered roster digest and result packet round trips.'

$borrow = [SpireVersus.Network.RaceLink].Assembly.GetType('SpireVersus.Network.ArenaService').GetMethod('Borrow')
foreach ($role in 'Host','Client') {
    $endpoint = Endpoint 11 ([MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType]$role) -Arena
    foreach ($round in 1,2) {
        $view = $borrow.Invoke($null, [object[]]@($endpoint.Proxy))
        $link = [SpireVersus.Network.RaceLink]::new($view,22,12345)
        if ($endpoint.Handlers.Count -ne 2 -or $endpoint.Subscriptions -lt 1) { throw 'Missing arena handlers' }
        $link.Publish(0,$round,'AtCheckpoint')
        $ink = [MegaCrit.Sts2.Core.Multiplayer.Messages.Game.Flavor.MapDrawingMessage]::new()
        $view.SendMessage($ink)
        $view.SendMessage($ink,[ulong]22)
        $view.Dispose()
        $link.Dispose()
        $view.Disconnect([MegaCrit.Sts2.Core.Entities.Multiplayer.NetError]::Quit,$false)
        if ($endpoint.Handlers.Count -or $endpoint.Subscriptions -or $endpoint.Packets.Count -ne $round) {
            throw "Arena leaked registrations or lost messages for $role"
        }
    }
}
'Passed consecutive host and client room teardown without disconnecting the match.'


function Deliver-Packet($from,$to) {
    if (!$from.Packets.Count) { throw 'Expected a network packet' }
    $m=$from.Packets[0].Message
    $from.Packets.RemoveAt(0)
    $to.Handlers[$m.GetType().Name].Invoke($m,$from.Id)
}
function Test-Objective($objective,$act,$limit,$left,$right,$winner) {
    $a = Endpoint 11 ([MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType]::Host)
    $b = Endpoint 22 ([MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType]::Client)
    $rules = [SpireVersus.Network.MatchRules]::new()
    $rules.Race = [SpireVersus.Combat.RaceRules]::new($objective,$act,$limit)
    $x = [SpireVersus.Network.RaceAgreement]::new($a.Proxy,22,999,$false,$false,1,$false,$rules,0)
    $y = [SpireVersus.Network.RaceAgreement]::new($b.Proxy,11,0)
    try {
        $y.Announce()
        Deliver-Packet $b $a
        Deliver-Packet $a $b
        Deliver-Packet $b $a
        Deliver-Packet $a $b
        if (!$y.Ready -or $y.Rules -ne $rules) { throw 'Objective was not negotiated' }
        $x.Link.Configure($rules.Race,3)
        $y.Link.Configure($y.Rules.Race,3)
        $x.Link.Publish($left[0],$left[1],$left[2])
        $y.Link.Publish($right[0],$right[1],$right[2])
        Deliver-Packet $b $a
        Deliver-Packet $a $b
        if ($limit) {
            $x.Link.Tick($limit-1)
            if ($a.Packets.Count) { throw 'Early cutoff' }
        }
        $x.Link.Tick($limit)
        if ($null -ne $x.Link.Winner) { throw 'Unacknowledged result' }
        Deliver-Packet $a $b
        Deliver-Packet $b $a
        $x.Link.Tick($limit)
        Deliver-Packet $a $b
        if ($x.Link.Winner -ne $winner -or $y.Link.Winner -ne $winner) { throw "Incorrect $objective result" }
    } finally { $x.Dispose(); $y.Dispose() }
}
Test-Objective ActSprint 2 0 @(1,34,'AtCheckpoint') @(1,32,'Exploring') 11
Test-Objective Survival 0 0 @(1,28,'Defeated') @(1,30,'Defeated') 0
Test-Objective Survival 0 0 @(1,28,'Defeated') @(0,5,'Exploring') 22
Test-Objective Survival 0 0 @(2,48,'Finished') @(2,48,'Finished') 0
Test-Objective TimedProgression 0 300 @(0,8,'Exploring') @(1,4,'Exploring') 22
Test-Objective TimedProgression 0 300 @(0,8,'Exploring') @(0,8,'Exploring') 0
'Passed negotiated sprint, survival, double defeat, two finishers, timed cutoff barrier and equal progress.'
