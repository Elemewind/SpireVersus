using System;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace SpireVersus.Network
{
    public enum ArenaStep : byte { Build, Armed, Result }

    public struct CheckpointReady : INetMessage
    {
        public const int MaxRosterBytes = 256 * 1024;
        public ulong Session;
        public int Act;
        public int Round;
        public ArenaStep Step;
        public ulong Winner;
        public bool Final, Abort;
        public byte[] Roster;
        public bool ShouldBroadcast => false;
        // A randomized deck may be ready while the other device is still leaving the lobby.
        public bool ShouldBuffer => true;
        public NetTransferMode Mode => NetTransferMode.Reliable;
        public LogLevel LogLevel => LogLevel.Debug;
        public void Serialize(PacketWriter w)
        {
            int n = Roster?.Length ?? 0;
            if (n > MaxRosterBytes) throw new ArgumentOutOfRangeException(nameof(Roster));
            w.WriteULong(Session); w.WriteInt(Act); w.WriteInt(Round); w.WriteByte((byte)Step);
            w.WriteULong(Winner); w.WriteBool(Final); w.WriteBool(Abort); w.WriteInt(n);
            if (n > 0) w.WriteBytes(Roster,n);
        }
        public void Deserialize(PacketReader r)
        {
            Session = r.ReadULong(); Act = r.ReadInt(); Round = r.ReadInt(); Step = (ArenaStep)r.ReadByte();
            Winner = r.ReadULong(); Final = r.ReadBool(); Abort = r.ReadBool();
            int n = r.ReadInt();
            if (n < 0 || n > MaxRosterBytes || (long)r.BitPosition + 8L*n > 8L*r.Buffer.Length)
                throw new FormatException("Invalid checkpoint roster length.");
            Roster = new byte[n];
            if (n > 0) r.ReadBytes(Roster,n);
        }
    }
}

