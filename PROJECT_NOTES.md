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
