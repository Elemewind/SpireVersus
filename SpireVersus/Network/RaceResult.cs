using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace SpireVersus.Network
{
    public enum RaceStep : byte { Decision, Freeze, Frozen }
    public struct RaceResult : INetMessage
    {
        public ulong Session, Winner;
        public byte Protocol;
        public RaceStep Step;
        public uint Revision;
        public bool ShouldBroadcast => false;
        public bool ShouldBuffer => false;
        public NetTransferMode Mode => NetTransferMode.Reliable;
        public LogLevel LogLevel => LogLevel.Debug;
        public void Serialize(PacketWriter w)
        {
            w.WriteByte(Protocol);
            w.WriteULong(Session);
            w.WriteULong(Winner);
            w.WriteByte((byte)Step); w.WriteUInt(Revision);
        }
        public void Deserialize(PacketReader r)
        {
            Protocol = r.ReadByte();
            Session = r.ReadULong();
            Winner = r.ReadULong();
            Step = (RaceStep)r.ReadByte(); Revision = r.ReadUInt();
        }
    }
}
