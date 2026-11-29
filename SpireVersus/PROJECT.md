# Spire Versus

Target v0.114.0 (a7b9a9c0), .NET 9. Game references stay local.

## Milestones
[>] 00 architecture verification
[B] 01 mod and multiplayer integration
[>] 02 Standard and Blitz Race
[>] 03 1v1 combat rules
[>] 04 starter card compatibility
[>] 05 lives and showdown
[ ] 06 Standard and Blitz PvP
[>] 07 Quick Duel, other variants pending
[ ] 08 lobby, spectating, rematches and UI
[ ] 09 Boss Rush, 3-4 players and teams
[ ] 10 package and regression checks
[ ] 11 final gameplay and multiplayer test
[ ] 12 fixes and release

## Verified architecture and decisions
v0.114.0 implementation IL: RunManager.SetUpNewMultiplayer uses the lobby service for action, map, act and reward synchronizers. ActionQueueSynchronizer.RequestEnqueue includes the run location. ChecksumTracker.ObtainAndTrackChecksum builds NetFullCombatState.FromRun and tracks indexed checksums. Independent rooms cannot form one vanilla lockstep run. Keep all vanilla checks intact.

Network/IndependentRun.cs calls NGame.StartNewSingleplayerRun for Standard or Blitz. It uses the solo service player ID, supplied acts, modifiers, ascension and seed, and suppresses vanilla slot writes. Network/RaceLink.cs borrows the native multiplayer service for two-peer progress only. MessageTypes.Initialize discovers mod INetMessage types. Sender identity comes from the transport. Session, protocol, revision and terminal-state checks guard the public progress stream. Reliable delivery failure or gaps halt progress pending recovery. Do not attach the retained multiplayer service to RunManager.

Combat/DuelMatch.cs handles individual incoming hits, revision guards, alternating starters, checkpoint HP, lives and final showdown. Quick Duel reuses this queue with a native Creature resolver for each hit.

## Race integration
Integration/RaceController.cs adds a native Race button on Standard and Blitz multiplayer selection screens. Both players opt in. RaceAgreement negotiates a fresh host session and registers progress handlers before unlocking embark. Vanilla lobby cleanup with disconnectSession=false releases menu polling; the race then owns updates until run cleanup. The HUD shows opponent progress and the host-adjudicated winner. The first finish or defeat observed by the host settles a 1v1 race. Disconnects mark it interrupted. Race saves, independent seeds and spectating remain pending.

## Quick Duel
Both peers select Quick Duel in an unready two-player lobby. No PvE run starts. The host owns two shuffled ten-card Strike/Defend decks, 40 HP, three energy and five-card opening hands. Each reliable request carries session, client nonce, revision, slot and target. The host validates ownership, turn, hand, target and cost; views disclose only the recipient hand and public card plays. Strike targets the opponent; Defend targets self. Native model values, Creature HP/Block methods, NCard rendering and NIntent display are integrated. The adapter covers these two unmodified card effects. General CardModel.OnPlay, reactive powers/relics, character mechanics and checkpoint deck import remain open.

## Build and validation
PowerShell 7 with bundled Roslyn: Build.ps1 -GameDir <game> builds artifacts/SpireVersus.dll against local game/.NET 9 binaries. No proprietary dependencies committed. Tests/RaceLink.ps1 -GameDir <game> compiles again and passes two simulated peers with native packet serialization, independent room progress, stale/duplicate/gap checks and handler cleanup. Tests/DuelRules.ps1 passes. Race agreement and winner convergence pass on simulated endpoints. All 11 Harmony hooks installed in an isolated process using the game-supplied .NET 9 runtime. Tests/QuickDuel.ps1 passes lobby join through lethal and leave with two simulated peers, native packet codecs, card values, and Creature HP/Block. UI and live two-client play remain unverified.

## Next
Extend the verified two-card adapter to native card effects and checkpoint duels. Validate the lobby scene, NCard and NIntent lifecycle on a live build. Still pending: real scene transitions and rendering, competitive save/reconnect, remaining modes and final release checks.

