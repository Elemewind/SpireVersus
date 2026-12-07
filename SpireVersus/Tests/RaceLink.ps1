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
$offer = [SpireVersus.Network.RaceAgreement]::new($a.Proxy,22,88,$true,$false,3)
$join = [SpireVersus.Network.RaceAgreement]::new($b.Proxy,11,0)
try {
    $join.Announce()
    $a.Handlers.RaceLobbyMessage.Invoke($b.Packets[0].Message,22)
    $b.Handlers.RaceLobbyMessage.Invoke($a.Packets[0].Message,11)
    if ($offer.Ready -or $join.Ready) { throw 'Early launch' }
    $a.Handlers.RaceLobbyMessage.Invoke($b.Packets[1].Message,22)
    $b.Handlers.RaceLobbyMessage.Invoke($a.Packets[1].Message,11)
    if (!$offer.Ready -or !$join.Ready -or !$join.Checkpoints -or $join.HpMultiplier -ne 3) { throw 'Handshake failed' }
    $join.Link.Publish(2,48,'Finished')
    $a.Handlers.ProgressMessage.Invoke($b.Packets[2].Message,22)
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

