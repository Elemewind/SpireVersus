using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace SpireVersus.Network
{
    public enum RematchStep : byte { Vote = 1, Decline, ClientListening }

    public struct RematchMessage : INetMessage
    {
        public ulong Session;
        public RematchStep Step;
        public bool ShouldBroadcast => false;
        public bool ShouldBuffer => false;
        public NetTransferMode Mode => NetTransferMode.Reliable;
        public LogLevel LogLevel => LogLevel.Debug;
        public void Serialize(PacketWriter writer)
        {
            writer.WriteULong(Session);
            writer.WriteByte((byte)Step);
        }
        public void Deserialize(PacketReader reader)
        {
            Session = reader.ReadULong();
            Step = (RematchStep)reader.ReadByte();
        }
    }
}
