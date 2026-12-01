# Startup and lobby testing

1. **Title and navigation.** Verify there is one **Spire Versus** button beneath Multiplayer. Open it, Back out, and reopen twice. Check vanilla Host and Join still present their original UI. Try mouse and controller or keyboard focus.
2. **Modes and settings.** Select all five modes and check the title, description, and selection highlight. Duel HP appears only in duel modes. Only Progressive Duel shows deck preparation. Check at fullscreen and a smaller window.
3. **LAN listener.** Select **LAN / Direct IP**, switch mode, go Back, and reopen Spire Versus. Confirm LAN is still selected. Choose Standard Race and select **Create Lobby**. Confirm the native character lobby shows its listening address and that `Get-NetUDPEndpoint -LocalPort 33771` reports the socket. Back out and check that it closes. Try Blitz to check the alternate native lobby. If the port is already occupied, expect a visible error and no Steam lobby.
4. **Windows to Android.** Follow `INSTALL.md` with the same ZIP on both devices. Join using the displayed address. Check player count, **Race ready**, same-seed embark, and progress on both HUDs. If practical, repeat with Standard PvP through one checkpoint and check the original run HP and inventory upon return.
5. **Progressive Duel.** Choose a starting preparation in the host's setup screen. Confirm it applies to the host while the guest gets their own preparation choice.
6. **Steam and Windows Direct IP.** Switch back to Steam and check a normal Versus Steam lobby. For a Windows LAN guest, test **Join by IP** with a second client and confirm the native join flow opens.

Report the mode, whether the host or guest was affected, what each screen showed, and the first relevant error or log excerpt. Graphical and live multiplayer tests are pending.
