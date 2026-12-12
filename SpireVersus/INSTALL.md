# Install Spire Versus 0.6.1 experimental

Created and maintained by **Marsh**.

Use Slay the Spire 2 **v0.114.0 (a7b9a9c0)** and the same Spire Versus ZIP on both devices. This LAN path uses the built-in join screen from [ModinMobileSTS/Sts2MobileLauncher](https://github.com/ModinMobileSTS/Sts2MobileLauncher).

## Prepare a Progressive Duel deck

Choose **Progressive Duel → Constructed → Create Lobby**. After both players ready up, the guest can choose Constructed too. Choose eight cards and a starting relic. Constructed shows cards from your own character. Drafted gives you eight picks of one card from three. Randomized keeps a basic Attack and Skill when available and fills the other slots automatically. Between-round card offers also come from your character’s pool. Cards marked multiplayer-only by the game are excluded from Progressive Duel preparation and rewards. If you still need a direct enemy target on the last pick, the selection narrows to those cards. Some special cards require specific characters, resources or combat conditions.

Standard PvP and Blitz PvP use your acquired deck at act checkpoints. The character's PvE build stays separate from combat copies. All three modes use the game's combat engine. **Starter fight** is a separate single-fight test using starter decks and normal HP. Install 0.6.1 on both devices. This build uses protocol 8.

## Custom rules

Choose a mode, then adjust its rules before creating a lobby. Elimination matches start at three lives by default. In Standard PvP and Blitz PvP, the last selected reachable act starts repeated duels until one player loses their last life. A run with no reachable selection shows an interrupted result.

PvP modifiers start off. **No potions** blocks manual use and Fairy in a Bottle during duels. **Extra energy** adds 1–3 energy on the active player's turn. **Turn timer** allows 30, 60, 90 or 120 seconds. At zero the acting client waits until the native end-turn control and action queue are ready. Independent play and preparation are untimed.

**Presets** saves, loads, renames, overwrites and deletes named configurations on this device. Each mode also remembers its last settings. **Reset to defaults** restores the selected mode. Loading a preset opens its editable configuration.

At the end of a connected match, both players can choose **Rematch** to return to character selection on the same transport. **Return to Main Menu** declines. Interrupted matches and the standalone Starter fight use the main-menu return.

## Windows host

1. Close the game. Back up any previous Spire Versus DLL and manifest and remove them from the game's `mods` directory.
2. Extract `SpireVersus.dll` and `SpireVersus.json` together into `mods`. Launch the game normally.
3. Open **Multiplayer → Spire Versus → Progressive Duel**. Choose **LAN / Direct IP** for Android or local Windows guests. Choose **Constructed** and select **Create Lobby**. Steam is the default on a fresh launch.
4. Keep the lobby open. Send the guest the address shown in the Versus match caption. If the laptop has several adapters, use the one on the same network as the phone. Windows Firewall may need to allow inbound UDP **33771** for the game on the private network.
5. If nobody can join, run `Get-NetUDPEndpoint -LocalPort 33771` while the character lobby is open. Look for `[Spire Versus] LAN listener active` or the bind error in the game log. A failed bind stays on the mode screen and shows a native error dialog.

A Windows guest installs the same build and opens **Multiplayer → Join**. For Steam, select the host from the normal friend list. For LAN, select **Direct IP** beside Refresh, enter the displayed host IPv4 address, and choose **Connect**. The copied address with port also works. The port is **33771**. The host's mode and settings arrive automatically.

## Android guest

1. In the launcher, select the **v0.114.0 public-beta** game payload and its full **v0.114.0** compatibility target. Keep the launcher's built-in local LAN multiplayer patch enabled in **Extra Settings → System**.
2. With the game closed, use the launcher's **Mods → Import Mod** and select the same ZIP. Enable Spire Versus in the launch profile that uses the v0.114.0 payload, and keep only one version installed. Neither device needs a separate LAN mod.
3. Connect the phone to the laptop's local network. In the game, choose **Multiplayer → Join** to open **Join LAN Game**. Enter the laptop's IPv4 address and port **33771**, then join. The host's mode and settings arrive automatically.
4. Confirm both screens show Progressive Duel, choose characters and ready up. Choose **Constructed** after embark to browse your character’s cards.

If the game reports a version or mod mismatch, check both payloads and enabled mods. For the first test, keep matching gameplay mods and leave the launcher's extra LAN compatibility mod names empty. A timeout before character selection usually warrants checking the host address, UDP port, and whether the Wi-Fi network allows devices to reach each other.

To remove Spire Versus, close the game and remove its files or disable it in the active Android profile.
