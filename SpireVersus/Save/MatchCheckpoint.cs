using System;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;

namespace SpireVersus.Save
{
    internal enum SavedMatchMode { StandardRace, BlitzRace, StandardPvp, BlitzPvp, ProgressiveDuel, StarterFight }
    internal enum SaveBoundary { Exploration, Preparation, DuelStart, BetweenRounds, Complete }

    internal sealed record SaveIdentity(Guid Slot, ulong Host, ulong Guest, string GameBuild, byte Protocol)
    {
        internal void Validate()
        {
            if (Slot == Guid.Empty || Host == Guest || string.IsNullOrWhiteSpace(GameBuild) || Protocol == 0)
                throw new InvalidDataException("Invalid match save identity.");
        }

        internal ulong OtherSeat(ulong seat) => seat == Host ? Guest : seat == Guest ? Host
            : throw new InvalidDataException("Save belongs to different participants.");
    }

    internal sealed record SavedDuel(string Seed, int StarterSeat, byte[] InitialState);

    // Only settled native state or the original duel setup enters a checkpoint.
    // The native adapter owns the private run and deterministic duel setup formats.
    internal sealed record SavedProgress(SavedMatchMode Mode, string Seed, byte[] Rules,
        SaveBoundary Boundary, int CompletedRounds, int? HostLives, int? GuestLives, SavedDuel Duel)
    {
        internal void Validate()
        {
            bool race = Mode is SavedMatchMode.StandardRace or SavedMatchMode.BlitzRace;
            bool series = !race && Mode != SavedMatchMode.StarterFight;
            if (!Enum.IsDefined(Mode) || !Enum.IsDefined(Boundary) || string.IsNullOrWhiteSpace(Seed) ||
                Rules is not { Length: > 0 } || CompletedRounds < 0 ||
                (race && (CompletedRounds != 0 || Boundary is SaveBoundary.DuelStart or SaveBoundary.BetweenRounds)) ||
                (Boundary == SaveBoundary.Preparation &&
                    (Mode != SavedMatchMode.ProgressiveDuel || CompletedRounds != 0)) ||
                (Boundary == SaveBoundary.DuelStart) != (Duel != null) ||
                (Duel != null && (string.IsNullOrWhiteSpace(Duel.Seed) || Duel.StarterSeat is < 0 or > 1 ||
                    Duel.InitialState is not { Length: > 0 })) ||
                (series && (HostLives is null or < 0 || GuestLives is null or < 0 ||
                    (Boundary != SaveBoundary.Complete && (HostLives == 0 || GuestLives == 0)))) ||
                (!series && (HostLives.HasValue || GuestLives.HasValue)))
                throw new InvalidDataException("Invalid match checkpoint state.");
        }

        internal void Follow(SavedProgress previous)
        {
            if (previous.Boundary == SaveBoundary.Complete || Mode != previous.Mode || Seed != previous.Seed ||
                !Rules.AsSpan().SequenceEqual(previous.Rules) || CompletedRounds < previous.CompletedRounds ||
                (long)CompletedRounds > (long)previous.CompletedRounds + 1)
                throw new InvalidDataException("Incompatible checkpoint progression.");
            if (previous.Duel != null && CompletedRounds == previous.CompletedRounds && Boundary != SaveBoundary.Complete &&
                (Duel == null || Duel.Seed != previous.Duel.Seed || Duel.StarterSeat != previous.Duel.StarterSeat ||
                    !Duel.InitialState.AsSpan().SequenceEqual(previous.Duel.InitialState)))
                throw new InvalidDataException("An unfinished duel must retain its original starting checkpoint.");
            if (!HostLives.HasValue) return;

            int hostLoss = previous.HostLives.Value - HostLives.Value;
            int guestLoss = previous.GuestLives.Value - GuestLives.Value;
            if (hostLoss is < 0 or > 1 || guestLoss is < 0 or > 1 ||
                hostLoss + guestLoss != CompletedRounds - previous.CompletedRounds)
                throw new InvalidDataException("Checkpoint would duplicate or reverse a life deduction.");
        }
    }

    internal sealed record SaveSeal(uint Generation, string Digest, bool Complete);
    internal sealed record SaveReceipt(ulong Seat, SaveSeal Seal);

    internal sealed record MatchCheckpoint(SaveIdentity Identity, uint Generation, ulong Seat,
        SavedProgress Progress, byte[] NativeRun, string HostRunHash, string GuestRunHash)
    {
        internal static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes));

        internal static MatchCheckpoint Create(SaveIdentity identity, uint generation, ulong seat,
            SavedProgress progress, byte[] nativeRun, string peerRunHash)
        {
            string hash = Hash(nativeRun);
            var checkpoint = new MatchCheckpoint(identity, generation, seat, progress, nativeRun,
                seat == identity.Host ? hash : peerRunHash, seat == identity.Guest ? hash : peerRunHash);
            checkpoint.Validate();
            return checkpoint;
        }

        internal void Validate()
        {
            if (Identity == null || Progress == null || Generation == 0 || !IsHash(HostRunHash) ||
                !IsHash(GuestRunHash) || NativeRun == null ||
                (NativeRun.Length == 0 && Progress.Boundary != SaveBoundary.Complete))
                throw new InvalidDataException("Incomplete checkpoint.");
            Identity.Validate();
            Progress.Validate();
            Identity.OtherSeat(Seat);
            string expected = Seat == Identity.Host ? HostRunHash : GuestRunHash;
            if (!string.Equals(expected, Hash(NativeRun), StringComparison.Ordinal))
                throw new InvalidDataException("Native snapshot integrity check failed.");
        }

        internal SaveSeal Seal()
        {
            // Both seats hash the same metadata and the two hashes, never each other's
            // private native run bytes. Transport and integration authenticate Seat.
            var descriptor = new { Identity, Generation, Progress, HostRunHash, GuestRunHash };
            return new SaveSeal(Generation, Hash(JsonSerializer.SerializeToUtf8Bytes(descriptor)),
                Progress.Boundary == SaveBoundary.Complete);
        }

        private static bool IsHash(string value)
        {
            if (value?.Length != 64) return false;
            foreach (char digit in value)
                if (digit is not (>= '0' and <= '9' or >= 'A' and <= 'F')) return false;
            return true;
        }
    }
}
