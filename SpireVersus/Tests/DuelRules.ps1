$ErrorActionPreference = 'Stop'
Add-Type -Path (@((Get-ChildItem "$PSScriptRoot/../Combat/*.cs").FullName) + "$PSScriptRoot/ChoiceFixture.cs")
$m = [SpireVersus.Combat.DuelMatch]::new(3, 0)
$m.BeginCheckpoint(5, 20, 7, 20, $false)
$initial = $m.Revision
$m.QueueHit(0, $initial, 6)
try { $m.QueueHit(0, $initial, 6); throw 'Accepted duplicate' }
catch [System.Management.Automation.MethodInvocationException] { }
$m.QueueHit(0, $m.Revision, 6)
$m.EndTurn(0, $m.Revision, 0)
if ($m.Health(1) -ne 20 -or $m.PendingHits(1) -ne 2) { throw 'Early damage' }
$m.EndTurn(1, $m.Revision, 10)
if ($m.Health(1) -ne 18) { throw 'Block calculation' }
$m.QueueHit(0, $m.Revision, 20)
$m.EndTurn(0, $m.Revision, 0)
$m.EndTurn(1, $m.Revision, 0)
if ($m.InDuel -or $m.Health(0) -ne 5 -or $m.Health(1) -ne 7 -or $m.Lives(1) -ne 2) { throw 'Checkpoint restore' }
$m.BeginCheckpoint(5, 20, 7, 20, $true)
if ($m.Active -ne 1) { throw 'Starter rotation' }
$m.EndTurn(1, $m.Revision, 0)
$m.QueueHit(0, $m.Revision, 20)
$m.EndTurn(0, $m.Revision, 0)
$m.EndTurn(1, $m.Revision, 0)
if ($m.Lives(1) -ne 1 -or $m.Health(1) -ne 20 -or $m.Active -ne 0) { throw 'Showdown reset' }
$m.QueueHit(0, $m.Revision, 20)
$m.EndTurn(0, $m.Revision, 0)
$m.EndTurn(1, $m.Revision, 0)
if ($m.InDuel -or $m.Winner -ne 0) { throw 'Elimination' }
'Passed delayed hits, duplicate rejection, Block, checkpoint HP, lives, rematch and elimination.'

$s = [SpireVersus.Combat.CheckpointSeries]::new(3,0)
if (!$s.Ready(0,$false,$false) -or $s.Ready(0,$false,$false) -or $s.BothReady) { throw 'Early or duplicate checkpoint' }
if (!$s.Ready(0,$false,$true) -or !$s.Finish(0,0,0) -or $s.Finish(0,0,0)) { throw 'Checkpoint settlement' }
if ($s.Lives(1) -ne 2 -or $s.Act -ne 1 -or $s.Starter -ne 1) { throw 'Carryover' }
if (!$s.Ready(1,$true,$true) -or $s.Ready(1,$false,$false) -or !$s.Ready(1,$true,$false)) { throw 'Final agreement' }
if (!$s.Finish(1,1,0) -or !$s.BothReady -or !$s.Finish(1,2,0) -or $s.Winner -ne 0 -or $s.Finish(1,3,0)) { throw 'Final showdown' }
'Passed checkpoint readiness, mismatched act rules, duplicate result rejection, alternating starts and final elimination.'

foreach ($mask in 1..7) {
    foreach ($lives in 1,3,10) {
        $series = [SpireVersus.Combat.CheckpointSeries]::new($lives, 0, $mask)
        $remaining = $lives
        foreach ($act in 0..2) {
            if (($mask -band (1 -shl $act)) -eq 0) {
                if ($series.Includes($act)) { throw "Unexpected checkpoint for mask $mask" }
                continue
            }
            $final = ($mask -shr ($act + 1)) -eq 0
            if ($series.Act -ne $act -or $series.LastSelected($act) -ne $final -or
                !$series.Ready($act,$final,$true) -or !$series.Ready($act,$final,$false)) { throw "Invalid schedule for mask $mask" }
            do {
                if (!$series.Finish($act,$series.Round,0)) { throw "Missing decisive result" }
                $remaining--
                if ($series.Lives(1) -ne $remaining -or $series.Lives(0) -ne $lives) { throw "Wrong lives" }
            } while ($final -and $remaining -gt 0)
            if ($remaining -eq 0) { break }
        }
        if ($series.Winner -ne 0) { throw "Missing elimination for mask $mask" }
    }
}
if ([SpireVersus.Combat.CheckpointSeries]::Reachable(6,2) -ne 2 -or
    [SpireVersus.Combat.CheckpointSeries]::Reachable(4,2) -ne 0) { throw "Unreachable acts included" }
'Passed every checkpoint schedule for 1, 3 and 10 starting lives and truncated run structures.'

$series = [SpireVersus.Combat.CheckpointSeries]::new(3,1,5)
$seed = [ulong]0x799E
if (!$series.Ready(0,$false,$true) -or !$series.Ready(0,$false,$false) -or !$series.Finish(0,0,0)) {
    throw 'Fixture could not commit Act 1'
}
if (!$series.Ready(2,$true,$true) -or !$series.Ready(2,$true,$false) -or !$series.Finish(2,1,1)) {
    throw 'Fixture could not commit first final duel'
}
$checkpoint = $series.Capture($seed)
$restored = [SpireVersus.Combat.CheckpointSeries]::Restore($checkpoint)
if ($restored.Round -ne 2 -or $restored.Starter -ne 1 -or $restored.Lives(0) -ne 2 -or $restored.Lives(1) -ne 2 -or
    !$restored.Final -or $restored.BothReady -or $restored.RoundSeed($checkpoint.MatchSeed) -cne $series.RoundSeed($seed) -or
    $restored.Finish(2,1,1)) { throw 'Save replay altered the original duel seed, starter, lives or outcome ledger' }
if (!$restored.Ready(2,$true,$true) -or !$restored.Ready(2,$true,$false) -or !$restored.Finish(2,2,1) -or
    !$restored.Finish(2,3,1) -or $restored.Winner -ne 1 -or $restored.Finish(2,3,1)) {
    throw 'Restored elimination settled incorrectly'
}
$caught = $false
try { [void]$restored.Capture($seed) }
catch [System.Management.Automation.MethodInvocationException] { $caught = $true }
if (!$caught) { throw 'Eliminated match could be revived through a new snapshot' }
$invalid = [SpireVersus.Combat.SeriesCheckpoint]::new(3,1,5,2,1,3,0,$true,$seed)
$caught = $false
try { [void][SpireVersus.Combat.CheckpointSeries]::Restore($invalid) }
catch [System.Management.Automation.MethodInvocationException] { $caught = $true }
if (!$caught) { throw 'Invalid saved remaining lives were accepted' }
'Passed deterministic duel restart state, fresh readiness, committed-round preservation and duplicate outcome rejection.'

# A played power leaves circulation while another card can still be redrawn.
$deckType = [SpireVersus.Combat.QuickDuel].Assembly.GetType('SpireVersus.Combat.DuelDeck')
$deck = [Activator]::CreateInstance($deckType, @([Random]::new(17), $null, 0, $null))
$deck.DrawHand()
$deck.Discard(0, $false)
foreach ($slot in 1..4) { $deck.Discard($slot) }
$deck.DrawHand()
foreach ($slot in 0..4) { $deck.Discard($slot, $false) }
$deck.DrawHand()
if (@($deck.Hand | Where-Object { $_ -ne [SpireVersus.Combat.DuelCard]::Empty }).Count -ne 4) {
    throw 'Cards removed from combat returned to the draw pool.'
}
'Passed played-card removal across reshuffles.'

$deck = [Activator]::CreateInstance($deckType, @([Random]::new(23), $null, 0, $null))
if ($deck.DrawCards(2) -ne 2) { throw 'Partial draw count' }
$first = $deck.Hand[0]
$deck.Discard(1, $false)
if ($deck.DrawCards(2) -ne 2 -or $deck.Hand[0] -ne $first -or $deck.Hand[1] -eq 0) { throw 'Partial hand overwritten or skipped' }
if ($deck.DrawCards(0) -ne 0 -or $deck.DrawCards(8) -ne 2 -or $deck.DrawCards(1) -ne 0) { throw 'Draw cap' }
'Passed partial draws, occupied slot preservation and hand capacity.'

$m = [SpireVersus.Combat.DuelMatch]::new(1,0)
$m.BeginCheckpoint(5,5,5,5,$false)
$results = [Collections.Generic.List[int]]::new()
$callback = [Action[int]]{param($lost) $results.Add($lost)}
foreach ($amount in 2,6,1) { $m.QueueHit(0,$m.Revision,$amount,$callback) }
$m.EndTurn(0,$m.Revision,0)
if ($results.Count) { throw 'Early hit result' }
$m.EndTurn(1,$m.Revision,2)
if (($results -join ',') -ne '0,5') { throw 'Incorrect blocked, lethal or cancelled hit result' }
'Passed ordered callbacks for blocked and lethal hits.'

$m = [SpireVersus.Combat.DuelMatch]::new(1,0)
$m.BeginCheckpoint(4,4,4,4,$false)
$a = $m.QueueHitResult(0,$m.Revision,3)
$b = $m.QueueHitResult(0,$m.Revision,4)
$c = $m.QueueHitResult(0,$m.Revision,1)
$m.EndTurn(0,$m.Revision,0)
if ($a.IsCompleted -or $m.Active -ne 1) { throw 'Attacker waiting blocked handoff' }
$m.EndTurn(1,$m.Revision,2)
if ($a.Result -ne 1 -or $b.Result -ne 3 -or !$c.IsCanceled) { throw 'Deferred results crossed lethal settlement' }
$m = [SpireVersus.Combat.DuelMatch]::new(1,0)
$m.BeginCheckpoint(4,4,4,4,$false)
$a = $m.QueueHitResult(0,$m.Revision,1)
$m.Abort()
if (!$a.IsCanceled -or $m.InDuel) { throw 'Abandoned result left pending' }
'Passed deferred result handoff, lethal cancellation and abort.'

$fx = [ChoiceFixture]::new()
$g = [SpireVersus.Combat.QuickDuel]::new([Random]::new(3),0,40,6,5,1,1,$fx,$null)
if (!$g.Apply(0,0,'Play',0,0) -or $g.ChoiceMask(1) -ne 0 -or $g.ChoiceMask(0) -ne 2 -or $g.Energy -ne 2) { throw 'Private suspended play' }
if ($g.Apply(0,1,'EndTurn',0,0) -or $g.Apply(1,1,'Choose',1,1) -or $g.Apply(0,1,'Choose',2,0)) { throw 'Invalid choice accepted' }
if (!$g.Apply(0,1,'Choose',1,0) -or $g.Apply(0,1,'Choose',1,0) -or $fx.Resumed -ne 1 -or $g.ChoiceMask(0) -ne 0) { throw 'Choice replay' }
if (!$g.Apply(0,2,'EndTurn',0,0)) { throw 'Choice blocked handoff' }
'Passed private choice ownership, stale submission, destination completion and handoff.'

$answers = [Collections.Generic.Queue[int]]::new()
foreach ($slot in 2,0,5) { $answers.Enqueue($slot) }
$masks = [Collections.Generic.List[int]]::new()
$request = [Func[int,Threading.Tasks.Task[int]]]{ param($mask) $masks.Add($mask); [Threading.Tasks.Task]::FromResult($answers.Dequeue()) }
$selection = [SpireVersus.Combat.HandSelection]::Select(7,2,3,$false,$request).GetAwaiter().GetResult()
if (($selection -join ',') -ne '2,0' -or ($masks -join ',') -ne '7,3,34') { throw 'Ordered multi-select bounds' }
$answers.Enqueue(5)
if ([SpireVersus.Combat.HandSelection]::Select(3,0,2,$true,$request).Result.Length) { throw 'Optional skip' }
'Passed ordered multi-select, minimum selection and optional skip.'

$deck = [Activator]::CreateInstance($deckType, @([Random]::new(9), $null, 0, $null))
$deck.DrawHand()
foreach ($slot in 0..4) { $deck.Indices[$slot] = 10 + $slot }
try { $deck.DiscardInstances([int[]](11,11)); throw 'Duplicate instance accepted' } catch [Management.Automation.MethodInvocationException] {}
if ($deck.Hand[1] -eq 0) { throw 'Partial discard on invalid selection' }
$deck.DiscardInstances([int[]](13,11))
if ($deck.Hand[3] -ne 0 -or $deck.Hand[1] -ne 0 -or $deck.Hand[2] -eq 0) { throw 'Wrong instances discarded' }
if ($deck.DrawCards(2) -ne 2) { throw 'Discard and draw failed' }
'Passed atomic identity-based hand discard and redraw.'
[SettlementFixture]::Verify()
[PileFixture]::Verify()

[ScopeFixture]::Verify()
$fx = [ChoiceFixture]::new()
$fx.ThrowOnResume = $true
$g = [SpireVersus.Combat.QuickDuel]::new([Random]::new(3),0,40,6,5,1,1,$fx,$null)
if (!$g.Apply(0,0,'Play',0,0)) { throw 'Expected pending play' }
try { $null=$g.Apply(0,1,'Choose',1,0); throw 'Expected fixture failure' } catch [Management.Automation.MethodInvocationException] {}
if (!$fx.Cancelled -or $g.ChoiceMask(0) -ne 0 -or $g.Apply(0,1,'EndTurn',0,0)) { throw 'Faulted game accepted input' }
'Passed checkpoint scope isolation, cancellation and faulted-play cleanup.'

$deck = [Activator]::CreateInstance($deckType, @([Random]::new(37), $null, 0, $null))
if ($deck.AddGenerated('Strike',100,'Hand',$true) -ne 'Hand' -or $deck.Indices[0] -ne 100) { throw 'Generated identity' }
$deck.DrawHand()
if ($deck.AddGenerated('Strike',101,'Hand',$true) -ne 'Discard') { throw 'Hand overflow' }
$deck.Discard(2,$false)
$null=$deck.AddGenerated('Strike',102,'Draw',$true)
if ($deck.DrawCards(1) -ne 1 -or $deck.Indices[2] -ne 102) { throw 'Generated top draw identity' }
'Passed generated instance identity, hand capacity and top-of-draw placement.'

$q = [SpireVersus.Combat.IncomingAttacks]::new()
foreach ($n in 6,6,8,6) { $q.Enqueue(0,$n) }
if ($q.FormatIntent() -ne ('6' + [char]0xD7 + '2 + 8 + 6')) { throw 'Lost hit order' }
if ([SpireVersus.Combat.PvpHealth]::Scale(39,3) -ne 117 -or [SpireVersus.Combat.PvpHealth]::Valid(0)) { throw 'HP multiplier' }
'Passed ordered intent formatting and PvP HP scaling.'

. "$PSScriptRoot/ModelDependency.ps1"
foreach($pair in @(@('CardPileCmd.AddGeneratedCardsToCombat','generation'),@('OrbCmd.Channel','companions'),@('DamageResult.get_TotalDamage','reads TotalDamage'),@('CardModel.EndOfTurnCleanup','turn-end hand lifecycle'),@('RunManager.get_Instance','run isolation'),@('CreatureCmd.Damage','damage command'))) {
    if ((Get-ModelDependency $pair[0]) -ne $pair[1]) { throw "Dependency classification: $($pair[0])" }
}
'Passed declaration-level catalog rules on synthetic call names.'

if ((Get-ModelDependency 'CardModel.GeneratePlayCount') -ne 'play repetition' -or
    (Get-ModelDependency 'Hook.AfterPreventingDraw') -ne 'draw lifecycle') { throw 'Lifecycle dependency classification' }
