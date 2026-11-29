# Spire Versus

Target v0.114.0 (a7b9a9c0), .NET 9. Game references stay local.

## Milestones
[>] 00 architecture verification
[ ] 01 mod and multiplayer integration
[ ] 02 Standard and Blitz Race
[>] 03 1v1 combat rules
[ ] 04 compatibility
[>] 05 lives and showdown
[ ] 06 Standard and Blitz PvP
[ ] 07 Direct Duel variants
[ ] 08 lobby, spectating, rematches and UI
[ ] 09 Boss Rush, 3-4 players and teams
[ ] 10 package and regression checks
[ ] 11 final gameplay and multiplayer test
[ ] 12 fixes and release

## Evidence and decisions
Inspected data_sts2_windows_x86_64/sts2.dll metadata. NMultiplayerHostSubmenu.OnBlitzPressed and StartHostAsync are native menu entry points. RunManager.SetUpNewMultiplayer and SendPostActionChecksum, RunLobby rejoin handlers, and ActionQueueSynchronizer.RequestEnqueue/EnqueueAction exist. CombatManager.AwaitTurnEndAndSwitchSides, AttackCommand.ExecuteInternal/WithHitCount and NIntent.UpdateIntent exist. These names establish inspection points only. Execution order and safe independent-run/checkpoint boundaries still require verification.

Combat/DuelMatch.cs tracks two players, individual incoming hits, monotonic action revisions, alternating starters, checkpoint HP, lives and final showdown rounds. The host adapter will need to validate card costs, targets, Block and effects from authoritative state. No transport, native UI, game loader entry point or card integration yet.

## Build and test
PowerShell 7: run Tests/DuelRules.ps1 in a fresh process. Compiles combat sources and exercises checkpoint and showdown transitions. Standalone checks pass. No installable mod, runtime or multiplayer verification yet. The dotnet installation exposes no SDK.

## Next
Inspect vanilla action handler and checksum bodies, test whether independent PvE rooms can share the lobby connection, and verify the mod entry point against the installed loader. Preserve hands and draw order as private state. Continue development before requesting a final multiplayer test.
