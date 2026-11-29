param([Parameter(Mandatory)][string]$GameDir)
$ErrorActionPreference = 'Stop'
. "$PSScriptRoot/NativeEndpoints.ps1" $GameDir

$a = Endpoint 11 ([MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType]::Host)
$b = Endpoint 22 ([MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType]::Client)
$strike = [MegaCrit.Sts2.Core.Models.Cards.StrikeIronclad]::new()
$guard = [MegaCrit.Sts2.Core.Models.Cards.DefendIronclad]::new()
if ($strike.TargetType -ne 'AnyEnemy' -or $guard.TargetType -ne 'Self') { throw 'Unexpected native targets' }
# Detached test bodies use no run owner. The exercised native HP/Block methods
# do not consult a scene or player. Production receives both real lobby players.
$bodyType = [SpireVersus.Network.DuelLink].Assembly.GetType('SpireVersus.Integration.DuelCreatures')
$bodies = [Activator]::CreateInstance($bodyType,@($null,$null,40,$strike.DynamicVars.Damage.Props))
$game = [SpireVersus.Combat.QuickDuel]::new([Random]::new(12),0,40,
    $strike.DynamicVars.Damage.BaseValue,$guard.DynamicVars.Block.BaseValue,
    $strike.EnergyCost.Canonical,$guard.EnergyCost.Canonical,$bodies)
$hostLink = [SpireVersus.Network.DuelLink]::new($a.Proxy,22,101,$game)
$guest = [SpireVersus.Network.DuelLink]::new($b.Proxy,11,202,$null)
function Deliver($from,$to) {
    while ($from.Packets.Count) {
        $p = $from.Packets[0]
        $from.Packets.RemoveAt(0)
        $to.Handlers[$p.Message.GetType().Name].Invoke($p.Message,$p.Sender)
    }
}
try {
    $guest.Join()
    $a.Handlers.DuelRequest.Invoke($b.Packets[0].Message,33)
    if ($hostLink.Started) { throw 'Admitted stranger' }
    Deliver $b $a
    Deliver $a $b
    if (!$guest.Started -or $guest.View.Hand -ne 0 -or $hostLink.View.Hand -eq 0) { throw 'Private hands' }
    $start = $hostLink.View
    foreach ($slot in 0..4) {
        if ($hostLink.View.Card($slot) -ne 'Strike') { continue }
        $hostLink.Submit('Play',$slot,0)
        if ($hostLink.View.Sequence -ne $start.Sequence) { throw 'Allowed wrong target' }
        $hostLink.Submit('Play',$slot,1)
        Deliver $a $b
        if ($guest.View.Played -ne 'Strike' -or $guest.View.Hp -ne 40 -or $guest.View.Incoming -ne 6) { throw 'Immediate or missing damage' }
        break
    }
    if ($guest.View.Incoming -ne 6) { throw 'Expected attack in fixed hand' }
    $hostLink.Submit('EndTurn',0,0)
    Deliver $a $b
    foreach ($slot in 0..4) {
        if ($guest.View.Card($slot) -ne 'Defend') { continue }
        $guest.Submit('Play',$slot,1)
        $req = $b.Packets[0].Message
        Deliver $b $a
        $a.Handlers.DuelRequest.Invoke($req,22)
        Deliver $a $b
        break
    }
    if ($guest.View.Block -ne 5 -or $guest.View.Energy -ne 2) { throw 'Duplicate or missing Block' }
    $guest.Submit('EndTurn',0,0)
    Deliver $b $a
    Deliver $a $b
    if ($guest.View.Hp -ne 39 -or $guest.View.Block -ne 0 -or $hostLink.View.OpponentHp -ne 39) { throw 'Native hit resolution' }
    $plies = 0
    while ($hostLink.View.Winner -lt 0 -and $plies++ -lt 100) {
        $acting = if ($hostLink.View.Active -eq 0) { $hostLink } else { $guest }
        foreach ($slot in 0..4) {
            if ($acting.View.Card($slot) -eq 'Strike') {
                $acting.Submit('Play',$slot,1-$acting.Seat)
                Deliver $b $a
                Deliver $a $b
            }
        }
        $acting.Submit('EndTurn',0,0)
        Deliver $b $a
        Deliver $a $b
    }
    if ($guest.View.Winner -lt 0 -or $guest.View.Winner -ne $hostLink.View.Winner) { throw 'Winner divergence' }
    $left = [Collections.ArrayList]::new()
    $hostLink.add_PeerLeft({ [void]$left.Add(1) }.GetNewClosure())
    $guest.Leave()
    Deliver $b $a
    if ($left.Count -ne 1) { throw 'Leave not delivered' }
} finally { $hostLink.Dispose(); $guest.Dispose() }
if ($a.Handlers.Count -or $b.Handlers.Count) { throw 'Leaked duel handlers' }
'Passed two-peer Quick Duel from join to lethal and leave using native Strike, Defend, packet serialization and Creature HP/Block.'
