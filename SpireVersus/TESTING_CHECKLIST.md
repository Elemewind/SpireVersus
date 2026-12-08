# Native PvP gameplay test for 0.5.1

1. Install the same build on Windows and Android. Host **Progressive Duel → Constructed → LAN / Direct IP → Create Lobby**. Join the displayed IPv4 address on UDP 33771. Ready both players and choose Constructed on the guest.
2. Pick eight cards each. Include a basic attack, Block, a power, a card with a choice and a card outside your character's normal pool. Pick a relic. Confirm both players reach the native combat room and see their own hand.
3. Check immediate damage, Block, active player, energy, draw, discard, generated cards and powers on both devices. Try an extra turn and a reshuffle. Record card names and character combinations for any failures.
4. Finish a round. Confirm one life is lost, the next starter alternates and each player can add or upgrade a card. Look for the chosen reward in the next combat. Play to elimination and return to the menu. Repeat with Drafted and Randomized.
5. Try Standard PvP and Blitz PvP. Arrive at different times. Compare the acquired deck, upgrades, relics and potions at the checkpoint. Verify scaled duel HP, original PvE HP and inventory on return, next act entry and final rematches.
6. Disconnect one player during a round, then try a new match. Save both logs and the first exception if anything stalls. **Starter fight** isolates a single battle without deck selection or transitions.

## Existing mode regression checks

1. **Multiplayer navigation.** Verify the title menu has no separate Spire Versus entry. Open **Multiplayer** and confirm **Host**, **Join**, and **Spire Versus** appear once, centered in the native row. Check that Host and Join still behave normally.
2. **Mode cards and configuration.** Check the five illustrated cards appear in order at fullscreen and the window size from the earlier screenshots. There should be no settings on the card screen. Open each card, check its illustration and readable rules, then use Back. Test mouse and keyboard or controller focus. Check that only duel modes offer Duel HP, and only Progressive Duel offers deck preparation. The configuration screen should contain no guest IP fields.
3. **LAN listener and lobby.** Select **LAN / Direct IP**, go Back to the cards, and choose Blitz Race. Confirm the connection selection carried over and select **Create Lobby**. Verify there is only a small text caption, with the join address and no Steam Invite button. Check that the native artwork, header, roster and ready controls are unchanged. Confirm `Get-NetUDPEndpoint -LocalPort 33771` reports the socket, then back out and check it closes. A busy port should show an error and stay on configuration.
4. **Windows to Android.** Use **Create Lobby** for a race. Check player count, same-seed embark, and progress on both HUDs. Verify Standard and Blitz both avoid the disposed lobby exception.
5. **Progressive Duel.** Choose a starting preparation in the host's setup screen. Confirm it applies to the host while the guest gets their own preparation choice.
6. **Guest routes.** For a Steam lobby, check that the native Invite control and the guest's friend list still work. For Windows LAN, guest joins from **Multiplayer → Join → Join by IP**. Android guests use the launcher's standard Join flow. Confirm neither guest has to choose the host's mode.

Report the mode, whether the host or guest was affected, what each screen showed, and the first relevant error or log excerpt. Graphical and live multiplayer tests are pending.
