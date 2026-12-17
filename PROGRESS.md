# Spire Versus progress

## 1.0.0 · first release

- Uses six original Slay the Spire 2 textures, with Sword Boomerang for Blitz PvP. The game supplies the images at runtime. The repository's current source and 1.0 ZIP include no portrait PNGs.
- Packages STS2 v0.115.0 (5b7e59a8) with protocol 11. The eight regression suites passed, including 68 required hooks, transport simulations and the revised artwork mapping. All six textures were verified in the installed game pack. NativeEffects compiled only. Live menus and multiplayer still need device testing.


## 0.7.0 Foundation experimental · protocol 11 · local only

Target STS2 v0.115.0 (5b7e59a8). Marsh maintains the build. The protocol 10 preview and 0.6.2 fallback remain separate.

- RaceControllerSaves captures native room boundaries and NativeSeries records preparation, duel setup and round transitions. SaveChannel exchanges hashes and durable receipts through the current session. MatchRecovery verifies the paired slot before the detached ArenaRun restore. The host picks the saved match. Both original profiles are required.
- RaceLink negotiates Classic, Act Sprint, Survival and Timed Progression. Nonclassic outcomes freeze score updates until the host receives the guest’s final revision. RunManager.RunTime supplies the host clock. Rematches discard the recovery slot.
- Tests/RunRegressionSuites.ps1 returned 0 against the installed Windows build. DuelRules, CompetitionRules, CheckpointSaves, PairedRecovery, RaceLink, CustomRules, QuickDuel and Startup passed. Startup checked 68 required hooks. NativeEffects compiled only under the existing isolation safeguard.
- PairedRecovery exercised all five modes twice per simulated transport, changed LAN guest IDs, rejected wrong accounts, invalid proofs and missing pages, and checked both menu callbacks and cleanup. The fixture uses in-memory storage, native serialization and synthetic runs. It does not load a Godot scene or write real profile files.
- Pending live validation includes actual ModStorage persistence, pause controls, native room and duel reloads, disconnect timing, real Steam/LAN devices, Android builds and vanilla save isolation. See the packaged checklist. The v0.114.0 conditional build was not rerun.

## 0.7.0 Foundation preview · historical protocol 10 build

Target v0.115.0 public-beta, commit 5b7e59a8. Marsh maintains this build. The v0.114.0 / 0.6.2 fallback ZIP is unchanged. Build.ps1 selects the appropriate game symbol and manifest minimum. The final v0.114.0 conditional path could not be rebuilt after the game update.

- Reproduced a Harmony failure on the removed AttackCommand._singleTarget field. The v0.115.0 prefix now reads SingleTarget. Retained the older hook for v0.114.0.
- Protocol 10 carries checkpoint PvP starter and round limits plus Progressive deck and reward rules. Two surviving players at the cap draw the match before the next regular turn. Shared seeds use the native lobby and match details. Settings use v0.115.0 ModStorage. Existing external preset files stay untouched.
- Tests/RunRegressionSuites.ps1 exited 0 on .NET 9. DuelRules, CompetitionRules, CheckpointSaves, RaceLink, CustomRules, QuickDuel and Startup passed. Startup installed 65 hooks, validated duplicate initialization and rollback, all mode routes, simulated LAN metadata and Direct IP handling, power timing, turn ownership, bonus turns and one capped draw. NativeEffects compiled only. Runtime requires the isolated worker described in PROJECT.md.
- The checkpoint test reopened two independent native save records through simulated storage and verified floor, HP, gold and RNG. Separate fixtures cover damaged writes, receipt mismatch, interrupted promotion, terminal results and deterministic restart. No live save messages, automatic captures, save picker, Save & Quit or paired restoration are enabled. Direct IP identities change across restarts. Native resume needs verified isolation from vanilla slots. See [migration notes](docs/0.115.0-migration.md).
- Race goal policies have standalone tests only. Live Race retains classic behavior pending synchronized cutoff and end-of-run handling. Actual mod loading, ModStorage, game UI, Steam, LAN, Android and reworked card behavior remain manual checks. No release or push.

## 0.6.2 experimental · PvP stability and shared preparation

- In the pinned game, Intangible decrements at the native enemy turn-end boundary. Temporary Thorns expires at the opposing side’s boundary. The two PvP players share the native player side, so the engine’s empty enemy phase expired these protections before the opponent could attack. `NativeDuelPowerTiming.cs` maps five native callbacks to the actual acting seat. Intangible and temporary Thorns wait through the rival’s turn. Weak and Frail count the affected player’s turns. Hostile Vulnerable counts the affected player’s turns, retaining any remaining attack window on the application turn. Vulnerable from self or an unknown source waits through the rival’s turn.
- The timing hook requires a live turn and the exact arena state for the owner and acting player. It leaves the native decrement and removal operations in charge. Permanent Thorns has a native reactive damage hook and no expiration callback. Temporary Strength and Dexterity already use the active participants, as do the native start-of-turn checks for Block and Poison. Artifact is driven by power application. These paths retain native behavior.
- The playtest log shows Go for the Eyes throwing in `OnPlay` after the native attack completed. The pinned card reads `target.Monster.IntendsToAttack`, but a player target has no monster model. The exception exits the card wrapper before the native play-pile cleanup. `NativeDuelConditionalCards.cs` patches the single intent read and the matching glow check. A living player target qualifies for Weak, and a lethal hit skips it. Native damage, animation, Weak amount and pile cleanup still run through the original card action. The assembly scan found these direct intent reads in the card’s play and glow paths only.
- Progressive Duel already negotiated a host method, but the guest entered a second method picker. The shared series now binds the validated method from the agreement to both seats. Drafted is the default for a new lobby and for older presets saved with a local choice. Each player still prepares from their own character pool. The lobby and match display the selected method. Protocol 9 rejects peers with an incompatible rules version.
- DuelRules, RaceLink, CustomRules, QuickDuel and Startup passed against v0.114.0 / a7b9a9c0. Startup verified 65 hooks, both-seat power-boundary routing, living and lethal Go for the Eyes targets, and out-of-arena protection. Simulated peers agreed on Drafted, Constructed and Randomized, rejected invalid or incompatible agreement packets, and exercised teardown. NativeEffects compiled under the existing runtime isolation requirement.
- All five archive entries matched the release inputs, including the tested DLL. The [0.6.2 ZIP](SpireVersus/artifacts/SpireVersus-0.6.2-native-duel-experimental.zip) has SHA-256 `67420D2A839B0FD40C5AEA4D1340BD4A8AA8F20A7E414D4CC02D95C6852BC482`. The original 0.6.1 focus-border ZIP remains the fallback.
- Two-device gameplay remains pending for 0.6.2. The [checklist](SpireVersus/TESTING_CHECKLIST.md) covers real card previews, reactions, duration, shared preparation, rematches, disconnects and PvE checks.

## 0.6.1 experimental · Native UI and UX refinement

- Shared setup for all five modes pairs the existing illustration with grouped settings on wide screens and stacks them on narrow screens. Back and the action footer stay outside the scroll area.
- Setup borrows the target game's arrow texture, checkbox sprites, selection reticle, fonts and action scenes. Settings display values separately from labels. Checkpoints use checkboxes and keep one act selected. Modifiers start collapsed and show an enabled count. Presets and reset use secondary controls.
- Direct IP and results use the body bounds of the native popup. Mode cards wrap, the preparation prompt stays centered and the HUD keeps timed-turn colors while expanded details align left.
- The manifest sets 0.6.1 with author Marsh. The target remains STS2 v0.114.0 / a7b9a9c0 and configuration still uses protocol 8. Gameplay, network and combat source files match the 0.6.0 repository baseline.
- DuelRules, RaceLink, CustomRules, QuickDuel and Startup passed. The startup probe checked 58 Harmony hooks against .NET 9.0.7, five mode routes, six artwork resources, selector bounds and wide/narrow layout selection. NativeEffects compiled under the documented isolation requirement.
- The native focus corners extend outside the arrow button. The settings scroll viewport clipped them at the right edge. Each stepper now reserves 18 logical pixels for the native border. Marsh confirmed the fix in-game. The follow-up build and Startup probe passed, and the fixed ZIP contains that DLL and the original four accompanying files.
- The [corrected 0.6.1 ZIP](SpireVersus/artifacts/SpireVersus-0.6.1-focus-border-fix.zip) has SHA-256 `26F19E9EEFFDB489B1E45E827A7EEC6ADD83A4B60E18F701CFABB1D11ED61D88`. The first 0.6.1 ZIP had SHA-256 `54898EFF85A798DBF39FADC4FFBDF0CF38FAC5F0402E5451B07DCF2478076C29`.
- The [device checklist](SpireVersus/TESTING_CHECKLIST.md) covers the remaining visual checks across resolutions and input devices, plus live Steam and LAN checks.

## 0.6.0 experimental · Custom rules and rematches

- Built against STS2 v0.114.0 / a7b9a9c0. The consolidated DuelRules, RaceLink, CustomRules, QuickDuel and Startup suites passed, including all 58 startup hooks on .NET 9.0.7. NativeEffects compiled under the existing runtime isolation restriction. Simulated checks covered transport retention and release, three fresh session IDs, duplicate consent, stale votes, disconnection, presets, timer packet ordering, potion ownership and energy awarded once.
- The original 0.6.0 archive had SHA-256 `160DD7B614235E478A89FE97675C1DCB3E17A652F507B7CA5438A2F9408FD49F`. The documentation and Marsh attribution update repackaged the same gameplay DLL. Updated ZIP SHA-256: `F83E21C112D9DBD43162523D0A94ABD861961208E1010762D3103D3169C81507`.

- Protocol 8 validates and echoes an immutable host ruleset before embark. Standard and Blitz PvP support independent act selections and a last-selected-act elimination series. Standard and Blitz Race retain their original finish conditions. Elimination supports 1–10 lives, with the same total in the HUD, details and results. A fully unreachable schedule interrupts cleanly.
- Progressive Duel preserves independent character pools and deck preparation. The host's preparation preference applies to the host. The guest chooses locally. Presets and per-mode settings use schema 1 at `user://SpireVersus/match-settings.json`. No run state or session identities are saved.
- Optional PvP rules include a host-clocked turn deadline, potion restrictions and extra energy. The acting client submits native end-turn only after local input, modal and queue checks pass. Native cursor containers switch from lobby to shared combat input, release their room subscriptions on exit, and apply native visibility when returning to co-op.
- Completed connected matches offer mutual-consent rematch through native host admission and client JoinFlow. Only the transport survives cleanup. The new lobby negotiates a fresh session after character selection. Starter fight uses the native run-owned service, which disconnects during cleanup, and has no rematch action. Interrupted results also return directly to the menu.
- Live verification remains open for Steam, Windows Direct IP, Android LAN, consecutive rematches, timed choices, cursor transitions and graphical layout. Keep the 0.5.5 archive as an independent fallback. See the [release checklist](SpireVersus/TESTING_CHECKLIST.md).

## 0.5.5 experimental · Arena transitions and synchronization

- The desktop log identifies two old-room callbacks during the return to solo play. NCreature.OnUnfocus and CombatStateTracker.CallCombatStateChangedDeferred looked up the local player after the run identity changed. ArenaRun now detaches room controls and awaits RunManager.ExitCurrentRooms under the outgoing identity before cleanup and rebinding. Interrupted loads check cancellation before further scene changes. An unexpected replacement run interrupts the series instead of waiting for a fight it never entered. Graphical confirmation is pending.
- ProgressiveDuel.Choose was the caller in the focus warning. Its options are now keyboard-focusable and initial focus is deferred until the live, visible control accepts focus. The Direct IP popup also checks effective focus before handing it back.
- NativeSeries gives Armed and Result acknowledgments 90 seconds. A timeout interrupts the series and sends the existing abort packet. Independent progression, preparation and player turns remain untimed. A still-connected peer stalled before sending its build cannot be distinguished from a slow player by this protocol.
- The borrowed arena service prevents native map ink and drawing-mode updates from escaping a combat room with no shared map. Other traffic and normal multiplayer map drawing retain their native paths. RaceController sends terminal character and HP data. RaceLink preserves last-known values when older messages omit them, including the distinction between zero HP and unknown HP.
- The 0.5.4 character-pool and cooperative-card filters already cover Drafted, Constructed, Randomized and add-card rewards. Target runtime fixtures verify active-seat ownership of manual potion actions. No evidence established an infinite-combo queue defect. A player can keep playing a legal repeatable combo until they yield. Direct IP uses the native join flow, including its failure UI, disconnect and loading-state cleanup.
- Target v0.114.0 / a7b9a9c0. DuelRules, simulated RaceLink, QuickDuel and .NET 9.0.7 startup passed, including 52 hooks, five routes, six art slots, handshake compatibility, terminal data retention, two-room cleanup, checkpoint timeout and cancellation, potion sender checks and simultaneous death. NativeEffects compiled only under its existing isolation requirement.
- The [device checklist](SpireVersus/TESTING_CHECKLIST.md) covers the remaining Windows Direct IP crash retest, Android LAN, combat-to-map transitions, repeated matches, Poison death, focus and vanilla smoke checks. No live 0.5.5 multiplayer or graphical run was performed.

## 0.5.4 experimental · Results and Direct IP recovery

- The original GUI worktree already contained the four recovered series properties and a current-checkpoint readiness guard. Both 0.5.3 ZIPs and the original source backup were verified before editing. A successful intermediate DLL is in `SpireVersus/artifacts/checkpoints/0.5.4-results`.
- `VersusDesktopJoin.cs` uses the native generic popup and an address field with the native font. Closing the popup releases modal input before the existing ENet join flow starts. Malformed addresses show the game's error dialog. The native join path continues to show connection errors and timeouts. Neither the Godot logs nor the Windows application events supplied a matching Direct IP crash trace. The proposed UI fix needs a clean live retest.
- `MatchResult.cs` and `MatchFeedback.cs` use the game's popup frame, fonts and focusable actions. `RaceController.cs`, `NativeSeries.cs`, `NativeDuel.cs` and `RaceLink.cs` supply the existing result and progress data. Final results identify both characters by their localized names and show the round score and lives or the last known race progress. Match time is locally observed elapsed time. Unknown progress stays unavailable.
- `ProgressiveDuel.cs` uses native `CardMultiplayerConstraint.MultiplayerOnly` for Drafted, Constructed, Randomized and between-round rewards, keeping the chosen character’s pool and the existing final targeted-card rule.
- The reported 0.5.3 Steam match verified startup, all six paintings, setup, HUD and details, preparation, disconnect and menu return. Windows Direct IP reportedly crashed. Android LAN is pending. Out-of-turn potion use is an unconfirmed playtest observation deferred to another update.
- Build passed against STS2 v0.114.0 (`a7b9a9c0`). Startup passed 52 hooks, five modes, six art resources, LAN handshake, Direct IP parsing, checkpoint readiness, result and eligibility checks. RaceLink passed. The final ZIP is `SpireVersus/artifacts/SpireVersus-0.5.4-native-duel-experimental.zip`.

Next action is the [device test](SpireVersus/TESTING_CHECKLIST.md) of Direct IP success, invalid input, cancel and timeout, and race and duel results from both seats. Recheck Android LAN and menu cleanup in a second match.

## 0.5.3 experimental · GUI refinement

Built for STS2 v0.114.0 / a7b9a9c0 in the original GUI worktree. Local Git history starts at `a125155`. GitHub main `a6c31df` differs by the README rename and the 0.5.2 ZIP, which were synchronized by matching their Git blob hashes after command-line Git required sign-in.

- The upper-right HUD uses native character icons, health-bar art and outlined fonts. Compact race, checkpoint and duel layouts share a collapsed match-details control. LAN sessions show and copy a known join address. Readiness indicates a nonempty build packet received from the expected peer for the current checkpoint, with matching round, act and final flag. It clears during combat, on stop and when the round changes.
- Windows Join has a Direct IP button beside Refresh and a native popup for IPv4 input and connection. The Windows dialog accepts the copied endpoint with UDP port 33771. Android continues through its launcher’s Join screen.
- Match setup and deck preparation retain the existing options and card rules. The setup includes clearer preparation descriptions. Preparation uses native rewards, upgrade previews and relic selection. Round notices use the native banner. Interrupted or completed series show a native popup with a Main Menu action and clean up their overlays on return.
- The six supplied paintings are embedded in the DLL and display in the native portrait frames. See [artwork mapping](SpireVersus/ARTWORK.md) and the [GUI device checklist](SpireVersus/TESTING_CHECKLIST.md).

The prior 0.5.3 desktop playtest log records mod initialization, progression packets and multiple rounds completing. Repeated card and power UI exceptions in that log originated in TheFoolQOL hooks. The log also shows late native map drawing messages during a Steam arena transition. Combat continued after those messages. The final package still needs a clean Windows/Android visual and connection pass, including disconnect and menu restoration.

The final worktree passed the RaceLink suite and the startup probe on .NET 9.0.7. Startup checked all 52 required hooks, all five modes, the six embedded artwork slots, native LAN negotiation, round completion, rollback and duplicate initialization. The new checks exercise Direct IP address parsing and reject readiness for stale, future or mismatched checkpoint packets. Live input, layout and popup behavior are covered by the device checklist.

## 0.5.2 experimental — Duel completion, character pools and HUD

Built from the original checkout’s 0.5.1 commit `fbb6057` for STS2 v0.114.0 / a7b9a9c0. Both peers need the 0.5.2 package. Protocol 7 prevents a 0.5.1 peer from negotiating a match with the older round-completion behavior.

**Lethal Poison investigation.** In the Windows log, a player died at the start of their turn after Outbreak applied Poison. Enemy-turn start/end checksums then repeated into the thousands. In v0.114.0, the outer combat loop tests the turn state's `IsLive` flag independently of the win check's return value. Versus previously deferred the result while that loop was still live. `NativeDuel.CheckOutcome` now invokes the native turn state's `Cancel` once before scheduling the result. This stops the loop and releases pending turn waits. The exact audio source and the reported device crash still need live verification.

**Progressive Duel.** Drafted, Constructed, Randomized and between-round add-card offers use each participant’s character pool. Drafted provides three choices per pick. Randomized retains the character’s basic Attack and Skill when available. The final targeted-card rule still applies. A configurable colorless reward for the winner remains a deferred feature.

**HUD and skins.** The top-right match panel shows the duel number, numerical lives and whose turn it is. It uses the active native participant, including on extra turns. Starter fight has a single-fight caption and turn indicator. Opponent visuals are mirrored once at the visual parent so replacement bodies and animation layers inherit the facing. The laptop log identifies STS2 Skin Manager and KoboldSilent assets. Their live appearance still needs checking on each device.

**Automated verification.** The default regression runner passed DuelRules, RaceLink, QuickDuel and startup on the game’s .NET 9.0.7. Startup verified 52 hooks and the simulated LAN handshake. The new fixtures checked an active nonlethal turn, either player dying, simultaneous death, cancellation of the pending enemy-turn signal, one result on repeated checks, both turn labels, character-specific reward options and a mirrored authored transform. NativeEffects was compiled only under the existing isolation requirement.

See the [device checklist](SpireVersus/TESTING_CHECKLIST.md) for the muted Poison test, deck offers, HUD and skin checks.

## 0.5.1 experimental — Native PvP with acquired and constructed decks

Based on `4b58c76` on `codex/spire-versus-native-duel`, targeting STS2 v0.114.0 / a7b9a9c0. Install the same protocol 6 build on both peers. Use **Progressive Duel → Constructed → Create Lobby** for the vanilla catalog. **Starter fight** retains the separate one-fight diagnostic.

The normal PvP paths now use `NativeSeries`, `ArenaRun` and `NativeDuel`. Both peers exchange serialized character builds, check the host-first build hashes before room entry and agree on the winner before advancing lives. The temporary native multiplayer run uses copies with fresh duel HP. The independent run stays in memory. `ArenaService` scopes native message registrations to a round. The legacy QuickDuel simulator remains for regression fixtures. The two race modes retain independent progression.

Constructed enumerates vanilla pools except Deprecated, without a per-card compatibility list. Drafts, random picks and new-card rewards use native character and colorless reward generation. Existing eight-card preparation, final targeted pick, starting relic options, three lives and upgrades remain. Cards that depend on monsters, co-op allies or specific resources may behave differently in a two-player arena. No card-by-card guarantee.

Build and default regression runner passed. DuelRules, RaceLink (including build, digest and result packets plus two rounds of host/client handler cleanup), legacy QuickDuel, startup with 52 hooks on .NET 9.0.7 and simulated LAN negotiation passed. The headless packet fixture preallocates a buffer because native buffer growth logs through the absent Godot engine. NativeEffects was compiled only under the existing isolation rules.

### Live playtest feedback — December 8, 2026

The player reported that PvP worked very well overall with the cards tried so far. Full card coverage, rewards, repeated room transitions and PvE restoration remain unverified.

**High priority — loud audio on both devices and a laptop crash around lethal Poison.** In the initial report, Player 1 died from Poison applied by Player 2 (the Silent). The follow-up reports very loud, rapidly repeating audio on both devices. The laptop lagged and crashed while the phone kept running. It is unclear whether the Windows game alone or the whole system crashed. The cause and frequency are unknown. Audio spam could be a symptom or a contributor. See the [muted retest checklist](SpireVersus/TESTING_CHECKLIST.md#audio-loop-and-crash-retest).

**Progressive Duel feedback.** Drafted feels too random. Each pick offers two cards drawn from the combined character and colorless reward pools. The player also prefers keeping the HUD in the top right with numerical lives and no heart icons.

Other requests for the next update include improving the PvP UI and investigating whether third-party character skins can face the correct direction when shown as the opponent. No specific skin mod was identified.

## 0.5.0 experimental — Native two-player combat proof

Branch `codex/spire-versus-native-duel` starts at 0.4.4 documentation HEAD `3078711`, implementation `ce22d1d`. Target STS2 v0.114.0 public-beta (`a7b9a9c0`). Both peers require 0.5.0, which uses agreement protocol 5.

Choose **Progressive Duel → Host native duel**. The separate proof uses the real two-player lobby, native multiplayer run and first room transition with run saving disabled. `Integration/NativeDuel.cs` retains the encounter for assets and history, clears its monster slots and keeps both characters in the native player roster. It scopes opponent queries, model and pointer validation, positioning, single-player turn participation, input ownership and completion to the duel. Vanilla action queues, card execution, piles, costs, damage, Block, animation and checksums remain in control. The negotiated session chooses the starter. This is one fight with vanilla starter builds and immediate damage. Drafting, HP scaling, lives, checkpoint transitions and delayed settlement are outside the proof. **Create Lobby** still enters the previous modes.

The independent-run path now captures the scene tree from NGame before embark and installs handlers before releasing buffered messages. This addresses the observed Standard and Blitz disposed-screen stack trace. The full competitive race lifecycle remains future work.

Automated verification covered compilation, DuelRules, RaceLink with native lobby negotiation and mismatch rejection, legacy QuickDuel, and startup on the game's .NET 9.0.7 with 51 required hooks, rollback, idempotence and simulated LAN handshake. Inert fixtures checked both starters, alternating and bonus turns, allegiance and action guards. NativeEffects was compiled only under the existing isolation rules. No live fight has been verified. Follow [the gameplay checklist](SpireVersus/TESTING_CHECKLIST.md) on Windows and Android, especially for room entry, native input, turn flow, lethal resolution and clean re-entry. Broader character and effect compatibility remains unverified.

## 0.4.4 experimental — Illustrated mode cards and match setup

Continues the 0.4.3 UI implementation at `204bc7cc8dff6f74a844a5b906af64319d5476a7` on `codex/spire-versus-native-ui`, targeting STS2 v0.114.0 public-beta (`a7b9a9c0`). The implementation commit is `ce22d1dcff1f1823c241b4b3e0f5430a83f5e20f`.

The title menu is vanilla. Multiplayer adds Spire Versus as a third native selection panel beside Host and Join. It opens five illustrated native mode cards in the requested order. The card screen has no match settings. Each card opens configuration with its own portrait and detailed rules, applicable PvP or deck-preparation settings, Steam/LAN, Back, and Create Lobby. The screens share host settings across mode changes. At narrower widths the mode cards wrap and can scroll. The six temporary game textures are mapped independently in `Integration/VersusArtwork.cs`. See the [artwork replacement guide](SpireVersus/ARTWORK.md).

The white rectangles in the 0.4.3 screenshots came from the shared white nine-patch drawn with default white style-box modulation behind light text. The equivalent native character panels apply a 50% black tint to the background only. Configuration uses that tint and the native cream and gold text colors. The old lobby backplate is gone. The character lobby now adds one outlined, noninteractive match caption below the native heading, with mode, transport, applicable lives and HP, and the LAN host address. Its existing roster, artwork, readiness controls and Invite behavior stay in place.

Guests join from Multiplayer → Join and receive the host settings from the existing negotiation. Windows Direct IP is in the native Join screen. Android keeps the launcher's Join flow. Steam is the default. Creating a LAN lobby calls the existing native ENet path, and a bind failure keeps the user in configuration without falling back to Steam.

| Check | Result |
| --- | --- |
| Build and packaging | Passed. Verified the packaged DLL matches the build and the ZIP includes the artwork guide. |
| Startup and options | Passed on game .NET 9.0.7. Verified 35 hooks, duplicate-call protection and rollback, all five mode routes, optional settings, captions and six independent art slots. The game pack contains all six temporary textures at 378 × 288 and the native card and portrait scenes. |
| Hook count | 0.4.3 replaced ten obsolete 0.4.2 menu hooks with one entry hook. All 33 lobby, run and combat hooks remained. 0.4.4 replaces that entry hook with the Multiplayer panel hook and adds the Windows Join UI hook. |
| DuelRules, RaceLink, QuickDuel and native LAN handshake | Passed. Handshake and lobby regressions use simulated endpoints. NativeEffects compiled but its runtime phase was skipped under the documented isolation requirement. |
| Live LAN and graphics | The installed 0.4.3 DLL matched its package. Its live game log showed a Blitz ENet listener bind and close on UDP 33771. 0.4.4 preserves that host path. The isolated Steamworks startup blocker still prevents new screenshots and live 0.4.4 lobby verification. Android connection remains unverified. |

Retest **Multiplayer → Spire Versus**, the five cards and their configuration screens, Back, and the text-only character lobby first. Then host Blitz over LAN and run `Get-NetUDPEndpoint -LocalPort 33771` while the lobby is open and again after leaving. Join from Android using Multiplayer → Join if the listener is active. See the [installation guide](SpireVersus/INSTALL.md) and the [test checklist](SpireVersus/TESTING_CHECKLIST.md).

Local package: `SpireVersus/artifacts/SpireVersus-0.4.4-ui-lan-experimental.zip`. SHA-256: `4C5984509051EB7DDBAB4521F2AF3BACA1DA5B23DCF0BCFA62359C8C6A78171C`.

## 0.4.3 experimental — Dedicated UI and LAN routing

Continues from `1f70a478569f914907973433dba9715512d3aee9` on STS2 v0.114.0 public-beta (`a7b9a9c0`). Implementation commit `204bc7cc8dff6f74a844a5b906af64319d5476a7` is on `codex/spire-versus-native-ui`.

**What the live logs established.** The installed DLL and manifest matched the 0.4.2 build. The Windows session logged Steam host initialization and no ENet host startup, which explains the reported absence of UDP 33771. The log does not identify why the old toggle was ineffective. The networking investigation confirmed the desktop game exposes the same native ENet host and direct-IP join APIs used by the Android compatibility layer. The new Create Lobby action passes a snapshot of mode, transport, and settings directly to the selected transport. A failed LAN bind logs the native error and stays in setup. A successful bind logs its address and port, and native service disconnect logs closure.

**UI decisions.** The UI investigation inspected the target game's title, settings tab, Back, loading overlay, and character selection scenes. The title entry duplicates the native Multiplayer text button and uses the game's existing focus and reticle registration. The dedicated submenu uses native settings tabs, Back, action buttons, loading overlay, Spectral and Kreon fonts, and the character selection panel texture. The original five vanilla Host buttons are no longer used for Versus. Wrapped settings and mode descriptions scroll inside the setup screen. The compact lobby panel leaves the character and ready controls in place, and the handoff tracks the actual lobby screen independently of its UI nodes.

Steam starts selected. Transport stays selected while changing modes or backing out and reopening the retained setup screen. Duel HP and local Progressive Duel preparation use the existing rules. The host's preparation preset only affects their own starting build. Windows direct IP joins through the game's Join screen and ENet initializer. The Android procedure continues to use the same launcher's built-in LAN patch and native join path.

| Check | Result |
| --- | --- |
| Build and package | Passed against the exact v0.114.0 target. The ZIP contains the compiled DLL, manifest, install guide, and test checklist. The packaged DLL matches the build. |
| Startup and mode options | Passed on game .NET 9.0.7. Verified 34 required hooks, duplicate initialization and rollback, all five route definitions, Steam default, LAN retention across mode selection, and applicable HP/preparation settings. |
| Existing regressions | DuelRules, RaceLink, and QuickDuel passed. The network tests use simulated endpoints. |
| Native LAN handshake | Passed with distinct peer IDs and matching metadata. The native handshake rejected wrong versions, model hashes and missing gameplay mods. |
| NativeEffects | Compiled. Runtime execution is still pending under the documented isolation requirements. |
| Actual game launch | The isolated game reached platform initialization but stopped before the title screen because Steamworks could not determine the Steam client install directory. Screenshots, in-game navigation, the actual lobby listener and its shutdown, port-conflict UI, and two-device joining remain unverified. |

Changed files are `Integration/VersusMenu.cs`, `VersusScreen.cs`, `VersusUi.cs`, `VersusLobbyOptions.cs`, `VersusLanHost.cs`, `RaceController.cs`, and `ProgressiveDuel.cs`, plus `Tests/Startup.cs`, `Package.ps1`, `SpireVersus.json`, and the install and testing guides under `SpireVersus/`.

Local artifact is `SpireVersus/artifacts/SpireVersus-0.4.3-ui-lan-experimental.zip`. SHA-256 is `5A7FC8051815E4AB3CDE0E7A7335846491CC70269678CACCB3D03AE8F0C404F1`. The [install guide](SpireVersus/INSTALL.md) and [test checklist](SpireVersus/TESTING_CHECKLIST.md) describe how to confirm UDP 33771 while the lobby is open and how to test joining on both devices.

## 0.4.2 experimental — Optional Windows LAN host

This build extends the verified 0.4.1 startup commit `d75069b452e800e125f789e69b7613fd0be2e5e2`. The Windows Versus mode selector offers an unchecked LAN option. When enabled, it starts the game's `NetHostGameService` on UDP 33771 with native `PeerVersionInfo.LocalDefault()`, then initializes the same Standard or Blitz character lobby the mode normally uses. The existing five modes and Versus protocol are unchanged. The LAN option does not patch Steam, the platform strategy, or vanilla Host/Join.

The [launcher](https://github.com/ModinMobileSTS/Sts2MobileLauncher) pins its [LAN implementation](https://github.com/ModinMobileSTS/sts2-android-compat/blob/af54528a1c6d4bcb828f75e3eb2f43da3f597415/STS2AndroidPortCompat/Patches/LanMultiplayerPatches.cs#L762) in its `port-mod` submodule. Its [v0.114.0 public-beta target](https://github.com/ModinMobileSTS/sts2-android-compat/blob/af54528a1c6d4bcb828f75e3eb2f43da3f597415/targets/active/v0.114.0/target.json) uses the v0.113 patch family and matches the installed desktop `sts2.dll` SHA-256 `ddceb87905b6096deb7be975922e24a53992453675df26df545b1c46b1826c5d`. The phone sends its persistent or custom LAN ID through the game's `ENetClientConnectionInitializer`. The native desktop ENet host uses ID 1. The original game owns the handshake, including the build version, gameplay mods, and model database hash checks. Both devices need the same Spire Versus build.

The startup suite continues to verify all 43 hooks. Its new LAN fixture uses the native handshake manager and codec over simulated transit, with distinct host and mobile IDs. It checks acceptance of matching build and gameplay metadata and rejection of a wrong version, model hash, or missing gameplay mod. A separate Godot ENet smoke test passed reliable UDP traffic in both directions on localhost port 33771. Neither test runs an Android launcher or exercises the full game lobby over UDP.

Build, DuelRules, RaceLink, QuickDuel, startup/handshake, and package verification passed. NativeEffects compiled and its runtime phase remains pending under the existing isolation requirements. Windows-to-Android joining, character selection, embark, and the Steam/vanilla graphical smoke checks remain pending. See [installation and connection instructions](SpireVersus/INSTALL.md) and [the device checklist](SpireVersus/TESTING_CHECKLIST.md).

## Milestone 1 — Startup recovery

The authoritative baseline is `Elemewind/ShatteredSpire` at `2be34e0d4681c2c6e8f28b0463315b1cdf578379`. This milestone targets STS2 **v0.114.0 (a7b9a9c0)** on Windows x64. The development branch is `codex/spire-versus-startup`.

The baseline initializer tried to patch `OnSubmenuOpened()` through `NMultiplayerSubmenu`. The game declares that implementation on the base `NSubmenu`, and Harmony rejected the inherited patch target, aborting initialization. The reset hook now uses `NMultiplayerSubmenu.OnSubmenuShown()`, which the multiplayer submenu declares. An explicit vanilla Host reset and a saved copy of the host button state keep Versus mode selection scoped to its own menu flow.

Initialization resolves all declared hook targets and callbacks before patching. It reports failures with the target and callback, removes its own partial registrations if an installation fails, and installs the hooks only once per process. All five modes retain their existing routing and gameplay rules.

| Check | Result |
| --- | --- |
| Build and packaging | Passed against the v0.114.0 game assemblies. The experimental ZIP contains the DLL, manifest, installation instructions, and gameplay checklist. |
| Startup regression | Passed on the game's .NET 9.0.7 runtime with the game-supplied Harmony assembly. The real initializer registered all 43 expected hooks. A second call left the registration set unchanged. A forced failure confirmed owner-scoped rollback. |
| DuelRules, RaceLink, QuickDuel | Passed. The network fixtures use simulated peers and do not represent a live session. |
| NativeEffects | Harness compiled. NativeEffects runtime execution remains pending under the existing telemetry and isolation requirements. |
| Graphical and live multiplayer testing | Pending. Use [the startup and lobby checklist](SpireVersus/TESTING_CHECKLIST.md). |

Run the startup probe with `pwsh -NoProfile -File SpireVersus/Tests/Startup.ps1 -GameDir <game>`. The consolidated `RunRegressionSuites.ps1 -GameDir <game>` runs that probe and compiles NativeEffects. Pass `-RunNativeEffects` only once the NativeEffects runtime isolation requirement documented in [PROJECT.md](SpireVersus/PROJECT.md) is satisfied.
