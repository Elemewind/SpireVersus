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
        private DuelCard[] catalogHand;
        internal void SetCard(int slot,DuelCard id)
        {
            if ((int)id<256) Hand |= (ulong)id << (8*slot);
            else
            {
                catalogHand ??= new DuelCard[5];
                catalogHand[slot]=id;
            }
        }

        private static void WriteCard(PacketWriter writer,DuelCard id)
        {
            if ((int)id<256) writer.WriteInt((int)id);
            else { writer.WriteInt(-1); writer.WriteString(Integration.NativeDuelEffects.Model(id).Id.Entry); }
        }

        private static DuelCard ReadCard(PacketReader reader)
        {
            int id=reader.ReadInt();
            if (id==-1) return Integration.NativeDuelEffects.ResolveEntry(reader.ReadString());
            if (!System.Enum.IsDefined((DuelCard)id)) throw new System.FormatException("Invalid duel card.");
            return (DuelCard)id;
        }
        public ulong Hand;
        public uint Upgrades;
        public byte ChoiceMask;
        public string IncomingOrder;
        public int Upgrade(int slot) => (int)((Upgrades >> (slot*4)) & 15);
        public DuelCard Card(int slot) => catalogHand != null && catalogHand[slot]!=DuelCard.Empty ? catalogHand[slot] : (DuelCard)((Hand >> (8 * slot)) & 255);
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
            WriteCard(w,Played); w.WriteInt(Actor); for(int i=0;i<5;i++) WriteCard(w,Card(i)); w.WriteUInt(Upgrades); w.WriteByte(ChoiceMask); w.WriteString(IncomingOrder ?? "");
        }
        public void Deserialize(PacketReader r)
        {
            Session = r.ReadULong(); ClientNonce = r.ReadULong(); Sequence = r.ReadUInt(); Active = r.ReadInt(); Winner = r.ReadInt();
            Hp = r.ReadInt(); OpponentHp = r.ReadInt(); Block = r.ReadInt(); OpponentBlock = r.ReadInt();
            Incoming = r.ReadInt(); Outgoing = r.ReadInt(); Energy = r.ReadInt();
            Potion = r.ReadBool(); Stars = r.ReadInt(); Strength = r.ReadInt(); Poison = r.ReadInt(); OpponentPoison = r.ReadInt();
            Played = ReadCard(r); Actor = r.ReadInt(); Hand=0; catalogHand=null; for(int i=0;i<5;i++) SetCard(i,ReadCard(r)); Upgrades = r.ReadUInt(); ChoiceMask = r.ReadByte(); IncomingOrder = r.ReadString();
        }
    }
}




