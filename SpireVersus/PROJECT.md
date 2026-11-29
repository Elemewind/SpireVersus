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

## Milestone 01 architecture review (baseline d67ac2c)

Keep the independent runs, host authority, private view protocol, alternate turns and ordered hit queues. Incrementally migrate shared combat internals to a detached native combat lifecycle. Adding more command prefixes alone duplicates semantics: the vanilla AttackCommand.Execute invokes CreatureCmd.Damage, records its results with AddResultsInternal, then invokes Hook.AfterAttack. Replacing Execute skips that sequence. Likewise a virtual OnPlay invocation skips wrapper-managed pile changes and callbacks. The current private deck and the native piles can disagree about which cards are in hand. Running the whole vanilla co-op turn manager unchanged would also reintroduce its shared-turn and scene assumptions.

Keep interception at the PvP-specific boundaries (opponent selection, private choices, direct damage settlement). Prototype the native wrapper and native pile ownership on the isolated checkpoint players before retiring the corresponding host implementation. Migrate one boundary at a time against paired behavioral traces. Keep the existing model allowlist until those traces agree.

| Deliverable and acceptance gate | Implemented / compile-tested | Standalone-tested | Game-runtime evidence |
| --- | --- | --- | --- |
| 01A. Mixed-effect card plays immediately, each deferred hit settles once, result consumers resume once after settlement, cancellation across disconnect/lethal. | Host choice suspension, deferred hit tasks and per-hit native result recording. The native attack command still returns before settlement. Native consumers that immediately inspect Results remain ineligible. | Private choice replay, handoff, ordered settlement without double application, lethal and abort cancellation. | Earlier mixed Iron Wave and Poison timing tests. New result recording and host choice adapter await runtime validation. |
| 01B. Duplicate and generated instances survive draw, choice, discard, exhaust and reshuffle with correct upgrades and privacy. | Checkpoint identity, bounded draw, private ordered optional/multiple choices and atomic discard/redraw. Generated instances and native pile ownership open. | Selection bounds, replay, atomic discard and reshuffle. | Earlier checkpoint restoration and upgrade checks. Later pile adapters pending. |
| 01C. Each character and each model family has a representative trace of trigger order, target, cost and resulting state. | Native modifiers, selected powers, relics, Block Potion, energy and Regent stars. Remaining triggers, summons and attached modifiers open. | Host turn and resource rules; no full-ecosystem test. | Earlier limited Strength, Dexterity, Poison, stars, relic and potion scenarios. |
| 01D. Enumerate all native models, identify shared dependencies, run base/upgraded scenarios and report verified versus excluded counts. | Metadata scanner groups direct dependencies. Classifier output alone cannot admit models. | Pure rules suite independent of catalog. | Historical 40 checkpoint cases across 20 cards. No verified full-catalog total. |

**Next 01A gate.** Compare a result-independent status attack with a result-consuming attack. Suspending every Execute would also delay the former's status. Preserve immediate execution through the status path; resume actual result consumers on the owner thread at the defender settlement boundary, even with an independent defender play in flight. Verify the native result fields and after-attack hook ordering before admitting either new consumer category.

**Validation path.** Build.ps1 and Tests/DuelRules.ps1 are permitted here. Keep the game-runtime and catalog runs pending until explicit approval covers the reported telemetry or an approved, egress-isolated test environment is provided. The documented PowerShell telemetry opt-out does not establish offline behavior for the game. Run the prepared NativeEffects checkpoint settlement case there, then compare native results and hook traces on both simulated endpoints. Graphical/live testing is still outstanding.

### Native integration checkpoint

Reviewed arlinda678/SpirePvp at 19c7c46: DuelDamage captures per-hit command context and replays damage; CombatPatches and NativeEffectSides scope opponent relations; PvpTargets uses owner/pet relationships; PvpCardGeneration filters generated pools; DeferredStatusTiming adapts status timing to simultaneous turns. No reference code imported. Its predicted-result and simultaneous settlement policies differ from our rules.

01A now invokes v0.114 CreatureCmd.GetDamageResults (dry run) and ApplyDamageResults (commit) once per queued hit at defender settlement and records AllResults on the original command. Original attack modifiers are frozen once; native HP-loss modifiers run at settlement. Target validation for AnyEnemy/AnyAlly is owner-relative within the active isolated duel. Both changes compiled; existing standalone rules passed. Native reflection, redirect behavior, asynchronous reactions and target patch remain runtime-unverified. A native regression queues a 10-damage attack then gives the defender 4 Block and expects 6 HP loss. Retain the existing roster until authorized runtime tests pass.

01D targeted v0.114 IL inspection confirms BlightStrike reads DamageResult.TotalDamage (includes Block); Feed and HandOfGreed inspect WasTargetKilled. Do not substitute unblocked or predicted damage. These are examples, not an exhaustive catalog. The scanner now distinguishes attack-result reads, damage fields and kill outcomes. These models remain excluded pending dedicated settlement-time outcome handlers, including explicit run reward isolation. Native wrapper and broad CreatureCmd.Damage interception remain pending: the detached combat still needs native piles, and replay must preserve the outer callbacks without applying attack modifiers twice.
