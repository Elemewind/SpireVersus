# Install Spire Versus 0.4.1 startup experimental

Use Slay the Spire 2 **v0.114.0 (a7b9a9c0)** on Windows x64. For multiplayer, install this same build on both clients.

1. Close the game. Back up and remove any previous Spire Versus DLL and manifest from the game's `mods` directory so the game sees only one version.
2. Extract `SpireVersus.dll` and `SpireVersus.json` together into the game's `mods` directory. Use the game's existing mod loading setup.
3. Launch the game. Follow `TESTING_CHECKLIST.md` and capture the first startup or lobby error if you hit one.

To uninstall, close the game and remove the two files. Restore your backup if you want to return to the earlier build.
