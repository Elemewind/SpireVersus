using System;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;

namespace SpireVersus.Network
{
    public enum LobbyStep : byte { Listening, Offer, Accepted, Begin }

    public struct RaceLobbyMessage : INetMessage
    {
        public byte Protocol;
        public ulong Session;
        public LobbyStep Step;
        public bool ShouldBroadcast => false;
        public bool ShouldBuffer => false;
        public NetTransferMode Mode => NetTransferMode.Reliable;
        public LogLevel LogLevel => LogLevel.Debug;
        public void Serialize(PacketWriter w)
        {
            w.WriteByte(Protocol);
            w.WriteULong(Session);
            w.WriteByte((byte)Step);
        }
        public void Deserialize(PacketReader r)
        {
            Protocol = r.ReadByte();
            Session = r.ReadULong();
            Step = (LobbyStep)r.ReadByte();
        }
    }

    // Create the host handler before admitting peers and the client handler before
    // sending Listening. Both progress handlers exist before Begin is emitted.
    public sealed class RaceAgreement : IDisposable
    {
        private readonly INetGameService service;
        private readonly ulong peer;
        private readonly bool host;
        private ulong session;
        private bool offered;
        private bool disposed;
        public RaceLink Link { get; private set; }
        public bool Ready { get; private set; }
        public event Action Agreed;

        public RaceAgreement(INetGameService service, ulong peer, ulong hostSession)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            host = service.Type == NetGameType.Host;
            if ((!host && service.Type != NetGameType.Client) || host != (hostSession != 0) ||
                service.NetId == peer) throw new ArgumentException("Invalid race lobby.");
            this.peer = peer;
            session = hostSession;
            service.RegisterMessageHandler<RaceLobbyMessage>(Receive);
        }

        public void Announce()
        {
            if (disposed || host || Ready) throw new InvalidOperationException();
            Send(LobbyStep.Listening, 0);
        }

        private void Send(LobbyStep step, ulong id) =>
            service.SendMessage(new RaceLobbyMessage { Protocol = ProgressMessage.CurrentProtocol,
                Session = id, Step = step }, peer);

        private void Receive(RaceLobbyMessage m, ulong sender)
        {
            if (disposed || sender != peer || m.Protocol != ProgressMessage.CurrentProtocol) return;
            if (host && m.Step == LobbyStep.Listening && m.Session == 0 && !Ready)
            {
                Link ??= new RaceLink(service, peer, session);
                offered = true;
                Send(LobbyStep.Offer, session);
            }
            else if (!host && m.Step == LobbyStep.Offer && m.Session != 0 && !Ready &&
                     (session == 0 || session == m.Session))
            {
                session = m.Session;
                Link ??= new RaceLink(service, peer, session);
                Send(LobbyStep.Accepted, session);
            }
            else if (!Ready && Link != null && m.Session == session &&
                     (host ? offered && m.Step == LobbyStep.Accepted : m.Step == LobbyStep.Begin))
            {
                if (host) Send(LobbyStep.Begin, session);
                Ready = true;
                Agreed?.Invoke();
            }
        }

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            service.UnregisterMessageHandler<RaceLobbyMessage>(Receive);
            Link?.Dispose();
        }
    }
}
