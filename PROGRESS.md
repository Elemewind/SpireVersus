# Spire Versus progress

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
