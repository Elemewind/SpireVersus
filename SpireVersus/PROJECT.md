# Spire Versus

Target v0.114.0 (a7b9a9c0), .NET 9. Game references stay local.

## Milestones
[>] 00 architecture verification
[B] 01 mod and multiplayer integration
[>] 02 Standard and Blitz Race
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

## Verified architecture and decisions
v0.114.0 implementation IL: RunManager.SetUpNewMultiplayer uses the lobby service for action, map, act and reward synchronizers. ActionQueueSynchronizer.RequestEnqueue includes the run location. ChecksumTracker.ObtainAndTrackChecksum builds NetFullCombatState.FromRun and tracks indexed checksums. Independent rooms cannot form one vanilla lockstep run. Keep all vanilla checks intact.

Network/IndependentRun.cs calls NGame.StartNewSingleplayerRun for Standard or Blitz. It uses the solo service player ID, supplied acts, modifiers, ascension and seed, and suppresses vanilla slot writes. Network/RaceLink.cs borrows the native multiplayer service for two-peer progress only. MessageTypes.Initialize discovers mod INetMessage types. Sender identity comes from the transport. Session, protocol, revision and terminal-state checks guard the public progress stream. Reliable delivery failure or gaps halt progress pending recovery. Do not attach the retained multiplayer service to RunManager.

Combat/DuelMatch.cs handles individual incoming hits, revision guards, alternating starters, checkpoint HP, lives and final showdown. Native card effects and authoritative multiplayer duels remain pending.

## Race integration
Integration/RaceController.cs adds a native Race button on Standard and Blitz multiplayer selection screens. Both players opt in. RaceAgreement negotiates a fresh host session and registers progress handlers before unlocking embark. Vanilla lobby cleanup with disconnectSession=false releases menu polling; the race then owns updates until run cleanup. The HUD shows opponent progress and the host-adjudicated winner. The first finish or defeat observed by the host settles a 1v1 race. Disconnects mark it interrupted. Race saves, independent seeds and spectating remain pending.

## Build and validation
PowerShell 7 with bundled Roslyn: Build.ps1 -GameDir <game> builds artifacts/SpireVersus.dll against local game/.NET 9 binaries. No proprietary dependencies committed. Tests/RaceLink.ps1 -GameDir <game> compiles again and passes two simulated peers with native packet serialization, independent room progress, stale/duplicate/gap checks and handler cleanup. Tests/DuelRules.ps1 passes. Race agreement and winner convergence pass on simulated endpoints. All 11 Harmony hooks installed in an isolated process using the game-supplied .NET 9 runtime. No graphical or live two-client verification.

## Next
Verify competitive card targeting and host authority at checkpoint duels. Still pending: real scene transitions and rendering, competitive save/reconnect, remaining modes and final release checks.
