using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace SpireVersus.Network
{
    // The service supplies sender identity. No hands, seeds, draw piles or PvE actions travel here.
    public struct ProgressMessage : INetMessage
    {
        public const byte CurrentProtocol = 11;
        public byte Protocol;
        public ulong Session;
        public uint Revision;
        public int Act;
        public int Floor, Hp, MaxHp;
        public string Character;
        public RunStatus Status;
        public bool ShouldBroadcast => false;
        public bool ShouldBuffer => false;
        public NetTransferMode Mode => NetTransferMode.Reliable;
        public LogLevel LogLevel => LogLevel.Debug;

        public void Serialize(PacketWriter writer)
        {
            writer.WriteByte(Protocol);
            writer.WriteULong(Session);
            writer.WriteUInt(Revision);
            writer.WriteInt(Act);
            writer.WriteInt(Floor);
            writer.WriteByte((byte)Status); writer.WriteInt(Hp); writer.WriteInt(MaxHp); writer.WriteString(Character ?? "");
        }

        public void Deserialize(PacketReader reader)
        {
            Protocol = reader.ReadByte();
            Session = reader.ReadULong();
            Revision = reader.ReadUInt();
            Act = reader.ReadInt();
            Floor = reader.ReadInt();
            Status = (RunStatus)reader.ReadByte(); Hp=reader.ReadInt(); MaxHp=reader.ReadInt(); Character=reader.ReadString();
        }
    }
}
