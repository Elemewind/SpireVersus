# Install Spire Versus 1.0.0

Created and maintained by **Marsh**.

Use Slay the Spire 2 **v0.115.0 (5b7e59a8)** and the same Spire Versus ZIP on both devices. This LAN path uses the built-in join screen from [ModinMobileSTS/Sts2MobileLauncher](https://github.com/ModinMobileSTS/Sts2MobileLauncher).

## Prepare a Progressive Duel deck

Choose **Progressive Duel**, set **Deck preparation**, then select **New Match**. The host’s method applies to both players. Drafted is the default and lets each player pick one of three cards for each deck slot. Constructed lets each player choose cards from their own character’s pool. Drafted and Constructed let each player choose a starting relic. Randomized rolls a deck of the selected size and starting relic for each player independently. The roll keeps a basic Attack and Skill when available. Between-round card offers use the player’s own pool. Cooperative-only cards stay out of preparation and rewards. If you still need a direct enemy target on the last pick, the selection narrows to those cards.

Standard PvP and Blitz PvP use your acquired deck at act checkpoints. The character's PvE build stays separate from combat copies. All three modes use the game's combat engine. **Starter fight** is a separate single-fight test using starter decks and normal HP. Install 1.0.0 on both devices. This build uses protocol 11.

## Custom rules

Choose a mode, then adjust its rules before creating a lobby. Elimination matches start at three lives by default. In Standard PvP and Blitz PvP, the last selected reachable act starts repeated duels until one player loses their last life. A run with no reachable selection shows an interrupted result.

PvP modifiers start off. **No potions** blocks manual use and Fairy in a Bottle during duels. **Extra energy** adds 1–3 energy on the active player's turn. **Turn timer** allows 30, 60, 90 or 120 seconds. At zero the acting client waits until the native end-turn control and action queue are ready. Independent play and preparation are untimed.

In Progressive Duel, select 4–16 cards (default 8) and a between-round reward policy. For checkpoint PvP, choose alternating or randomized starters. The optional limit ends the match as a draw after the selected number of regular turn pairs if both survive. Bonus turns are free.

For Race and checkpoint PvP, leave the seed blank for random or enter a shared seed. Use match details to copy it. Enable **Reuse seed for rematches** to play the same seed again.

## Save and resume an unfinished match

Both devices must use the same **protocol 11** package. The earlier 0.7.0 preview used protocol 10. The following steps are for live testing.

1. Start one of the five modes with **New Match**. Both players should reach the first room or preparation screen. Starter fight and unlaunched lobbies have no save.
2. Use **Save & Quit** from the pause menu on either device. Keep both games open while they return to the menu. After a crash or disconnect, use the last jointly confirmed checkpoint.
3. On the original host, open **Multiplayer → Spire Versus**, choose a mode to reach settings, then **Load a Match from Save**. Select a Host slot and **Host saved match**. The saved mode and transport apply. To remove a local slot use **Delete → Confirm delete**. Removing either copy prevents paired recovery.
4. The original guest joins through **Multiplayer → Join** using Steam or the new LAN address. Keep the original game profiles on both devices. Check the restoration notice before embarking. The saved characters, builds, Ascension and rules take precedence over the lobby selections.
5. Compare progress on both devices. A room may replay. Unfinished choices can reopen. A duel restarts at Turn 1 with its original starter. Never expect a mid-turn resume. After a missing save or incompatible build, check both profiles and versions before trying again.

**Race objectives.** Classic is unchanged. Act Sprint ends when the selected act is completed. An unavailable act interrupts the match. Survival ends on elimination or draws if both players finish. Timed Progression uses the host’s native timer (1–60 minutes). A finish or defeat can decide it early. At cutoff, completed acts take priority over floor. Equal progress draws.

## Local settings

 Settings use the game’s ModStorage on v0.115.0. Old v0.114.0 preset files stay untouched. Recreate those presets in this build.

**Presets** saves, loads, renames, overwrites and deletes named configurations on this device. Each mode also remembers its last settings. **Reset to defaults** restores the selected mode. Loading a preset opens its editable configuration.

At the end of a connected match, both players can choose **Rematch** to return to character selection on the same transport. **Return to Main Menu** declines. Interrupted matches and the standalone Starter fight use the main-menu return.

## Windows host

1. Close the game. Back up any previous Spire Versus DLL and manifest and remove them from the game's `mods` directory.
2. Extract `SpireVersus.dll` and `SpireVersus.json` together into `mods`. Launch the game normally.
3. Open **Multiplayer → Spire Versus → Progressive Duel**. Choose **LAN / Direct IP** for Android or local Windows guests. Choose **Constructed** and select **New Match**. Steam is the default on a fresh launch.
4. Keep the lobby open. Send the guest the address shown in the Versus match caption. If the laptop has several adapters, use the one on the same network as the phone. Windows Firewall may need to allow inbound UDP **33771** for the game on the private network.
5. If nobody can join, run `Get-NetUDPEndpoint -LocalPort 33771` while the character lobby is open. Look for `[Spire Versus] LAN listener active` or the bind error in the game log. A failed bind stays on the mode screen and shows a native error dialog.

A Windows guest installs the same build and opens **Multiplayer → Join**. For Steam, select the host from the normal friend list. For LAN, select **Direct IP** beside Refresh, enter the displayed host IPv4 address, and choose **Connect**. The copied address with port also works. The port is **33771**. The host's mode and settings arrive automatically.

## Android guest

Android requires a matching public-beta launcher profile. Availability and live cross-device play are unverified. If the matching target is absent, use Windows for this preview.

1. In the launcher, select the **v0.115.0 public-beta** game payload and its full **v0.115.0** compatibility target. Keep the launcher's built-in local LAN multiplayer patch enabled in **Extra Settings → System**.
2. With the game closed, use the launcher's **Mods → Import Mod** and select the same ZIP. Enable Spire Versus in the launch profile that uses the v0.115.0 payload, and keep only one version installed. Neither device needs a separate LAN mod.
3. Connect the phone to the laptop's local network. In the game, choose **Multiplayer → Join** to open **Join LAN Game**. Enter the laptop's IPv4 address and port **33771**, then join. The host's mode and settings arrive automatically.
4. Confirm both screens show Progressive Duel and the same preparation method. Choose characters and ready up. If the host selected **Constructed**, each player can browse their own character’s pool after embark.

If the game reports a version or mod mismatch, check both payloads and enabled mods. For the first test, keep matching gameplay mods and leave the launcher's extra LAN compatibility mod names empty. A timeout before character selection usually warrants checking the host address, UDP port, and whether the Wi-Fi network allows devices to reach each other.

To remove Spire Versus, close the game and remove its files or disable it in the active Android profile.
