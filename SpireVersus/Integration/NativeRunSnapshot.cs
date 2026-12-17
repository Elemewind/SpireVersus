using System;
using System.Text.Json;
using MegaCrit.Sts2.Core.Multiplayer;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace SpireVersus.Integration
{
    // A private seat payload for a paired checkpoint. This adapter never writes the game's run-save slot.
    internal static class NativeRunSnapshot
    {
        internal static byte[] CaptureSoloMap(RunManager manager, RunState expected)
        {
            if (expected == null || !ReferenceEquals(manager.DebugOnlyGetState(), expected) ||
                manager.ShouldSave || manager.IsCleaningUp || manager.IsChangingRooms ||
                manager.NetService is not NetSingleplayerGameService || expected.IsGameOver ||
                expected.Players.Count != 1 || expected.CurrentRoom is not MapRoom)
                throw new InvalidOperationException("A settled Versus solo map is required to capture the run.");

            // Native serialization retains each player's own map history, counters and RNG streams.
            return Encode(manager.ToSave(null));
        }

        internal static byte[] Encode(SerializableRun save) =>
            JsonSerializer.SerializeToUtf8Bytes(save, JsonSerializationUtility.Options);

        internal static SerializableRun Decode(byte[] payload, int schema, GameMode mode, string seed,
            int ascension, ulong soloId)
        {
            var save = JsonSerializer.Deserialize<SerializableRun>(payload, JsonSerializationUtility.Options);
            if (save == null || save.SchemaVersion != schema || save.GameMode != mode ||
                mode is not (GameMode.Standard or GameMode.Blitz) || save.IsCustomGame ||
                save.Players is not { Count: 1 } || save.Players[0]?.NetId != soloId ||
                save.Ascension != ascension || save.RunTime < 0 || save.WinTime > 0 ||
                save.Acts == null || save.CurrentActIndex < 0 || save.CurrentActIndex >= save.Acts.Count ||
                save.SerializableRng?.Rngs == null || !string.Equals(save.SerializableRng.Seed, seed, StringComparison.Ordinal) ||
                string.IsNullOrWhiteSpace(seed))
                throw new InvalidOperationException("The run snapshot does not match the negotiated Versus checkpoint.");

            return save;
        }
    }
}
