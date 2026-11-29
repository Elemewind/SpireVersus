# Spire Versus

Target v0.114.0 (a7b9a9c0), Windows x64, .NET 9. The public 1v1 scope is Standard Race, Blitz Race, Standard PvP, Blitz PvP and Progressive Duel. Quick Duel remains an internal regression fixture.

| Milestone | Status |
| --- | --- |
| Native multiplayer foundation and independent Standard/Blitz Race | Built, simulated two-peer regressions pass |
| Standard/Blitz PvP act gates, ready-up, lives and final showdown | Built, two checkpoint sessions exercised on game runtime |
| Progressive Duel preparation, rewards and upgrades | Built, native build and reward snapshots checked; complete UI loop unverified |
| Shared native combat and model compatibility | Partial |
| Settings, spectating, rematches, final packaging and user testing | Pending |

## Decisions and verified paths

- Vanilla co-op routes actions by shared run location and checks NetFullCombatState. Independent runs use NGame.StartNewSingleplayerRun, native Blitz or Standard rules, and a separate negotiated lobby connection. No global checksum override.
- Integration/RaceController.cs intercepts RunManager.EnterNextAct only for checkpoint PvP. The original transition runs once after both players complete a nonfinal checkpoint. The final gate ends the competitive run. Three lives carry across checkpoints. Starting seat alternates. PvE death ends the match in this build.
- Integration/CheckpointSession.cs and Combat/CheckpointSeries.cs synchronize both arrivals, act, session and round identity. Native checkpoint snapshots preserve original run HP and inventory. Duels use eligible deck instances with upgrades and native max HP. Temporary effects and consumables reset from the checkpoint copy each round. A stalemate is a draw after 200 turns without a change in total HP.
- Integration/ProgressiveDuel.cs offers drafted, constructed and randomized eight-card builds, a relic choice or roll, and a card reward or upgrade after each surviving round. The duel engine and checkpoint coordinator are shared. Quick Duel is available to automated regressions.
- NativeDuelEffects runs supported models' virtual effects. All six characters' basic Strike/Defend variants, Twin Strike, Venerate, Cloak of Stars and Poisoned Stab are supported. Direct AttackCommand hits resolve individually at the defender's turn end. Poison applies immediately, uses its native turn-start trigger, and has a separate native power icon and hover tip. The supported relic, potion and character mechanics include Vajra, Anchor, Divine Right, Block Potion and Regent stars.

## Validation and limitations

Build.ps1 -GameDir <game> builds artifacts/SpireVersus.dll and its manifest. Tests/DuelRules.ps1, Tests/RaceLink.ps1, Tests/QuickDuel.ps1 and Tests/NativeEffects.ps1 exercise rules, message codecs and game-runtime effects. Run each in a fresh PowerShell 7 process. NativeEffects includes two simulated checkpoint sessions from ready-up to regular resumption and final elimination; NativeEffects also verifies original run isolation, upgrade and seat restoration, native Poison timing and progressive reward snapshots. No graphical or live multiplayer validation.

Unsupported cards, afflictions and enchantments are excluded from the current checkpoint draw pool. Only supported relics and potions activate. Competitive save/resume, full card/relic/potion compatibility, spectator views, settings, rematch controls and release packaging remain open. Progressive deck preparation has a limited offer pool. Next validate both actual act exits and UI lifecycles, expand native compatibility and complete remaining multiplayer features before final packaging.
Milestone 01 adds native modifier dispatch, Dexterity, Oddly Smooth Stone, random-opponent attacks and mixed Block/attack execution. Remaining shared dependencies include native piles and choices, damage-result callbacks, attached card modifiers and summons. Deferred milestones 02-06 and their confirmed requirements versus proposals are recorded in SPEC.md.
NativeEffects exercises all 20 registered cards at base and upgraded levels through checkpoint restoration (40 cases). Unsupported inventory and attached card modifiers are reported in the game log at duel creation. Full-catalog execution, graphical and live multiplayer verification remain pending.
Played cards now consult native GetResultLocationForCardPlay once per play. Only cards sent to discard recycle into the host draw pool. Tests/Catalog.ps1 inspects installed assembly metadata, including async bodies, and emits model/dependency rows for pile commands, choices, hit results, companions and power application. These are direct-call indicators, not playability verdicts. Native piles for in-effect draw/selection and delayed damage-result continuations remain open. Build and standalone rules passed; game-runtime verification of this batch is pending.
Shared host deck now supports bounded draws into vacant slots. Turn-start draws use it; native in-effect draw commands, synchronized choices and hit-result continuations still need integration. Build and standalone pile/rules regressions passed. Catalog classification distinguishes draw and movement calls; catalog totals remain unverified. Static inspection found the reported host in PowerShell's Application Insights DLL. Microsoft documents a pre-start POWERSHELL_TELEMETRY_OPTOUT setting for PowerShell alone. The game ships separate Sentry libraries. Process attribution and an offline game-runtime configuration remain unconfirmed.
