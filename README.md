# Spire Versus

**A two-player competitive multiplayer mod for Slay the Spire 2, created and maintained by Marsh.** Pick your own character and build your own deck. Race a friend up the same seeded Spire, meet at an act checkpoint to fight with the deck you built, or go straight to deck preparation and a duel.

**Spire Versus 1.0.0** targets **STS2 v0.115.0, build `5b7e59a8`**. Both devices need the same game build and mod package (protocol 11). Steam is the default transport. Windows hosts can also open a LAN lobby for Windows or a matching Android launcher. Android support for this build is unverified.

**Experimental multiplayer recovery** covers the five main modes. Both players need their original local checkpoints. The host opens **Load a Match from Save** from a mode settings screen. The guest uses the usual Join screen. An active duel restarts on Turn 1. Starter fight is excluded. Use this package on both devices, including if you already installed the earlier protocol 10 preview. [Recovery status](docs/0.115.0-migration.md)

[Download 1.0.0](SpireVersus/artifacts/SpireVersus-1.0.0-v0.115.0.zip) · [Nexus Mods](https://www.nexusmods.com/slaythespire2/mods/1706) · [0.6.2 fallback for v0.114.0](SpireVersus/artifacts/SpireVersus-0.6.2-native-duel-experimental.zip) · [Installation and connections](SpireVersus/INSTALL.md) · [Version history](CHANGELOG.md)

## Choose a mode

Open **Multiplayer → Spire Versus** and select an illustrated mode. Both players choose characters in the native lobby and ready up.

| Mode | How you build | When you meet | What wins |
| --- | --- | --- | --- |
| Standard Race | Play independent Standard runs on the same seed | Compare progress in the HUD throughout the climb | Finish first or outlast your opponent by default, or choose another objective |
| Blitz Race | Use the game's faster Blitz progression | Race independently, with no duel | Same race finish and defeat rules |
| Standard PvP | Acquire your character's deck and relics during a Standard climb | Duel after selected acts using combat copies of your builds | Eliminate your opponent or survive their PvE defeat |
| Blitz PvP | Acquire your build through Blitz progression | Same checkpoint system, with Blitz pacing | Same lives and PvE defeat rules |
| Progressive Duel | Prepare 4–16 cards (default 8) and select or receive a starting relic | Start with a duel, then add or upgrade a card between surviving rounds | Reduce your opponent to zero lives |

For a first look at combat, open **Progressive Duel → Starter fight**. This separate one-fight option uses starter decks and normal HP. Choose regular Progressive Duel to draft and develop a deck across rounds.

## Install and start a match

1. Download the ZIP above. On GitHub, open the file and select **Download raw file**. Use the same archive on both devices.
2. **Windows:** close the game and extract `SpireVersus.dll` and `SpireVersus.json` together into the game's `mods` directory. Replace the previous pair when updating. The build uses the game's own .NET and Harmony assemblies.
3. **Android guest (unverified, only if a matching target exists)** Use ModinMobileSTS's unofficial launcher with its **v0.115.0 public-beta** payload and matching compatibility target. Enable its built-in LAN patch under **Extra Settings → System**, then use **Mods → Import Mod** and enable the ZIP in the active profile. [Supported launcher](https://github.com/ModinMobileSTS/Sts2MobileLauncher)
4. **Host:** launch the game and look for **Spire Versus** in **Multiplayer**. Select a mode, adjust the rules, choose **Steam** or **LAN / Direct IP**, then **New Match**.
5. **Guest:** for Steam, open **Multiplayer → Join** and select your host from the friend list. For LAN, join the host's local network. On Windows select **Direct IP** beside Refresh. On Android open **Join LAN Game** through **Multiplayer → Join**. Enter the host's displayed IPv4 address and UDP port **33771**.
6. Check the mode on both screens, choose characters and ready up. In Progressive Duel both players use the host’s deck preparation method and build from their own character’s pool.

To uninstall, close the game and remove the two mod files on Windows or disable the mod in the Android launch profile. [Detailed setup and firewall checks](SpireVersus/INSTALL.md)

## Configure the competition

Settings sit beside the mode illustration on wide screens and stack on smaller screens. Change numeric values with the arrow controls and expand **Modifiers** for optional PvP rules. **Presets**, **Reset to defaults** and **New Match** stay in the footer.

| Setting | Choices and effect |
| --- | --- |
| Starting lives | 1–10 per player, default 3, in elimination modes. A decisive duel costs the loser one life. Completing an act costs none. |
| Act checkpoints | In Standard PvP and Blitz PvP, select one or more of Acts 1–3. All three start enabled. Unselected acts use native progression. The last reachable selected checkpoint repeats duels until elimination. A wholly unreachable selection interrupts the match. |
| Duel HP | 1×–4×, default 1×. Checkpoint duels start at full scaled HP on combat copies. The exploration build is kept separately. Starter fight uses 1×. |
| Preparation | The host chooses the method for both players in Progressive Duel. **Drafted** is the default and offers one pick from three, once per deck slot. **Constructed** lets you fill your deck with cards from your character's pool. **Randomized** rolls each player’s deck and starting relic independently. The final option is constrained to an enemy-targeting card if needed. Cooperative-only cards are excluded from preparation and card rewards. |
| Optional PvP modifiers | All start off. **Turn Timer** allows 30, 60, 90 or 120 seconds. At expiry, a mandatory choice or busy native queue can delay end turn. **No Potions** blocks manual use and Fairy in a Bottle in PvP. **Extra Energy** grants +1 to +3 on the active player's PvP turn. |
| Race objective | Classic keeps the original rules. Act Sprint ends at the selected act. Survival rewards the last survivor. Timed Progression compares completed acts and then floor at the host’s time limit. Equal progress draws. |
| Shared seed | Leave blank for a random run. In Race and checkpoint PvP the host can set one shared seed and reuse it on a rematch. Copy it from match details. |
| Checkpoint PvP | Alternate starters or randomize each duel. An optional cap of 1–50 regular turn pairs ends the match in a draw if both players survive. Bonus turns do not consume a regular turn. |
| Progressive Duel | Choose 4–16 starting cards. Between rounds allow adding or upgrading, adding only, or upgrading only. The last option skips the reward if no upgrade is available. |
| Presets | Save, overwrite, rename, load or delete named configurations on your device. A loaded preset stays editable. Each mode remembers its last settings and offers **Reset to defaults**. |

With one life and only Act 3 selected, the first decisive duel after Act 3 settles the match. With five lives and Acts 1 and 2 selected, play one duel after Act 1, return to the climb, then fight the elimination series at Act 2. A simultaneous defeat in a duel ends in a draw. Native Ascension is carried into the run and arena from lobby setup.

## During and after play

The compact upper-right HUD shows the opponent's last reported race progress or the current duel, turn and lives. Expand match details for the negotiated rules and connection information. Remote cursors are scoped to the lobby and shared PvP combat. Each player explores, shops and prepares independently.

PvP uses the native combat engine for cards, damage, Block, powers, statuses, relics and character abilities. Versus routes enemy targeting to the opposing player, alternates the active seat and checks who owns each submitted combat action. Intangible and temporary Thorns protect through the rival’s attack turn. A living PvP target qualifies for Go for the Eyes’ conditional Weak. Native bonus turns are preserved. Individual card, relic, potion and third-party interactions still need playtesting.

Results display both characters, outcome and locally observed match time, plus last-known race progress or duel scores and lives. A disconnect interrupts the match. After a completed connected match, both players can choose **Rematch** to return to character selection with the same rules and fresh progression. **Return to Main Menu** leaves. Starter fight and interrupted matches offer menu return only.

## Compatibility and common questions

- **Which mode should we try first?** Standard Race is a familiar climb with a finish line. Starter fight is the shortest route to trying native PvP. Progressive Duel puts deck construction first.
- **Can we play without Steam multiplayer?** Yes. A Windows host can select LAN. Both devices need network access to the host on UDP 33771. The supported Android launcher supplies its own join screen. Windows-to-Android gameplay on this release still needs a live test.
- **Can we resume after disconnecting?** Rehost the last jointly committed checkpoint. Both original players must have their saves. Joining a still-running match is unsupported.
- **Will other mods or newer game builds work?** The supported target is the exact build above. Match gameplay mods on both peers. Test unusual cards, relics and skins individually. Prior logs showed exceptions in TheFoolQOL UI hooks.
- **What has been tested?** The 1.0 suites verified 68 startup hooks, six distinct vanilla artwork paths, paired save and recovery with simulated peers, timed cutoff and race outcomes, all five mode routes, PvP power boundary and card target routing, protocol 11 preparation on simulated peers, preset migration, LAN handshake and rematch consent fixtures. NativeEffects compiled. Its isolated runtime test and live 1.0 playtesting are pending.
- **What still needs device testing?** Live Steam rematches, Windows Direct IP failure and retry, Android LAN, cursor transitions, mobile layout and timer expiry during mandatory choices. A prior Windows Direct IP crash and loud repeated audio around lethal Poison remain open playtest findings. Mute audio before investigating Poison. [Gameplay checklist](SpireVersus/TESTING_CHECKLIST.md)

## Troubleshooting and bug reports

If **Spire Versus** is missing, check the exact game build, the DLL/manifest pair and the active mod profile. For version or synchronization errors, compare game builds, mod versions and enabled mods on both devices. For a LAN timeout, use the host's LAN IPv4 address, check Wi-Fi client isolation, and allow the game through the host's private-network firewall on UDP 33771. The installation guide includes a Windows listener check.

For a crash, unexpected disconnect or divergent result, save both players' logs before another run. The Windows game log is at `%APPDATA%\SlayTheSpire2\logs\godot.log`. Include the game and mod versions, platforms, mode, transport, host/guest roles, steps, expected and actual behavior, and relevant log excerpts or screenshots. Redact personal details. [Report an issue](https://github.com/Elemewind/SpireVersus/issues)

## Development and contributing

The mod lives under `SpireVersus/`. `Integration/` contains the native menu, HUD, combat hooks and room transitions. `Network/` negotiates immutable host rules and carries progress and checkpoint messages over Steam or ENet. `Combat/` contains duel and elimination logic. `Tests/` holds the regression suites. In-game portraits come from the installed game. [Build, test and contribute](CONTRIBUTING.md) · [Development record](PROGRESS.md)

## Credits and license

**Marsh — Creator, Author, and Maintainer.** Slay the Spire 2 is developed by Mega Crit. The mod uses the game's Godot UI and its bundled Harmony library. Android compatibility targets the work of ModinMobileSTS. The six supplied illustrations are catalogued in the [artwork guide](SpireVersus/ARTWORK.md).

The repository currently provides no project license file. Game assets and third-party components remain subject to their respective rights and licenses.

## AI Assistance

Spire Versus is created and maintained by **Marsh**, with substantial development assistance from OpenAI's GPT (Astra) and ChatGPT/Codex. These tools contributed to implementation, technical research, architectural planning, debugging, testing assistance and documentation.

Marsh directs the original concept, creative direction, gameplay design, development decisions and oversight. Spire Versus is an independent, unofficial community mod and is not affiliated with, sponsored by or endorsed by OpenAI or Mega Crit.
