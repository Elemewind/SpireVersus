#if STS2_115
using System;
using System.IO;
using System.Text.Json;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using SpireVersus.Save;

namespace SpireVersus.Network
{
    public enum SaveStep : byte { Changed, Offer, Wait, Prepared, Commit, Ack, Quit, Leave, Failed }

    public struct SaveMessage : INetMessage
    {
        public ulong Session;
        public uint Generation;
        public SaveStep Step;
        public string Digest, RunHash;
        public bool ShouldBroadcast => false;
        public bool ShouldBuffer => true;
        public NetTransferMode Mode => NetTransferMode.Reliable;
        public LogLevel LogLevel => LogLevel.Debug;
        public void Serialize(PacketWriter w)
        {
            w.WriteByte(ProgressMessage.CurrentProtocol);
            w.WriteULong(Session); w.WriteUInt(Generation); w.WriteByte((byte)Step);
            w.WriteString(Digest ?? ""); w.WriteString(RunHash ?? "");
        }
        public void Deserialize(PacketReader r)
        {
            if (r.ReadByte() != ProgressMessage.CurrentProtocol) return;
            Session = r.ReadULong(); Generation = r.ReadUInt(); Step = (SaveStep)r.ReadByte();
            Digest = r.ReadString(); RunHash = r.ReadString();
        }
    }

    // Only digests cross the wire. The guest prepares first, so the host can
    // always recover from its last committed page or its peer's matching prepare.
    internal sealed class SaveChannel : IDisposable
    {
        private sealed record Frame(SavedProgress Progress, byte[] Bytes, string Digest, string Hash);
        private readonly CheckpointJournal journal;
        private readonly SaveIdentity id;
        private readonly INetGameService net;
        private readonly ulong session, peer;
        private readonly bool host;
        private Frame latest, pending;
        private SaveSeal seal;
        private uint generation;
        private bool dirty, quitting, closed, failed;
        internal Func<byte[], byte[]> RefreshOnQuit;
        private long deadline;
        internal event Action<string> Error;
        internal event Action Leave;
        internal event Action<SavedProgress> Saved;
        internal bool Failed => failed;
        internal uint Generation => generation;
        internal SaveChannel(CheckpointJournal journal, SaveIdentity id, INetGameService net,
            ulong peer, ulong session, uint generation)
        {
            this.journal = journal; this.id = id; this.net = net; this.peer = peer;
            this.session = session; this.generation = generation;
            host = net.Type == NetGameType.Host;
            net.RegisterMessageHandler<SaveMessage>(Receive);
        }

        internal void Capture(SavedProgress progress, byte[] bytes)
        {
            if (closed || failed || quitting) return;
            latest = new Frame(progress, bytes, MatchCheckpoint.Hash(JsonSerializer.SerializeToUtf8Bytes(progress)),
                MatchCheckpoint.Hash(bytes));
            if (host) { dirty = true; Pump(); }
            else Send(SaveStep.Changed);
        }

        private void Send(SaveStep step, string digest = "", string hash = "") =>
            net.SendMessage(new SaveMessage { Session = session, Generation = generation + 1,
                Step = step, Digest = digest, RunHash = hash }, peer);

        private void Pump()
        {
            if (!host || closed || failed || pending != null) return;
            if (quitting && RefreshOnQuit != null && latest != null)
            {
                var bytes = RefreshOnQuit(latest.Bytes);
                RefreshOnQuit = null;
                latest = latest with { Bytes = bytes, Hash = MatchCheckpoint.Hash(bytes) };
                dirty = true;
            }
            if (quitting && !dirty && generation > 0)
            {
                Send(SaveStep.Leave);
                CloseAndLeave();
                return;
            }
            if (!dirty || latest == null) return;
            dirty = false;
            pending = latest;
            deadline = Environment.TickCount64 + 30000;
            Send(SaveStep.Offer, pending.Digest, pending.Hash);
        }

        internal void Quit()
        {
            if (failed || closed || generation == 0)
            {
                Error?.Invoke("No confirmed checkpoint yet. Wait for both players to reach a safe point.");
                return;
            }
            quitting = true;
            if (host) Pump(); else { deadline = Environment.TickCount64 + 30000; Send(SaveStep.Quit); }
        }

        internal void Tick()
        {
            if (!closed && !failed && deadline > 0 && Environment.TickCount64 > deadline)
                Fail("Save confirmation timed out.");
        }

        private void Receive(SaveMessage m, ulong sender)
        {
            if (closed || failed || sender != peer || m.Session != session) return;
            try
            {
                if (m.Step == SaveStep.Failed) { Fail("Opponent could not save.", false); return; }
                if (host && m.Step == SaveStep.Changed)
                {
                    if (m.Generation != generation + 1) return;
                    if (!quitting) dirty = true;
                    Pump(); return;
                }
                if (host && m.Step == SaveStep.Quit)
                {
                    if (generation == 0 && pending == null) return;
                    quitting = true; Pump(); return;
                }
                if (m.Generation != generation + 1) return;
                if (!host && m.Step == SaveStep.Leave && generation > 0) { CloseAndLeave(); return; }
                if (!host && m.Step == SaveStep.Offer && pending == null)
                {
                    if (latest == null || m.Digest != latest.Digest) { Send(SaveStep.Wait); return; }
                    pending = latest;
                    deadline = Environment.TickCount64 + 30000;
                    seal = journal.Prepare(MatchCheckpoint.Create(id, m.Generation, id.Guest,
                        pending.Progress, pending.Bytes, m.RunHash)).Seal;
                    Send(SaveStep.Prepared, seal.Digest, pending.Hash);
                    return;
                }
                if (pending == null) return;
                if (host && seal == null && m.Step == SaveStep.Wait)
                {
                    pending = null; deadline = 0; Pump(); return;
                }
                if (host && seal == null && m.Step == SaveStep.Prepared)
                {
                    var candidate = MatchCheckpoint.Create(id, m.Generation, id.Host,
                        pending.Progress, pending.Bytes, m.RunHash);
                    if (m.Digest != candidate.Seal().Digest) throw new InvalidDataException("Checkpoint mismatch.");
                    seal = journal.Prepare(candidate).Seal;
                    journal.Commit(id.Slot, id.Guest, new SaveReceipt(id.Guest, seal));
                    Send(SaveStep.Commit, seal.Digest);
                    return;
                }
                if (seal == null || m.Digest != seal.Digest) return;
                if (!host && m.Step == SaveStep.Commit)
                {
                    journal.Commit(id.Slot, id.Host, new SaveReceipt(id.Host, seal));
                    Send(SaveStep.Ack, seal.Digest);
                }
                else if (!host || m.Step != SaveStep.Ack) return;
                var done = pending.Progress;
                pending = null; seal = null; generation++; deadline = 0;
                Saved?.Invoke(done);
                Pump();
            }
            catch (Exception e) { Fail(e.Message); }
        }

        private void CloseAndLeave() { Dispose(); Leave?.Invoke(); }
        internal void Fail(string reason, bool notify = true)
        {
            if (closed || failed) return;
            failed = true;
            if (notify && net.IsConnected)
                try { Send(SaveStep.Failed); } catch (Exception e) { Console.Error.WriteLine(e); }
            Error?.Invoke("Checkpoint unavailable · " + reason);
        }
        internal void Finish()
        {
            Dispose();
            journal.Delete(id.Slot);
        }
        public void Dispose()
        {
            if (closed) return;
            closed = true;
            net.UnregisterMessageHandler<SaveMessage>(Receive);
        }
    }
}
#endif
