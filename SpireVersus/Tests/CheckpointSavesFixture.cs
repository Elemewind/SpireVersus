using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using SpireVersus.Save;

namespace SpireVersus.Tests
{
    public static class CheckpointSavesFixture
    {
        private const string Build = "fixture-build";
        private const byte Protocol = 11;

        private sealed class MemoryStorage : ICheckpointStorage
        {
            private readonly Dictionary<(Guid, int), byte[]> files = new();
            internal bool InterruptNextWrite { get; set; }
            public IEnumerable<Guid> Slots() => files.Keys.Select(key => key.Item1);
            public byte[] Read(Guid slot, int copy) =>
                files.TryGetValue((slot, copy), out var bytes) ? (byte[])bytes.Clone() : null;

            public void Write(Guid slot, int copy, byte[] contents)
            {
                int written = InterruptNextWrite ? contents.Length / 2 : contents.Length;
                files[(slot, copy)] = contents.AsSpan(0, written).ToArray();
                InterruptNextWrite = false;
            }

            internal void Corrupt(Guid slot, int copy)
            {
                if (files.TryGetValue((slot, copy), out var bytes)) bytes[^1] ^= 1;
            }

            internal void UnsupportedSchema(Guid slot)
            {
                var key = (slot, 0);
                var bytes = files[key];
                int revisionSize = sizeof(long);
                int digestSize = 32;
                int bodySize = bytes.Length - digestSize;
                var json = System.Text.Encoding.UTF8.GetString(bytes, revisionSize, bodySize - revisionSize);
                var payload = System.Text.Encoding.UTF8.GetBytes(json.Replace("\"Schema\":1", "\"Schema\":2"));
                payload.CopyTo(bytes.AsSpan(revisionSize));
                BinaryPrimitives.WriteInt64LittleEndian(bytes, 100);
                SHA256.HashData(bytes.AsSpan(0, bodySize), bytes.AsSpan(bodySize));
            }
        }

        public static void Run()
        {
            var hostStorage = new MemoryStorage();
            var guestStorage = new MemoryStorage();
            var host = new CheckpointJournal(hostStorage);
            var guest = new CheckpointJournal(guestStorage);
            var race = new SaveIdentity(Guid.NewGuid(), 1, 2, Build, Protocol);
            var duel = race with { Slot = Guid.NewGuid() };
            var hostFloor = new byte[] { 10, 69, 108 };
            var guestFloor = new byte[] { 22, 42 };
            var raceStart = new SavedProgress(SavedMatchMode.BlitzRace, "SHARED", new byte[] { 1 },
                SaveBoundary.Exploration, 0, null, null, null);
            var duelStart = new SavedProgress(SavedMatchMode.ProgressiveDuel, "SERIES", new byte[] { 2 },
                SaveBoundary.DuelStart, 0, 2, 2, new SavedDuel("DUEL-A", 1, new byte[] { 5, 8, 13 }));
            var racePair = Pair(race, 1, raceStart, hostFloor, guestFloor);
            var duelPair = Pair(duel, 1, duelStart, new byte[] { 3, 4 }, new byte[] { 7, 8, 9 });

            var raceHostReceipt = host.Prepare(racePair.Host);
            var raceGuestReceipt = guest.Prepare(racePair.Guest);
            Assert(raceHostReceipt.Seal == raceGuestReceipt.Seal, "different local run saves must share a seal");
            Reject<InvalidDataException>(() => host.Resolve(race.Slot, race.Guest, guest.Describe(race.Slot), Build, Protocol));
            Reject<InvalidDataException>(() => host.Commit(race.Slot, 42, raceGuestReceipt));
            Reject<InvalidDataException>(() => host.Commit(race.Slot, race.Guest,
                raceGuestReceipt with { Seal = raceGuestReceipt.Seal with { Digest = "BAD" } }));
            host.Commit(race.Slot, race.Guest, raceGuestReceipt);
            host.Commit(race.Slot, race.Guest, raceGuestReceipt);

            // Simulate a guest that closed after its prepare receipt was sent.
            host = new CheckpointJournal(hostStorage);
            guest = new CheckpointJournal(guestStorage);
            var hostOffer = host.Describe(race.Slot);
            var guestOffer = guest.Describe(race.Slot);
            var hostResumed = host.ConfirmResume(race.Slot, race.Guest, guestOffer, raceHostReceipt.Seal, Build, Protocol);
            var guestResumed = guest.ConfirmResume(race.Slot, race.Host, hostOffer, raceHostReceipt.Seal, Build, Protocol);
            Assert(hostResumed.NativeRun.SequenceEqual(hostFloor) && guestResumed.NativeRun.SequenceEqual(guestFloor),
                "restore must preserve asymmetric native runs and RNG bytes");
            Reject<InvalidDataException>(() => host.Resolve(race.Slot, race.Guest, guestOffer, "wrong", Protocol));
            Reject<InvalidDataException>(() => host.Resolve(race.Slot, race.Guest, guestOffer, Build, Protocol + 1));
            Reject<InvalidDataException>(() => host.ConfirmResume(race.Slot, race.Guest, guest.Describe(race.Slot),
                raceHostReceipt.Seal with { Generation = 2 }, Build, Protocol));

            var duelHostReceipt = host.Prepare(duelPair.Host);
            var duelGuestReceipt = guest.Prepare(duelPair.Guest);
            host.Commit(duel.Slot, duel.Guest, duelGuestReceipt);
            guest.Commit(duel.Slot, duel.Host, duelHostReceipt);
            Assert(host.Slots().Count == 2, "separate match slots");
            var restart = host.Resolve(duel.Slot, duel.Guest, guest.Describe(duel.Slot), Build, Protocol).Progress.Duel;
            Assert(restart.Seed == "DUEL-A" && restart.StarterSeat == 1 &&
                restart.InitialState.SequenceEqual(duelStart.Duel.InitialState), "preserve the original duel start payload");
            var reroll = duelStart with { Duel = duelStart.Duel with { Seed = "REROLL" } };
            Reject<InvalidDataException>(() => host.Prepare(Pair(duel, 2, reroll, duelPair.Host.NativeRun, duelPair.Guest.NativeRun).Host));
            Reject<InvalidDataException>(() => host.Prepare(Pair(duel, 2, duelStart, new byte[] { 13 }, duelPair.Guest.NativeRun).Host));

            var round = duelStart with { Boundary = SaveBoundary.BetweenRounds, CompletedRounds = 1, GuestLives = 1, Duel = null };
            var roundPair = Pair(duel, 2, round, duelPair.Host.NativeRun, duelPair.Guest.NativeRun);
            hostStorage.InterruptNextWrite = true;
            Reject<IOException>(() => host.Prepare(roundPair.Host));
            Assert(host.Describe(duel.Slot).Committed == duelHostReceipt.Seal &&
                host.Describe(duel.Slot).Prepared == null, "partial write cannot replace the committed copy");

            var roundHostReceipt = host.Prepare(roundPair.Host);
            var roundGuestReceipt = guest.Prepare(roundPair.Guest);
            // Both prepared without committing still leaves the prior generation resumable.
            Assert(host.Resolve(duel.Slot, duel.Guest, guest.Describe(duel.Slot), Build, Protocol).Generation == 1,
                "two prepare records cannot select an uncommitted generation");
            hostOffer = host.Describe(duel.Slot);
            guestOffer = guest.Describe(duel.Slot);
            host.ConfirmResume(duel.Slot, duel.Guest, guestOffer, duelHostReceipt.Seal, Build, Protocol);
            guest.ConfirmResume(duel.Slot, duel.Host, hostOffer, duelGuestReceipt.Seal, Build, Protocol);
            Assert(host.Describe(duel.Slot).Prepared == null && guest.Describe(duel.Slot).Prepared == null,
                "an agreed rollback releases the abandoned proposal on both peers");
            Assert(host.Prepare(roundPair.Host) == roundHostReceipt && guest.Prepare(roundPair.Guest) == roundGuestReceipt,
                "a replacement proposal may prepare the next generation");
            Reject<InvalidDataException>(() => host.Commit(duel.Slot, duel.Guest, duelGuestReceipt with
                { Seal = duelGuestReceipt.Seal with { Generation = 0 } }));
            host.Commit(duel.Slot, duel.Guest, roundGuestReceipt);
            guest.Commit(duel.Slot, duel.Host, roundHostReceipt);
            host.Commit(duel.Slot, duel.Guest, roundGuestReceipt);

            var afterRound = host.Resolve(duel.Slot, duel.Guest, guest.Describe(duel.Slot), Build, Protocol);
            Assert(afterRound.Progress.CompletedRounds == 1 && afterRound.Progress.GuestLives == 1, "settle a result once");
            var duplicateLoss = round with { GuestLives = 0, Boundary = SaveBoundary.Complete };
            Reject<InvalidDataException>(() => host.Prepare(Pair(duel, 3, duplicateLoss, Array.Empty<byte>(), Array.Empty<byte>()).Host));
            var end = duplicateLoss with { CompletedRounds = 2 };
            var endPair = Pair(duel, 3, end, Array.Empty<byte>(), Array.Empty<byte>());
            host.Prepare(endPair.Host);
            var endedGuest = guest.Prepare(endPair.Guest);
            host.Commit(duel.Slot, duel.Guest, endedGuest);
            Reject<InvalidDataException>(() => guest.Resolve(duel.Slot, duel.Host, host.Describe(duel.Slot), Build, Protocol));
            Reject<InvalidDataException>(() => host.Prepare(Pair(duel, 4, round, new byte[] { 1 }, new byte[] { 2 }).Host));

            Assert(host.Delete(race.Slot) && !host.Delete(race.Slot) && host.Describe(race.Slot) == null,
                "slot deletion hides prior generations");
            hostStorage.Corrupt(duel.Slot, 0);
            Assert(host.Describe(duel.Slot) != null, "recover an intact copy after corruption");
            hostStorage.Corrupt(duel.Slot, 1);
            Reject<InvalidDataException>(() => host.Describe(duel.Slot));
            Assert(host.Slots().SequenceEqual(new[] { duel.Slot }), "retain damaged slots in the listing");
            guestStorage.UnsupportedSchema(race.Slot);
            Reject<InvalidDataException>(() => guest.Describe(race.Slot));
            Console.WriteLine("Passed checkpoint slot integrity and recovery, distinct native run payloads, original duel restart data, exact peer receipts, version rejection and idempotent round commits.");
        }

        private static (MatchCheckpoint Host, MatchCheckpoint Guest) Pair(SaveIdentity id, uint generation,
            SavedProgress state, byte[] host, byte[] guest) =>
            (MatchCheckpoint.Create(id, generation, id.Host, state, host, MatchCheckpoint.Hash(guest)),
                MatchCheckpoint.Create(id, generation, id.Guest, state, guest, MatchCheckpoint.Hash(host)));

        private static void Assert(bool pass, string detail)
        {
            if (!pass) throw new InvalidOperationException(detail);
        }

        private static void Reject<T>(Action action) where T : Exception
        {
            try { action(); }
            catch (T) { return; }
            throw new InvalidOperationException($"Expected {typeof(T).Name}.");
        }
    }
}
