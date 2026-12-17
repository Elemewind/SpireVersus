# Contributing to Spire Versus

Marsh maintains the project. For gameplay bugs, include both players' perspectives and relevant logs using the [reporting guide](README.md#troubleshooting-and-bug-reports). For changes, open a focused pull request explaining the player-visible behavior, affected modes, failure paths and verification performed.

## Build on Windows

Use PowerShell 7 with the Roslyn assemblies provided in its installation, Python 3 for the startup harness, and a local copy of STS2 v0.115.0 / 5b7e59a8 with its Windows game data and .NET 9 assemblies. The build checks the version and compiles against the game-supplied references. From the repository root, set `$game` to the game directory containing `release_info.json` and run:

```powershell
$game = Read-Host "Path to the target game directory"
./SpireVersus/Build.ps1 $game
./SpireVersus/Tests/RunRegressionSuites.ps1 $game
./SpireVersus/Package.ps1 $game
```

The package script writes a versioned ZIP under `SpireVersus/artifacts/` containing the DLL, manifest, installation guide, testing checklist and artwork notes. Portraits load from native game resources. The package adds no image files.

## Verification

The consolidated suite covers duel rules, simulated peer connections, custom settings, Quick Duel and startup hook registration. The default run compiles the NativeEffects harness. Its runtime phase requires the isolation conditions in the [project notes](SpireVersus/PROJECT.md).

For multiplayer changes, test both seats, disconnects, cleanup and a second match. Report which results came from automated fixtures and which came from live Steam or LAN sessions. Use the [device checklist](SpireVersus/TESTING_CHECKLIST.md) for graphical and Android validation. Preserve native gameplay outside Versus and keep game binaries, logs and machine-specific paths out of patches.
