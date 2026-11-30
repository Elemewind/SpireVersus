using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using SpireVersus.Combat;

namespace SpireVersus.Network
{
    public struct DuelRequest : INetMessage
    {
        public ulong Session, ClientNonce;
        public uint Sequence;
        public DuelMove Move;
        public byte Slot, Target;
        public bool ShouldBroadcast => false;
        public bool ShouldBuffer => false;
        public NetTransferMode Mode => NetTransferMode.Reliable;
        public LogLevel LogLevel => LogLevel.Debug;
        public void Serialize(PacketWriter w)
        {
            w.WriteULong(Session); w.WriteULong(ClientNonce); w.WriteUInt(Sequence); w.WriteByte((byte)Move);
            w.WriteByte(Slot); w.WriteByte(Target);
        }
        public void Deserialize(PacketReader r)
        {
            Session = r.ReadULong(); ClientNonce = r.ReadULong(); Sequence = r.ReadUInt(); Move = (DuelMove)r.ReadByte();
            Slot = r.ReadByte(); Target = r.ReadByte();
        }
    }

    public struct DuelView : INetMessage
    {
        public ulong Session, ClientNonce;
        public uint Sequence;
        public int Active, Winner, Hp, OpponentHp, Block, OpponentBlock, Incoming, Outgoing, Energy;
        public bool Potion;
        public int Stars, Strength, Poison, OpponentPoison;
        public DuelCard Played;
        public int Actor;
        // Five four-bit identifiers, only for the recipient's hand.
        public ulong Hand;
        public uint Upgrades;
        public byte ChoiceMask;
        public string IncomingOrder;
        public int Upgrade(int slot) => (int)((Upgrades >> (slot*4)) & 15);
        public DuelCard Card(int slot) => (DuelCard)((Hand >> (8 * slot)) & 255);
        public bool ShouldBroadcast => false;
        public bool ShouldBuffer => false;
        public NetTransferMode Mode => NetTransferMode.Reliable;
        public LogLevel LogLevel => LogLevel.Debug;
        public void Serialize(PacketWriter w)
        {
            w.WriteULong(Session); w.WriteULong(ClientNonce); w.WriteUInt(Sequence); w.WriteInt(Active); w.WriteInt(Winner);
            w.WriteInt(Hp); w.WriteInt(OpponentHp); w.WriteInt(Block); w.WriteInt(OpponentBlock);
            w.WriteInt(Incoming); w.WriteInt(Outgoing); w.WriteInt(Energy);
            w.WriteBool(Potion); w.WriteInt(Stars); w.WriteInt(Strength); w.WriteInt(Poison); w.WriteInt(OpponentPoison);
            w.WriteByte((byte)Played); w.WriteInt(Actor); w.WriteULong(Hand); w.WriteUInt(Upgrades); w.WriteByte(ChoiceMask); w.WriteString(IncomingOrder ?? "");
        }
        public void Deserialize(PacketReader r)
        {
            Session = r.ReadULong(); ClientNonce = r.ReadULong(); Sequence = r.ReadUInt(); Active = r.ReadInt(); Winner = r.ReadInt();
            Hp = r.ReadInt(); OpponentHp = r.ReadInt(); Block = r.ReadInt(); OpponentBlock = r.ReadInt();
            Incoming = r.ReadInt(); Outgoing = r.ReadInt(); Energy = r.ReadInt();
            Potion = r.ReadBool(); Stars = r.ReadInt(); Strength = r.ReadInt(); Poison = r.ReadInt(); OpponentPoison = r.ReadInt();
            Played = (DuelCard)r.ReadByte(); Actor = r.ReadInt(); Hand = r.ReadULong(); Upgrades = r.ReadUInt(); ChoiceMask = r.ReadByte(); IncomingOrder = r.ReadString();
        }
    }
}




