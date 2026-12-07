# Native duel gameplay test

1. Install 0.5.0 on both devices. Host through **Progressive Duel → LAN / Direct IP → Host native duel**. Join from Android as usual. Confirm the native duel caption on both screens. For the first test, use two Ironclads at ascension 0.
2. Ready both players. Verify a native combat room opens directly with two character models, visible health bars, native hands and no monster. Each device should show its own character on the left and the opponent on the right.
3. Play Strike against the opponent. Confirm animation, immediate damage, energy spend and discard on both devices. Check that self-targeting and inactive-player plays fail. Play Defend and end the turn. Verify the next attack consumes Block before HP.
4. Alternate at least four turns. Compare HP, Block, powers, active player and card movements after each action. Let the deck reshuffle. Repeat with different characters after the first match.
5. Finish by lethal damage. Confirm complementary results, no PvE rewards, clean return to menu and a second successful launch. In another match disconnect the guest and check the host exits cleanly. Test ordinary co-op afterward.
6. On failure record both screens, who acted, card name and turn. Save the Windows Godot log before it rotates, including the first exception and the latest **[Spire Versus] Native** lines. Share the Android log if available.

## Existing mode regression checks

1. **Multiplayer navigation.** Verify the title menu has no separate Spire Versus entry. Open **Multiplayer** and confirm **Host**, **Join**, and **Spire Versus** appear once, centered in the native row. Check that Host and Join still behave normally.
2. **Mode cards and configuration.** Check the five illustrated cards appear in order at fullscreen and the window size from the earlier screenshots. There should be no settings on the card screen. Open each card, check its illustration and readable rules, then use Back. Test mouse and keyboard or controller focus. Check that only duel modes offer Duel HP, and only Progressive Duel offers deck preparation. The configuration screen should contain no guest IP fields.
3. **LAN listener and lobby.** Select **LAN / Direct IP**, go Back to the cards, and choose Blitz Race. Confirm the connection selection carried over and select **Create Lobby**. Verify there is only a small text caption, with the join address and no Steam Invite button. Check that the native artwork, header, roster and ready controls are unchanged. Confirm `Get-NetUDPEndpoint -LocalPort 33771` reports the socket, then back out and check it closes. A busy port should show an error and stay on configuration.
4. **Windows to Android.** Use **Create Lobby** for a race. Check player count, same-seed embark, and progress on both HUDs. Verify Standard and Blitz both avoid the disposed lobby exception. Checkpoint PvP still uses the earlier combat implementation.
5. **Progressive Duel.** Choose a starting preparation in the host's setup screen. Confirm it applies to the host while the guest gets their own preparation choice.
6. **Guest routes.** For a Steam lobby, check that the native Invite control and the guest's friend list still work. For Windows LAN, guest joins from **Multiplayer → Join → Join by IP**. Android guests use the launcher's standard Join flow. Confirm neither guest has to choose the host's mode.

Report the mode, whether the host or guest was affected, what each screen showed, and the first relevant error or log excerpt. Graphical and live multiplayer tests are pending.
