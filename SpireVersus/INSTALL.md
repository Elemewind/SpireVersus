# Install Spire Versus 0.4.3 UI and LAN experimental

Use Slay the Spire 2 **v0.114.0 (a7b9a9c0)** and the same Spire Versus ZIP on both devices. This LAN path uses the built-in join screen from [ModinMobileSTS/Sts2MobileLauncher](https://github.com/ModinMobileSTS/Sts2MobileLauncher).

## Windows host

1. Close the game. Back up any previous Spire Versus DLL and manifest and remove them from the game's `mods` directory.
2. Extract `SpireVersus.dll` and `SpireVersus.json` together into `mods`. Launch the game normally.
3. Open **Spire Versus** from the title screen. Select a mode and choose **LAN / Direct IP** under **Connection**, then select **Create Lobby**. **Steam** is selected on a fresh launch.
4. Keep the lobby open. Send the guest the address shown next to **Listening at**. If more than one address is shown, use the Windows adapter on the same network as the phone. Windows Firewall may need to allow inbound UDP **33771** for the game on the private network.
5. If nobody can join, run `Get-NetUDPEndpoint -LocalPort 33771` while the character lobby is open. Look for `[Spire Versus] LAN listener active` or the bind error in the game log. A failed bind stays on the mode screen and shows a native error dialog.

A Windows guest can install the same build, open **Spire Versus**, select **LAN / Direct IP**, enter the host's IPv4 address, and choose **Join by IP**. The port is **33771**.

## Android guest

1. In the launcher, select the **v0.114.0 public-beta** game payload and its full **v0.114.0** compatibility target. Keep the launcher's built-in local LAN multiplayer patch enabled in **Extra Settings → System**.
2. With the game closed, use the launcher's **Mods → Import Mod** and select the same ZIP. Enable Spire Versus in the launch profile that uses the v0.114.0 payload, and keep only one version installed. Neither device needs a separate LAN mod.
3. Connect the phone to the laptop's local network. In the game, choose **Multiplayer → Join** to open **Join LAN Game**. Enter the laptop's IPv4 address and port **33771**, then join.
4. Wait for both clients to show the mode is ready. Embark normally for races and checkpoint PvP. Progressive Duel opens each player's deck preparation after mode negotiation.

If the game reports a version or mod mismatch, check both payloads and enabled mods. For the first test, keep matching gameplay mods and leave the launcher's extra LAN compatibility mod names empty. A timeout before character selection usually warrants checking the host address, UDP port, and whether the Wi-Fi network allows devices to reach each other.

To remove Spire Versus, close the game and remove its files or disable it in the active Android profile.
