using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace SpireVersus.Network
{
    public struct TurnClockMessage : INetMessage
    {
        public ulong Arena, Actor;
        public int Turn;
        public byte Seconds;
        public bool CanReplace(TurnClockMessage previous, ulong arena, int localTurn, byte allowance) =>
            Arena == arena && Seconds <= allowance && Turn > 0 && Turn >= localTurn &&
            (Turn > previous.Turn || (Turn == previous.Turn && Actor == previous.Actor && Seconds <= previous.Seconds));

        public bool ShouldBroadcast => false;
        public bool ShouldBuffer => false;
        public NetTransferMode Mode => NetTransferMode.Reliable;
        public LogLevel LogLevel => LogLevel.Debug;
        public void Serialize(PacketWriter w)
        {
            w.WriteULong(Arena); w.WriteULong(Actor); w.WriteInt(Turn); w.WriteByte(Seconds);
        }
        public void Deserialize(PacketReader r)
        {
            Arena = r.ReadULong(); Actor = r.ReadULong(); Turn = r.ReadInt(); Seconds = r.ReadByte();
        }
    }
}
