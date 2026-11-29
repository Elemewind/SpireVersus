# Spire Versus

Target v0.114.0 (a7b9a9c0), .NET 9. Game references stay local.

## Milestones
[>] 00 architecture verification
[B] 01 mod and multiplayer integration
[>] 02 Standard and Blitz Race
[>] 03 1v1 combat rules
[>] 04 native card, power, relic and potion compatibility
[>] 05 lives and showdown
[>] 06 checkpoint roster restoration; live checkpoint scheduling pending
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
Both peers opt in at a two-player lobby. Host owns private decks, turn, energy, targeting and hit queues. NativeDuelEffects runs audited native card OnPlay, potion OnUse and relic hooks on detached combatants. Only commands for the current duel effect and its owner enter the adapter. Strike, Defend and Twin Strike use native model code. Each predefined loadout has Vajra and one Block Potion. Regent additionally gets Divine Right, Venerate and Cloak of Stars. Each attack hit is calculated at play time and settles against defender Block at turn end.

CheckpointPlayer uses native player serialization to restore copies at full HP bound to separate lobby IDs. NativeDuelEffects.FromCheckpoint uses the restored inventories, including upgrades and potion slots. NativeEffects test executes an upgraded deck card and consumes a potion on the copy. The checkpoint adapter is not yet reachable from an act transition. It does not support arbitrary card hooks, enchantments, or all relics.
## Build and validation
PowerShell 7 with bundled Roslyn: Build.ps1 -GameDir <game> builds artifacts/SpireVersus.dll against local game/.NET 9 binaries. No proprietary dependencies committed. Tests/RaceLink.ps1 -GameDir <game> compiles again and passes two simulated peers with native packet serialization, independent room progress, stale/duplicate/gap checks and handler cleanup. Tests/DuelRules.ps1 passes. Race agreement and winner convergence pass on simulated endpoints. Tests/NativeEffects.ps1 runs under the game-supplied .NET 9 runtime with 16 Harmony hooks. Verified native Twin Strike hits, Strength, Regent stars, Block Potion and isolated checkpoint deck play. Tests/QuickDuel.ps1 passes lobby join through lethal and leave with two simulated peers, native packet codecs, card values, and Creature HP/Block. UI and live two-client play remain unverified.

## Next
Wire checkpoint ready-up, deck-instance hand selection and restoration into Standard/Blitz act transitions. Extend supported native primitives, reactive hooks and character mechanics. Graphical and live multiplayer checks remain pending.
