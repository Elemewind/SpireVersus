# Milestone 1 — Startup recovery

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
