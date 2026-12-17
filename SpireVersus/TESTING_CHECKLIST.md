# Native PvP gameplay test for 1.0.0

Use v0.115.0 (5b7e59a8) on both machines. Repeat over Steam and Windows LAN. Only try Android if the launcher explicitly supports this build.

1. Launch with the mod enabled. Check all six portraits on the mode tiles and setup screens. Blitz PvP uses Sword Boomerang. Verify the mod loads, then check an unrelated solo and co-op run for unchanged menus, saves, targeting and turns.
2. In both Race and checkpoint PvP, check that Shared seed stays on one line above a compact input at 1366x768 and at narrow widths. Then compare the actual seed on both peers, including blank input and a custom seed. Copy the displayed value. Try both rematch settings and keep shared Ascension unchanged.
3. Save and rename presets, restart the game, reload them and verify mode isolation. Try both starter rules and limits off, 1 and 50. At 1, test a bonus turn, lethal damage and two survivors. Expect one result and no continued play after a draw.
4. Try deck sizes 4, 8 and 16 across all preparation methods and each reward policy. Check upgrade-only with no eligible card. Verify controller focus, mouse and touch at narrow widths.
5. Check Fool, Necrobinder, Melodies, Aim, summons, Doom, lethal Poison, reflected lethal damage, shop and event choices, end-turn choices, previews and VFX on both screens. Keep audio low for the Poison regression.
6. Disconnect each peer during exploration and duels. Check cleanup, cursor recovery and a new lobby. Rehost the most recent paired checkpoint.

## Paired recovery and race objectives

- Use disposable test profiles. Compare the original vanilla save slots before and after. Test two unfinished slots, cancel deletion, confirm deletion, then check that the other slot still loads.
- On Steam and Windows LAN, alternate which player selects Save & Quit. Restart both applications and rehost through Load a Match from Save. Rejoin with the original guest. Repeat twice in each mode. Check that a different guest, missing local pages or a different protocol cannot embark.
- Save on different floors, in a shop, in an event, during rewards and at a checkpoint while the other player climbs. Compare each private deck, upgrades, relics, potions, HP, gold, Ascension, map history and next RNG-dependent choice with its checkpoint.
- Save during each Progressive preparation method, after a reward and during a final series. Reload an active duel after using a card and potion. Confirm Turn 1, original builds, starter, opening order and lives. Resolve the round once. Confirm completed matches disappear.
- Disconnect either peer during an autosave. Reopen the last consistent pair. Check that an interrupted result preserves recovery and a rematch uses a fresh slot.
- In both race variants try all four objectives. Check sprint reachability, simultaneous defeats, two Survival finishers, a timed tie and an early finish. Quit and restore a timed race. Confirm the host clock resumes and a missing peer never grants an automatic cutoff win.

## Combat and shared preparation

1. Test once with each player hosting. Gain one stack of Intangible, end turn and have the opponent deal damage. Verify that damage is capped during the opponent’s attack window and the stack expires after that player ends turn. Repeat with multiple stacks and an extra turn. Compare amounts and HP on both peers.
2. Test permanent Thorns and temporary Thorns separately. Confirm permanent Thorns survive both turns, temporary Thorns survive the owner’s end turn and expire after the rival’s turn, and each eligible attack triggers the native reaction once. Include a blocked hit and a non-attack source of damage.
3. Apply Weak, Vulnerable and Frail and compare expiration on both peers. Also check temporary Strength and Dexterity, Block, Poison, Artifact and a relic-triggered effect. Record power counts before and after each turn.
4. Play Go for the Eyes repeatedly as host and guest, including a lethal hit. Confirm one attack per play, Weak on a surviving opposing player and no leftover card preview on either screen. In PvE, verify the card still distinguishes an attacking intent from a non-attacking intent.
5. Host Progressive Duel in Drafted, then Randomized, then Constructed. Check that both lobbies show the selected method and the guest never gets a method picker. Compare eight-card decks, starting relic handling and character pools without expecting identical decks. Check that a fresh profile defaults to Drafted.
6. Finish consecutive rounds and try a rematch. Disconnect during a duel and during preparation. After returning to the menu, launch vanilla single-player and co-op, Standard Race, and Blitz Race. Check that PvE power expiration, card effects and enemy behavior retain their native timing. Repeat one Standard or Blitz PvP checkpoint through the return to PvE.

## Configuration and navigation

1. Open all five modes at 1920×1080. Check the illustration, description, settings alignment, and visibility of Back and New Match. Compare races, checkpoint PvP and Progressive Duel.
2. Repeat at 1280×720, at ultrawide, and on Android. Resize with a configuration open, then with modifiers or presets expanded. Check that labels remain readable, focused controls scroll into view, and the footer remains reachable.
3. Use mouse, touch and controller to move in both directions through HP, lives, timer and energy values. Check both ends of each range. Toggle checkpoints and confirm the last selected act cannot be removed. Check whether the last-act hint updates.
4. Select a transport, choose a preparation method, expand optional modifiers, and save a preset. Switch modes and reopen the original. Load, rename and delete a preset, then reset to defaults. Confirm the host lobby receives the displayed values.
5. Create and leave both a Steam and LAN lobby. Open the same screen a second time and check focus and duplicate controls. Recheck Windows Direct IP, Progressive Duel preparation, the compact HUD, match details and results.

## Release acceptance on two devices

1. On Steam, then Windows-to-Android LAN, host one life with only Act 3 selected. Verify native progression through Acts 1 and 2, the same rules on both devices, and the correct winner after one decisive duel. Repeat with five lives and Acts 1 and 2 selected. At Act 2 the final series should continue until elimination, with scores and character names matching both perspectives.
2. Check remote cursors in the lobby, independent exploration, preparation, active duel, and resumed map. Keep the pointer stationary during one transition. Check for ghost cursors after a second match and confirm normal cursors in vanilla co-op.
3. Try each modifier separately, then together. Use a timed turn with a mandatory card choice still open at expiry. Confirm both peers display the same active seat, the choice can finish, and exactly one end-turn action resolves. Test extra energy on consecutive and bonus turns, manual potions and Fairy in a Bottle inside and outside PvP.
4. Win, lose and draw. Accept rematch in either order and simultaneously. Change both characters, check fresh decks, scores and lives, and play a second rematch. Repeat with one player declining or disconnecting during the vote and during lobby handoff. Starter fight and interrupted matches should offer menu return only.
5. Save two named configurations, overwrite, rename and delete one. Switch modes, restart the game and reload the other. Confirm settings remain editable, the negotiated preparation method applies to both players, and a fresh installation starts on Steam.
6. Repeat the original Windows Direct IP failure/retry and Android connection checks below. Test basic gameplay and the mod UI at phone resolution.

## Stability retest

- Play through two checkpoint transitions on Steam and LAN. Hover a creature as the duel ends, then resume progression. Check both logs for local-player lookup errors and late map drawing messages. Repeat with both host and guest turns.
- Leave the other player in preparation for over 90 seconds and then finish normally. Disconnect during preparation and during result confirmation. Confirm each peer can leave the match and start another one.
- Select preparation and round rewards with mouse, controller and touchscreen. Check initial focus, cancel/back behavior and the log for focus warnings.
- Attempt a manual potion on both turns, including a targeted potion. Exercise a repeatable zero-cost combination, voluntarily end turn, and confirm the other player can act with matching HP, Block and hand state. Check lethal Poison with the audio precaution below.
- Complete and abandon consecutive matches, then enter vanilla single-player and multiplayer. Confirm normal map drawing, input, HUD and menu behavior.

## 0.5.4 priority checks

1. On Windows, open **Multiplayer → Join → Direct IP**. Submit a malformed address and dismiss the native error dialog. Reopen and cancel. Try an unreachable valid LAN address and wait for the native failure or timeout. Then connect to a real LAN host using its copied IPv4 endpoint. Check that Steam Refresh and friend joining still work.
2. Play a race and a Progressive Duel. Check both seats for localized character names, correct winner highlighting, race status and floors or rounds won and lives, and the locally observed match time. Test a disconnect during preparation. Use **Return to Main Menu** and start another match.
3. Compare Drafted, Constructed, Randomized and between-round rewards on both peers. Cards marked multiplayer-only must stay out of every preparation and reward pool. Check that ordinary cards and the final enemy-targeting offer still work.
4. Join from Android using the launcher's existing LAN screen. Check HUD and results at mobile scale, including touch on the return button.

## GUI refinement

1. Open **Multiplayer → Spire Versus**. Check the map painting on the entry and the tower, lightning stairs, crossed blades, lightning blades and forge in mode order. Confirm each configuration page uses its mode’s painting.
2. On Windows open **Multiplayer → Join → Direct IP**. Check invalid addresses, a pasted address with port 33771, Enter, Cancel, a failed connection, a successful connection and a second attempt. Confirm the Steam list and Refresh still work. Use the launcher's built-in join screen on Android.
3. During both race modes, check the top-right opponent portrait, health, activity, act and floor. In checkpoint modes, verify lives appear and the HUD leaves the native combat health bars clear. In Progressive Duel, check preparation, opponent readiness, turn state and lives. Confirm the details toggle starts collapsed and the LAN address copies correctly. Use a small window and a touchscreen.
4. Finish duels and a race, then disconnect during preparation and during combat. Verify that notices appear once, an interrupted match shows one dialog, and **Return to Main Menu** returns to the native menu. Start a second match.
5. Test deck preparation, starting relic selection and round upgrades with just Spire Versus and required launcher components. Compare with optional mods enabled only after the clean run. The existing desktop playtest log shows repeated exceptions in TheFoolQOL’s card and power UI hooks.

> **Audio warning.** Both devices reportedly produced extremely loud repeating audio around a Poison death. The laptop lagged and crashed while the phone kept running. The cause is unknown. Mute system audio on both devices before investigating. Avoid headphones.

## Character pools

1. Choose Silent on one device and Ironclad on the other. In Drafted, verify each player sees three cards from their own pool on every pick, including the eighth, and takes exactly one.
2. Repeat in Constructed and Randomized. Check the catalog and generated decks for other characters' cards or colorless cards. Swap characters between devices and repeat.
3. After a round where both players survive, check that each player's three add-card choices come from their own pool, including the winner's. Verify the upgrade option still works when available.

## General gameplay

1. Install the same build on Windows and Android. Host **Progressive Duel** with **Constructed** deck preparation and **LAN / Direct IP**. Join the displayed IPv4 address on UDP 33771. Ready both players and confirm both enter Constructed preparation.
2. Pick eight cards each. Include a basic attack, Block, a power, a card with a choice and a card that generates another card. Pick a relic. Confirm both players reach the native combat room and see their own hand.
3. Check immediate damage, Block, active player, energy, draw, discard, generated cards and powers on both devices. Try an extra turn and a reshuffle. Record card names and character combinations for any failures.
4. Finish a round. Confirm one life is lost, the next starter alternates and each player can add or upgrade a card. Look for the chosen reward in the next combat. Play to elimination and return to the menu. Repeat with Drafted and Randomized.
5. Try Standard PvP and Blitz PvP. Arrive at different times. Compare the acquired deck, upgrades, relics and potions at the checkpoint. Verify scaled duel HP, original PvE HP and inventory on return, next act entry and final rematches.
6. Disconnect one player during a round, then try a new match. Save both logs and the first exception if anything stalls. **Starter fight** isolates a single battle without deck selection or transitions.

## Audio loop and crash retest

1. Review existing logs first. If a controlled retest is needed, mute both devices and use the reported scenario of Player 2 (the Silent) applying Poison that kills Player 1 on a tick. Record the mode, host device, card, Poison stacks, remaining HP and active player.
2. Check whether both peers resolve the death once, agree on the result and reach the next round or match end. Check the Windows log for a sustained sequence of enemy turn start/end checksums after death. Record any freeze or crash on either device. Save both logs before restarting.
3. Compare with a nonlethal Poison tick and a direct-damage kill. Record how many runs crash out of the attempts for each scenario. Keep audio muted. A muted run alone cannot verify an audio fix.

## UI and skin compatibility

Check the top-right HUD on both devices during a turn change, a bonus turn, round end and a checkpoint return. Verify opposite turn labels, numeric lives, readable text and taps passing through the panel. Include Starter fight. Record any unclear or overlapping controls with a screenshot and window size. For a custom skin, record its name and version. Compare both players' views with the default skin and check facing direction during idle and attack animations.

## Existing mode regression checks

1. **Multiplayer navigation.** Verify the title menu has no separate Spire Versus entry. Open **Multiplayer** and confirm **Host**, **Join**, and **Spire Versus** appear once, centered in the native row. Check that Host and Join still behave normally.
2. **Mode cards and configuration.** Check the five illustrated cards appear in order at fullscreen and the window size from the earlier screenshots. There should be no settings on the card screen. Open each card, check its illustration and readable rules, then use Back. Test mouse and keyboard or controller focus. Check that only duel modes offer Duel HP, and only Progressive Duel offers deck preparation. The configuration screen should contain no guest IP fields.
3. **LAN listener and lobby.** Select **LAN / Direct IP**, go Back to the cards, and choose Blitz Race. Confirm the connection selection carried over and select **New Match**. Verify there is only a small text caption, with the join address and no Steam Invite button. Check that the native artwork, header, roster and ready controls are unchanged. Confirm `Get-NetUDPEndpoint -LocalPort 33771` reports the socket, then back out and check it closes. A busy port should show an error and stay on configuration.
4. **Windows to Android.** Use **New Match** for a race. Check player count, same-seed embark, and progress on both HUDs. Verify Standard and Blitz both avoid the disposed lobby exception.
5. **Progressive Duel.** Choose a starting method in the host’s setup screen. Verify both lobbies show it and both players enter that method after readying up.
6. **Guest routes.** For a Steam lobby, check that the native Invite control and the guest's friend list still work. For Windows LAN, guest joins from **Multiplayer → Join → Direct IP**. Android guests use the launcher's standard Join flow. Confirm neither guest has to choose the host's mode.

Report the mode, whether the host or guest was affected, what each screen showed, and the first relevant error or log excerpt. Graphical and live multiplayer tests are pending.
