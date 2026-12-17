using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;

namespace SpireVersus.Save
{
    // Each slot uses two names within mod-owned storage. Replacing one name can
    // fail partway through; the journal never overwrites its current valid copy.
    internal interface ICheckpointStorage
    {
        IEnumerable<Guid> Slots();
        byte[] Read(Guid slot, int copy);
        void Write(Guid slot, int copy, byte[] contents);
    }

    internal sealed record ResumeOffer(SaveIdentity Identity, ulong Seat, SaveSeal Committed, SaveSeal Prepared);

    internal sealed class CheckpointJournal
    {
        private const int Schema = 1;
        private const int DigestSize = 32;
        private const int RevisionSize = sizeof(long);
        private readonly ICheckpointStorage storage;

        private sealed record Snapshot(int Schema, SaveIdentity Identity, ulong Seat,
            MatchCheckpoint Committed, MatchCheckpoint Prepared, bool Deleted)
        {
            internal void Validate(Guid slot)
            {
                if (Schema != CheckpointJournal.Schema)
                    throw new InvalidDataException("Unsupported match save schema.");
                if (Identity?.Slot != slot || (Deleted ? Committed != null || Prepared != null
                    : Committed == null && Prepared == null))
                    throw new InvalidDataException("Invalid checkpoint journal.");
                Identity.Validate();
                Identity.OtherSeat(Seat);
                foreach (var entry in new[] { Committed, Prepared }.OfType<MatchCheckpoint>())
                {
                    entry.Validate();
                    if (entry.Identity != Identity || entry.Seat != Seat)
                        throw new InvalidDataException("Journal contains a different match or participant.");
                }
                if (Prepared != null) CheckNext(Committed, Prepared);
            }
        }

        private sealed record Page(long Revision, int Index, byte[] Bytes);
        private sealed record Head(long Revision, int Index, Snapshot State);

        internal CheckpointJournal(ICheckpointStorage storage) =>
            this.storage = storage ?? throw new ArgumentNullException(nameof(storage));

        internal SaveReceipt Prepare(MatchCheckpoint candidate)
        {
            candidate.Validate();
            var seal = candidate.Seal();
            lock (storage)
            {
                var head = Read(candidate.Identity.Slot);
                var state = head?.State ?? new Snapshot(Schema, candidate.Identity, candidate.Seat, null, null, false);
                if (state.Deleted || state.Identity != candidate.Identity || state.Seat != candidate.Seat)
                    throw new InvalidDataException("Cannot prepare a checkpoint for this match or participant.");
                if (state.Committed?.Seal() == seal || state.Prepared?.Seal() == seal)
                    return new SaveReceipt(state.Seat, seal);
                if (state.Prepared != null)
                    throw new InvalidDataException("Another checkpoint is already prepared for this slot.");

                CheckNext(state.Committed, candidate);
                Write(head, state with { Prepared = candidate });
                return new SaveReceipt(state.Seat, seal);
            }
        }

        internal void Commit(Guid slot, ulong sender, SaveReceipt peer)
        {
            lock (storage)
            {
                var head = Read(slot);
                var state = head?.State;
                if (state == null || state.Deleted || peer == null || peer.Seal == null ||
                    sender != peer.Seat || sender != state.Identity.OtherSeat(state.Seat))
                    throw new InvalidDataException("Checkpoint receipt is from an unexpected participant.");
                if (state.Committed?.Seal() == peer.Seal) return;
                if (state.Prepared?.Seal() != peer.Seal)
                    throw new InvalidDataException("Checkpoint receipt is stale or disagrees with the prepared generation.");
                Write(head, state with { Committed = state.Prepared, Prepared = null });
            }
        }

        internal MatchCheckpoint Latest(Guid slot)
        {
            lock (storage)
            {
                var state = Read(slot)?.State;
                return state?.Committed ?? state?.Prepared;
            }
        }

        internal ResumeOffer Describe(Guid slot)
        {
            lock (storage)
            {
                var state = Read(slot)?.State;
                return state == null || state.Deleted ? null :
                    new ResumeOffer(state.Identity, state.Seat, state.Committed?.Seal(), state.Prepared?.Seal());
            }
        }

        internal IReadOnlyList<Guid> Slots()
        {
            lock (storage)
                return storage.Slots().Distinct().Where(IsVisible).ToArray();
        }

        private bool IsVisible(Guid slot)
        {
            try { return Read(slot)?.State is { Deleted: false }; }
            // Leave damaged slots visible so the caller can report the error from Describe.
            catch (InvalidDataException) { return true; }
        }

        internal bool Delete(Guid slot)
        {
            lock (storage)
            {
                var head = Read(slot);
                if (head == null || head.State.Deleted) return false;
                Write(head, head.State with { Deleted = true, Committed = null, Prepared = null });
                return true;
            }
        }

        internal MatchCheckpoint Resolve(Guid slot, ulong sender, ResumeOffer peer, string gameBuild, byte protocol)
        {
            lock (storage)
                return Resolve(Read(slot)?.State, sender, peer, gameBuild, protocol);
        }

        // Call only once both peers acknowledge the same selected seal in the
        // restore handshake. Never discard a prepared generation on a discovery read.
        internal MatchCheckpoint ConfirmResume(Guid slot, ulong sender, ResumeOffer peer, SaveSeal selected,
            string gameBuild, byte protocol)
        {
            lock (storage)
            {
                var head = Read(slot);
                var state = head?.State;
                var checkpoint = Resolve(state, sender, peer, gameBuild, protocol);
                if (checkpoint.Seal() != selected)
                    throw new InvalidDataException("Peers selected different checkpoint generations.");
                if (state.Prepared != null)
                    Write(head, state with { Committed = checkpoint, Prepared = null });
                return checkpoint;
            }
        }

        private static MatchCheckpoint Resolve(Snapshot state, ulong sender, ResumeOffer peer, string gameBuild, byte protocol)
        {
            if (state == null || state.Deleted || peer == null || state.Identity != peer.Identity ||
                sender != peer.Seat || sender != state.Identity.OtherSeat(state.Seat) ||
                state.Identity.GameBuild != gameBuild || state.Identity.Protocol != protocol)
                throw new InvalidDataException("Save does not match the current game, protocol, or original participants.");

            var localCommit = state.Committed?.Seal();
            if (localCommit?.Complete == true || peer.Committed?.Complete == true)
                throw new InvalidDataException("This match already ended.");
            if (localCommit != null && localCommit == peer.Committed) return state.Committed;

            // After a crash, the receipt may have promoted only one journal.
            // A prepared generation on both sides alone never advances the match.
            if (peer.Committed != null && state.Prepared?.Seal() == peer.Committed)
                return state.Prepared;
            if (localCommit != null && localCommit == peer.Prepared)
                return state.Committed;
            throw new InvalidDataException("Peers have no common committed generation.");
        }

        private static void CheckNext(MatchCheckpoint committed, MatchCheckpoint next)
        {
            if (next.Generation != (long)(committed?.Generation ?? 0) + 1)
                throw new InvalidDataException("Checkpoint generation must advance exactly once.");
            if (committed == null) return;
            next.Progress.Follow(committed.Progress);
            if (committed.Progress.Duel != null && next.Progress.Duel != null &&
                committed.Progress.CompletedRounds == next.Progress.CompletedRounds &&
                (committed.HostRunHash != next.HostRunHash || committed.GuestRunHash != next.GuestRunHash))
                throw new InvalidDataException("An unfinished duel cannot replace either participant's original run snapshot.");
        }

        private Head Read(Guid slot)
        {
            var first = storage.Read(slot, 0);
            var second = storage.Read(slot, 1);
            var left = Decode(first, 0);
            var right = Decode(second, 1);
            if (left == null && right == null)
            {
                if (first == null && second == null) return null;
                throw new InvalidDataException("No intact copy of this match save remains.");
            }
            if (left != null && right != null && left.Revision == right.Revision &&
                !left.Bytes.AsSpan().SequenceEqual(right.Bytes))
                throw new InvalidDataException("Conflicting copies of this match save.");
            var page = right != null && (left == null || right.Revision > left.Revision) ? right : left;
            try
            {
                var payload = page.Bytes.AsSpan(RevisionSize, page.Bytes.Length - RevisionSize - DigestSize);
                var state = JsonSerializer.Deserialize<Snapshot>(payload);
                if (state == null) throw new InvalidDataException("Empty match save.");
                state.Validate(slot);
                return new Head(page.Revision, page.Index, state);
            }
            catch (JsonException error)
            {
                throw new InvalidDataException("Unreadable match save.", error);
            }
        }

        private void Write(Head head, Snapshot state)
        {
            long next = checked((head?.Revision ?? 0) + 1);
            int index = head == null ? 0 : 1 - head.Index;
            state.Validate(state.Identity.Slot);
            var payload = JsonSerializer.SerializeToUtf8Bytes(state);
            var bytes = new byte[checked(RevisionSize + payload.Length + DigestSize)];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, next);
            payload.CopyTo(bytes.AsSpan(RevisionSize));
            SHA256.HashData(bytes.AsSpan(0, bytes.Length - DigestSize), bytes.AsSpan(bytes.Length - DigestSize));
            storage.Write(state.Identity.Slot, index, bytes);
            var written = storage.Read(state.Identity.Slot, index);
            if (written == null || !bytes.AsSpan().SequenceEqual(written))
                throw new IOException("Match checkpoint write could not be verified.");
        }

        private static Page Decode(byte[] bytes, int index)
        {
            if (bytes == null || bytes.Length <= RevisionSize + DigestSize) return null;
            long revision = BinaryPrimitives.ReadInt64LittleEndian(bytes);
            if (revision <= 0) return null;
            var body = bytes.AsSpan(0, bytes.Length - DigestSize);
            return SHA256.HashData(body).AsSpan().SequenceEqual(bytes.AsSpan(body.Length))
                ? new Page(revision, index, bytes) : null;
        }
    }
}
