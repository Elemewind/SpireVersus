# Spire Versus progress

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
