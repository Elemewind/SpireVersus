$ErrorActionPreference = 'Stop'
Add-Type -Path "$PSScriptRoot/../Combat/CompetitionRules.cs"

function AssertDecision($rule, $hostState, $guestState, [string]$expected, [int]$seconds = 0, [bool]$cutoff = $false) {
    $actual = $rule.Decide($hostState, $guestState, 3, [TimeSpan]::FromSeconds($seconds), $cutoff)
    if ($actual.ToString() -ne $expected) { throw "Expected $expected, got $actual with $rule" }
}

$start = [SpireVersus.Combat.RaceSnapshot]::new(0,0,$false,$false)
$actOne = [SpireVersus.Combat.RaceSnapshot]::new(1,16,$false,$false)
$actTwo = [SpireVersus.Combat.RaceSnapshot]::new(2,31,$false,$false)
$lateActTwo = [SpireVersus.Combat.RaceSnapshot]::new(2,38,$false,$false)
$finished = [SpireVersus.Combat.RaceSnapshot]::new(3,48,$true,$false)
$defeated = [SpireVersus.Combat.RaceSnapshot]::new(1,21,$false,$true)

$classic = [SpireVersus.Combat.RaceRules]::new()
AssertDecision $classic $start $actTwo Pending
AssertDecision $classic $finished $actTwo HostWins
AssertDecision $classic $actTwo $defeated HostWins
AssertDecision $classic $defeated $defeated Draw
$sprint = [SpireVersus.Combat.RaceRules]::new('ActSprint',2,0)
AssertDecision $sprint $actOne $actTwo GuestWins
AssertDecision $sprint $actTwo $actTwo Draw
if ($sprint.IsValid(1)) { throw 'An unreachable act sprint was accepted' }
$survival = [SpireVersus.Combat.RaceRules]::new('Survival',0,0)
AssertDecision $survival $finished $actTwo Pending
AssertDecision $survival $finished $finished Draw
AssertDecision $survival $defeated $actOne GuestWins

$timed = [SpireVersus.Combat.RaceRules]::new('TimedProgression',2,0)
if ($timed.IsValid(3)) { throw 'A timed race accepted an act goal and no deadline' }
$timed = [SpireVersus.Combat.RaceRules]::new('TimedProgression',0,300)
AssertDecision $timed $actTwo $actOne Pending 299 $true
AssertDecision $timed $actTwo $actOne Pending 300 $false
AssertDecision $timed $actTwo $actOne HostWins 300 $true
AssertDecision $timed $actTwo $lateActTwo GuestWins 300 $true
AssertDecision $timed $actTwo $actTwo Draw 300 $true
AssertDecision $timed $actTwo $finished GuestWins 299 $false
$invalid = [SpireVersus.Combat.RaceSnapshot]::new(3,44,$true,$true)
if ($invalid.IsValid(3)) { throw 'An inconsistent finish/death snapshot was accepted' }
'Passed race policies, unreachable sprint validation, asymmetric progress, cutoff barrier and draws.'

$alternating = [SpireVersus.Combat.ArenaRules]::new()
foreach ($seed in [ulong]10,[ulong]11) {
    foreach ($round in 0..15) {
        if ($alternating.Starter($seed,$round) -ne (($seed + $round) -band 1)) {
            throw 'The alternating starter differs from the existing series'
        }
    }
}
$random = [SpireVersus.Combat.ArenaRules]::new('Randomized',3)
$starters = @(0..31 | ForEach-Object { $random.Starter(987654,$_) })
$replayed = @(0..31 | ForEach-Object { ([SpireVersus.Combat.ArenaRules]::new('Randomized',3)).Starter(987654,$_) })
if (($starters -join ',') -ne ($replayed -join ',') -or
    0 -notin $starters -or 1 -notin $starters -or $random.ReachedRoundLimit(5) -or
    !$random.ReachedRoundLimit(6) -or $alternating.ReachedRoundLimit(1000)) {
    throw 'A starter schedule or duel round limit was inconsistent'
}
$progressive = [SpireVersus.Combat.ProgressiveRules]::Default
if ($progressive.AvailableReward($false).ToString() -ne 'AddOnly' -or
    $null -ne ([SpireVersus.Combat.ProgressiveRules]::new(8,'UpgradeOnly')).AvailableReward($false) -or
    ([SpireVersus.Combat.ProgressiveRules]::new(8,'UpgradeOnly')).AvailableReward($true).ToString() -ne 'UpgradeOnly') {
    throw 'Incorrect fallback for decks without remaining upgrades'
}
if (!$progressive.IsValid -or $progressive.StartingDeckSize -ne 8 -or
    !([SpireVersus.Combat.ProgressiveRules]::new(4,'AddOnly')).IsValid -or
    !([SpireVersus.Combat.ProgressiveRules]::new(16,'UpgradeOnly')).IsValid -or
    ([SpireVersus.Combat.ProgressiveRules]::new(3,'AddOnly')).IsValid -or
    ([SpireVersus.Combat.ProgressiveRules]::new(17,'UpgradeOnly')).IsValid) {
    throw 'Invalid progressive settings'
}
'Passed deterministic starter replay, regular turn-pair caps and progressive deck/reward validation.'
