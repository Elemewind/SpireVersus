# Manual in-game transition test

Target: supplied STS2 v0.111.0. This build compiles; actual gameplay is not yet verified. Earlier 1,068 checks used real map generation with simulated run bookkeeping, not combat or rewards.

1. Close STS2. Back up your saves. Extract the experimental ZIP into the game's `mods` folder, producing `mods/ShatteredSpire/ShatteredSpire.dll` and `ShatteredSpire.json`. Do not keep a second copy of the mod installed.
2. Open PowerShell in the game's folder and run:

```powershell
$env:SHATTERED_SPIRE_EXPERIMENT = '1'
try { Start-Process -FilePath '.\SlayTheSpire2.exe' -WorkingDirectory $PWD -Wait }
finally { Remove-Item Env:SHATTERED_SPIRE_EXPERIMENT -ErrorAction SilentlyContinue }
```

3. Enable the mod if requested. Start a NEW ordinary SINGLE-PLAYER run. Do not select Continue, Daily or multiplayer. The opt-in patch sets the new run's shouldSave flag false, blocks saved single-player loading, and suppresses SaveManager.SaveRun for the entire experimental process. This is not a guarantee that every unrelated game preference/profile write is disabled.
4. Play vanilla Act I normally through Floor 6. Resolve the room and collect/skip all rewards. Open the map when the next-room nodes are selectable. Record floor, HP, gold, deck/relic inventory, and a screenshot of the physical map.
5. Open the developer console with the backtick key (apostrophe is also handled by this build's NDevConsole). Run `shardfields_probe status`, then `shardfields_probe enter`. If the console is unavailable or the command refuses the session, stop and report the message; do not bypass the guards.
6. Confirm the command reports The Shardfields, Act 1, floor 6. Compare branching paths with the screenshot. No room should start and no reward should appear merely from switching.
7. First run `shardfields_probe return` immediately. Confirm the original map is restored at Floor 6. Enter again, then close the console and select a connected next-row node. Confirm the room is Floor 7. Finish it and record each reward and inventory change exactly once.
8. Open the map and run `shardfields_probe return`. If accepted, verify the original topology, Floor 7, unchanged inventory on switching, and that only forward paths are selectable. Continue into Floor 8 and verify normal rewards. Attempts to revisit Floor 6/7 or another column on those rows must not enter a room.
9. Return after several rooms, including a coordinate absent from the original map. A temporary completed-floor anchor should expose forward paths without replaying a room. Continue through the vanilla Act I boss and its rewards into Act II. Confirm normal Act II travel works and shardfields_probe status reports inactive. Repeat once defeating the boss while still in the Shardfields.

10. After returning, `shardfields_probe end` clears probe state, but saving remains disabled until the process exits. Quit the game. Remove this experimental mod before resuming a saved run. No experimental save should be continued.

Record: game version/seed, mod-load errors, floor before/after each switch, first/second room types, reward/inventory changes, topology screenshots, refusal messages, and whether existing saves remained unchanged. Full milestone acceptance requires these actual in-game observations; simulation passes alone do not establish reward safety.
