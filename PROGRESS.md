# Spire Versus progress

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
