# Startup and lobby testing

1. **Startup.** Start the game with the experimental build. Confirm the title screen loads, Multiplayer opens, and Versus appears alongside the original entries. If you have a console log, look for `[Spire Versus] Startup complete`. Capture the first exception if startup fails.
2. **Vanilla navigation.** Open Versus and back out to Multiplayer. Open vanilla Host and confirm its original labels, descriptions and enabled options. Start a normal Standard co-op lobby and confirm a guest can join through vanilla Join.
3. **Versus mode routing.** Open Multiplayer → Versus. Confirm the five modes appear once. Select and back out of each host lobby. Standard Race and Standard PvP should use the Standard character lobby, Blitz Race and Blitz PvP the Blitz character lobby, and Progressive Duel the Standard character lobby before deck preparation.
4. **Two-client startup.** Host Standard Race and have a guest use vanilla Join. Confirm both see Race ready, embark, and get separate runs with the same seed and an opponent progress HUD. Repeat the lobby join with Standard PvP and verify both see PvP ready. If practical, play through the first checkpoint and report whether both clients return to their original runs with pre-duel HP and inventory.
5. **Progressive Duel.** Host Progressive Duel and join from the second client. Confirm both reach deck preparation and can start the first duel.

Report the mode, whether the host or guest was affected, what each screen showed, and the first relevant error or log excerpt. Graphical and live multiplayer tests are pending.
