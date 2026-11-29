using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace SpireVersus.Network
{
    // Only the host adjudicates the first terminal event it observes.
    public struct RaceResult : INetMessage
    {
        public ulong Session, Winner;
        public byte Protocol;
        public bool ShouldBroadcast => false;
        public bool ShouldBuffer => false;
        public NetTransferMode Mode => NetTransferMode.Reliable;
        public LogLevel LogLevel => LogLevel.Debug;
        public void Serialize(PacketWriter w)
        {
            w.WriteByte(Protocol);
            w.WriteULong(Session);
            w.WriteULong(Winner);
        }
        public void Deserialize(PacketReader r)
        {
            Protocol = r.ReadByte();
            Session = r.ReadULong();
            Winner = r.ReadULong();
        }
    }
}
