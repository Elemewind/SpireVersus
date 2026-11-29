$ErrorActionPreference = 'Stop'
Add-Type -Path (Get-ChildItem "$PSScriptRoot/../Combat/*.cs").FullName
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
