# Current stage: randomized Mirror Gates

Implemented Act-I visible and hidden Gates on the existing prototype. Visible count probabilities are conditional: 0/1/2/3 expected fractions 0.5/0.45/0.049/0.001. Separate named RNG streams govern physical visible gates, mirror return gates, and coordinate-keyed hidden rolls. Placement uses a reachability walk from the start, excludes starting/boss/pre-boss rows, caps at three unique nodes, and does not edit edges or room types. Return gates use the same distribution; manual return remains available for tests with none on the chosen route.

Gates are optional post-room encounters: after a marked vanilla room is resolved and travel is enabled, an Enter/Return versus Leave dialog appears. Hidden eligibility is a completed EventRoom at an Unknown map point in the physical realm; the 8% roll is independent of visible generation. This is an extension after a vanilla event, not a replacement event. Offers are consumed per realm/coordinate and cannot be rerolled by reopening the map. Re-entry reuses the retained mirror graph. Only Act I is enabled; per-Act extension awaits later mirror Act support.

Verified v0.111.0 APIs: NNormalMapPoint.UpdateIcon and its _icon/_outline TextureRects, NMapScreen.Open/SetTravelEnabled, EventRoom.IsPreFinished, and existing guarded transitions. Original user-supplied purple cracked-mirror PNG is embedded unchanged and used for BOTH directions. No image generation or alternate portal artwork. Native map-state highlighting remains in place; appearance still requires visual verification.

Validation: Release builds pass with zero warnings/errors; 1,710 map/policy checks across 24 seeds pass. 200,000 probability trials: zero/one/two/three Gates = 100343/89514/9939/204; hidden hits = 16011. Eight Harmony method patches registered and unregistered successfully under .NET 9 against the installed game assemblies. No game scenes or room rewards were executed by these tests. Actual gameplay and visual acceptance remain outstanding; do not call this a verified playable release.

Non-saving experimental restrictions remain unchanged. See EXPERIMENTAL_TESTING.md for launch and test steps.

---
# Current stage: corresponding-floor return and Act exit

This section supersedes earlier coordinate-mismatch limitations below. Installed v0.111.0 assembly SHA256 remains 0861BFA1DF347538D932F22D580E75420F08082792EB914E53B4882764ACDBE9.

Added RealmMapView: clone the destination topology using SerializableActMap/SavedActMap; retain missing historical coordinates as completed display points; when the current coordinate has no outgoing edges, connect its temporary anchor to the children of the nearest valid same-row destination node. No coordinate history, floor, room, inventory or reward is recreated by switching. Retained physical and Shardfields graphs remain unmodified. The displayed return map includes temporary historical nodes/anchor edges, so it is not visually identical at already-completed floors; future topology is preserved.

Verified RunManager.EnterMapCoordInternal sets floor to row+1 and delegates room creation to the current vanilla Act. Its normal encounters/events/shop/rest/rewards and selected boss remain the placeholders. Verified EnterNextAct calls EnterAct, whose SetActInternal advances CurrentActIndex and clears coordinate history. The probe now releases its guard when CurrentActIndex is no longer zero, allowing ordinary Act II progression. Map marker is reinitialized after each view swap.

Validation: Release build succeeded with zero warnings/errors. Updated tests passed 1,610 assertions across 24 seeds, including repeated realm switches through the boss row, unchanged physical topology, floor preservation, replay rejection and map serialization. These use actual game map objects with a simulated run fixture. Actual room execution, rewards, Godot UI, Harmony activation and boss-to-Act-II transition are NOT verified. The playable-loop definition of done is still pending those observations; this is a staged experimental build, not a certified functional release.

Non-saving launch restrictions remain in force. See EXPERIMENTAL_TESTING.md. No custom monsters, art, events or random gates. Other mods that replace maps, special traversal relic behavior and persistent save/load are outside this stage. An in-run replacement of the active map is rejected by the probe. Do not call end and re-enter the probe during the same Act; the returned map is a RealmMapView rather than a new StandardActMap.

---
# The Shattered Spire — project notes

## Milestone 1 status — 2026-11-07

- GitHub read/write access confirmed for private repository MarshFur/ShatteredSpire.
- Initial inspection found an empty repository. Recheck found main at c64c257097583a6a713a0b40b07a2886eb5d7716 with a one-line README. No project instruction files exist.
- Prepared a minimal C# initializer, manifest, explicit local dependency configuration, and build staging target.
- No enemies, Mirror Gates, maps, animations, patches, or custom Acts implemented.
- Compilation and runtime verification remain BLOCKED. This is source setup, not a verified working release.

## Verified upstream baseline

Inspected Alchyr/ModTemplate-StS2 at commit `48151e01a97be713286f27c7f00511d4dc1cacec`:

- [Project SDK and references](https://github.com/Alchyr/ModTemplate-StS2/blob/48151e01a97be713286f27c7f00511d4dc1cacec/content/ModTemplate/ModTemplate.csproj): Godot.NET.Sdk 4.5.1, net9.0, local sts2.dll and optional Harmony usage.
- [Entry point](https://github.com/Alchyr/ModTemplate-StS2/blob/48151e01a97be713286f27c7f00511d4dc1cacec/content/ModTemplate/ModTemplateCode/MainFile.cs): MegaCrit.Sts2.Core.Modding.ModInitializer on a partial Godot Node with a public static initializer.
- [Manifest](https://github.com/Alchyr/ModTemplate-StS2/blob/48151e01a97be713286f27c7f00511d4dc1cacec/content/ModTemplate/ModTemplate.json): field names and minimum game baseline 0.107.0.
- [Template guidance](https://github.com/Alchyr/ModTemplate-StS2): BaseLib can be removed from project and manifest when unnecessary.

This project uses those public entry-point conventions. BaseLib, Harmony, and publicizer packages are omitted because this initializer needs none of them. No assets are loaded, so has_pck is false. No game state is modified, so affects_gameplay is false. Revisit these flags when adding content.

The minimum game version is the upstream template baseline, NOT a tested compatibility claim. The user's installed game version and assemblies are unavailable. Verify against the actual game before release.

## Prerequisites and setup

1. Install a .NET 9 SDK (a runtime alone cannot compile). Confirm `dotnet --list-sdks` lists a 9.0 SDK.
2. Install/update a legally owned Slay the Spire 2 copy through Steam. Record its version below before testing.
3. Copy `local.props.example` to `local.props`. Set Sts2DataDir to the directory containing your installed game's sts2.dll. On Windows the template uses `data_sts2_windows_x86_64` beneath the game directory. Use Steam's Browse local files to locate it; do not assume the example path exists.
4. Allow NuGet access for the pinned Godot.NET.Sdk 4.5.1 and its dependencies. A Godot editor/PCK export is not part of this code-only milestone.
5. From the project directory run:

```powershell
dotnet build ShatteredSpire.csproj --configuration Release
```

Successful builds stage only ShatteredSpire.dll and ShatteredSpire.json under `dist/ShatteredSpire/`. No game libraries are redistributed or copied by the project. Builds do not automatically install into the game directory.

## Install and smoke test (after a successful build)

1. Close the game.
2. Copy the entire `dist/ShatteredSpire` folder into the game's `mods` directory.
3. Launch the game and enable the mod if prompted by the game's mod interface.
4. Confirm The Shattered Spire is listed and the game log/console contains `[ShatteredSpire] Milestone 1: mod initialized.`
5. Confirm the main menu opens without loader errors. No gameplay differences are expected.
6. Record game version, SDK version, build result, and runtime result below.

For a distributable archive after validation, zip `dist/ShatteredSpire` with its folder intact. To uninstall, close the game and remove only that installed mod folder.

## Environment and blockers

- `dotnet --info` reports no SDKs installed; only runtimes are available. Build cannot proceed in this environment without an SDK.
- The registered Steam library has no STS2 installation; no STS2 uninstall registry entry was found. No game assembly path was provided. Other unregistered locations have not been exhaustively searched.
- Public Git clone failed due to network connectivity; upstream source inspection succeeded through the GitHub connector.
- The initial empty-repository blocker is resolved: main now has a bootstrap README commit. Development changes are based on that commit.
- All project changes are proposed on dev/milestone-1-setup for review against main. The assistant has not modified main.
- No ready-to-install binary is supplied because compilation has not succeeded.

## Validation record

- Project XML and manifest JSON: checked locally.
- C# compilation: blocked by missing SDK.
- Actual game version: unknown.
- Runtime smoke test: not run; game unavailable.
- Remote publication: development branch based on the bootstrap main commit; PR review is pending.

Milestone 1 acceptance remains pending successful compilation, game loading, and PR review.

## Milestone 2: first map experiment (2026-11-07)

Inspected the supplied v0.111.0 sts2.dll (SHA256 0861BFA1DF347538D932F22D580E75420F08082792EB914E53B4882764ACDBE9) locally. Decompiled inspection files remain outside the repository.

Verified APIs: StandardActMap(Rng, ActModel, ...), RunState.Map, RunState.VisitedMapCoords, RunManager.EnterMapCoord, NMapScreen.SetMap, SerializableActMap.FromActMap and SavedActMap. EnterMapCoordInternal derives ActFloor from coordinate.row + 1. RunManager.ToSave captures only the active map for the current act. SaveManager.SaveRun also writes profile progress; RunSaveManager separately checks ShouldSave.

Strategy: retain the exact physical map object, generate a second graph with a dedicated seeded RNG, and switch the active map without entering a room or rewriting progression. The probe retains one shared history and requires all historical coordinates to exist in the destination. Unsupported returns are refused rather than relocating or replaying a floor. This establishes a limited in-memory experiment; arbitrary return locations and persistent two-map saves require further work.

Added shardfields_probe enter/return/end/status console command, discovered through the game's mod command scan. It requires an already established non-saving single-player test run and an open, travel-enabled Act I map. Ordinary main-menu saved runs are intentionally refused. No command to create a non-saving game session is supplied. Game test-harness integration and visual smoke testing remain pending.

The active probe guards both map travel and room entry against old rows, same-floor alternative columns and skipped floors. SaveRun is suppressed during the probe. Vanilla room creation remains responsible for encounters and events. No custom monsters or random gates were added.

Build: workspace-local SDK 9.0.320 installed; mod and test runner compiled with zero warnings/errors against supplied game assemblies. Earlier missing-SDK/game-path blockers are resolved. Tests use real game map generation/serialization and a run bookkeeping fixture: they do not execute actual rooms, rewards, Godot UI, or full run save/load. Do not treat fixture results as in-game verification.

PowerShell-based Harmony registration verification was blocked because its CLR 10 is unsupported by the game's Harmony version. This does not establish a failure on the game's CLR 9, but runtime patch activation still needs verification there.

Run tests after copying local.props.example to local.props and setting Sts2DataDir:

    dotnet build ShatteredSpire.csproj -c Release
    dotnet run --project tests/MapProbe.Tests.csproj -c Release -- "PATH_TO_GAME_DATA_DIRECTORY"

This is an experimental development build, not a completed alternate Act. Persistence, unrestricted returns, multiplayer, UI/room/reward integration testing remain outstanding. Main is unchanged; development branch is dev/milestone-2-map-poc, based on Milestone 1.

Final automated result: PASS, 1068 checks across 24/24 compatible Floor-6 maps; zero generation refusals. GitHub publication attempt failed because the connector's create_tree tool became unavailable during the session. Source and build retained locally; remote branch exists but has not received these changes.


## Manual-session update
Published the exact ad5564d file snapshot to GitHub as 804ab3f (different parent history). Added opt-in SHATTERED_SPIRE_EXPERIMENT=1 for new non-saving single-player runs, saved-run load rejection, and SaveRun suppression for the experimental process. Build passed with zero warnings/errors. Actual game UI, rewards, traversal and return remain unverified. A --version launch probe returned no diagnostic output, so it does not establish that the game can run interactively. See EXPERIMENTAL_TESTING.md for the manual test protocol.

