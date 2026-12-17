using System;
using System.Collections.Generic;
using System.Reflection;
using MegaCrit.Sts2.Core.Entities.Rngs;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;
using MegaCrit.Sts2.Core.Saves.Runs;
using SpireVersus.Integration;
using SpireVersus.Save;

internal static class RunSnapshotChecks
{
    internal static void Verify()
    {
        var type = typeof(RaceController).Assembly.GetType("SpireVersus.Integration.NativeRunSnapshot", true);
        const BindingFlags flags = BindingFlags.NonPublic | BindingFlags.Static;
        var encode = type.GetMethod("Encode", flags);
        var decode = type.GetMethod("Decode", flags);
        const int schema = 1;
        const string seed = "SAMESEED";
        var saves = new[] { NativeFixture(0, 2, 37), NativeFixture(1, 6, 81) };
        var identity = new SaveIdentity(Guid.NewGuid(), 11, 22, "fixture", SpireVersus.Network.ProgressMessage.CurrentProtocol);
        var progress = new SavedProgress(SavedMatchMode.StandardRace, seed, new byte[] { 1 },
            SaveBoundary.Exploration, 0, null, null, null);
        var pages = new[] { new Dictionary<string, byte[]>(), new Dictionary<string, byte[]>() };
        CheckpointJournal Open(int index)
        {
            var files = pages[index];
            return new CheckpointJournal(new CheckpointStorage(() => files.Keys,
                key => files.GetValueOrDefault(key), (key, bytes) => { files[key] = bytes; return true; }));
        }
        var payloads = Array.ConvertAll(saves, run => (byte[])encode.Invoke(null, new object[] { run }));
        var receipts = new SaveReceipt[2];
        for (int i = 0; i < 2; i++)
            receipts[i] = Open(i).Prepare(MatchCheckpoint.Create(identity, 1, i == 0 ? 11UL : 22UL,
                progress, payloads[i], MatchCheckpoint.Hash(payloads[1-i])));
        for (int i = 0; i < 2; i++)
            Open(i).Commit(identity.Slot, receipts[1-i].Seat, receipts[1-i]);

        for (int i = 0; i < saves.Length; i++)
        {
            var original = saves[i];
            var reopened = Open(i);
            pages[i]["match-settings.json"] = Array.Empty<byte>();
            if (reopened.Slots().Count != 1 || reopened.Slots()[0] != identity.Slot)
                throw new Exception("Checkpoint page listing failed.");
            var payload = reopened.Resolve(identity.Slot, receipts[1-i].Seat,
                Open(1-i).Describe(identity.Slot), identity.GameBuild, identity.Protocol).NativeRun;
            var loaded = (SerializableRun)decode.Invoke(null, new object[] { payload, schema, GameMode.Standard, seed, 3, 1UL });
            if (loaded.CurrentActIndex != original.CurrentActIndex ||
                loaded.VisitedMapCoords.Count != original.VisitedMapCoords.Count ||
                loaded.VisitedMapCoords[^1] != original.VisitedMapCoords[^1] ||
                loaded.RunTime != original.RunTime || loaded.Players[0].Gold != original.Players[0].Gold ||
                loaded.Players[0].CurrentHp != original.Players[0].CurrentHp ||
                loaded.SerializableRng.Rngs[RunRngType.Shuffle].counter != original.SerializableRng.Rngs[RunRngType.Shuffle].counter ||
                loaded.SerializableRng.Rngs[RunRngType.Shuffle].state3 != original.SerializableRng.Rngs[RunRngType.Shuffle].state3)
                throw new Exception("Native serialization changed the independent seat snapshot.");

            try
            {
                decode.Invoke(null, new object[] { payload, schema, GameMode.Standard, "OTHERSEED", 3, 1UL });
                throw new Exception("Native snapshot accepted a different negotiated seed.");
            }
            catch (TargetInvocationException error) when (error.InnerException is InvalidOperationException) { }
        }
        Console.WriteLine("Passed native solo-run serialization for different act, map, HP, gold and RNG state on the same seed.");

    }

    internal static SerializableRun NativeFixture(int act, int floor, int counter)
    {
            const int schema = 1;
            const string seed = "SAMESEED";
            var visited = new List<MapCoord>();
            for (int row = 0; row <= floor; row++) visited.Add(new MapCoord(1, row));
            return new SerializableRun
            {
                SchemaVersion = schema,
                GameMode = GameMode.Standard,
                Ascension = 3,
                CurrentActIndex = act,
                Acts = new() { new() { Id = new ModelId("ACT", "OVERGROWTH") },
                    new() { Id = new ModelId("ACT", "HIVE") } },
                RunTime = 300 * (act + 1),
                Players = new() { new() { NetId = 1, CharacterId = new ModelId("CHARACTER", "IRONCLAD"),
                    CurrentHp = 45 - act, MaxHp = 80, Gold = 124 + act } },
                VisitedMapCoords = visited,
                SerializableRng = new SerializableRunRngSet
                {
                    Seed = seed,
                    Rngs = new() { [RunRngType.Shuffle] = new SerializableRng
                        { counter = counter, state0 = 123, state1 = 1234, state2 = 12345, state3 = (ulong)(54321 + act) } }
                }
            };
    }
}
