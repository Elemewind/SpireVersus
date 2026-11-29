using System;
using MegaCrit.Sts2.Core.Multiplayer.Game;

namespace SpireVersus.Network
{
    // A two-peer session borrows a native lobby service, separate from RunManager.NetService.
    public sealed class RaceLink : IDisposable
    {
        private readonly INetGameService service;
        private readonly ulong opponent;
        private readonly ulong session;
        private bool closed;
        private readonly PeerProgress local = new PeerProgress();
        private readonly PeerProgress remote = new PeerProgress();
        public event Action<int, int, RunStatus> OpponentAdvanced;
        public bool RequiresResync { get; private set; }

        public RaceLink(INetGameService service, ulong opponent, ulong session)
        {
            if (service == null) throw new ArgumentNullException(nameof(service));
            if (service.Type != NetGameType.Host && service.Type != NetGameType.Client)
                throw new ArgumentException("A native multiplayer lobby is required.");
            if (opponent == service.NetId || session == 0) throw new ArgumentException();
            this.service = service;
            this.opponent = opponent;
            this.session = session;
            service.RegisterMessageHandler<ProgressMessage>(Receive);
        }

        public void Publish(int act, int floor, RunStatus status)
        {
            if (closed || RequiresResync || !service.IsConnected)
                throw new InvalidOperationException("Race link is unavailable.");
            if (!local.Apply(unchecked(local.Revision + 1), act, floor, status))
                throw new InvalidOperationException("Invalid race progress.");
            try
            {
                service.SendMessage(new ProgressMessage {
                    Protocol = ProgressMessage.CurrentProtocol, Session = session,
                    Revision = local.Revision, Act = act, Floor = floor, Status = status
                }, opponent);
            }
            catch
            {
                RequiresResync = true;
                throw;
            }
        }

        private void Receive(ProgressMessage message, ulong sender)
        {
            if (closed || RequiresResync || sender != opponent || message.Session != session) return;
            if (message.Protocol != ProgressMessage.CurrentProtocol) { RequiresResync = true; return; }
            if (message.Revision <= remote.Revision) return;
            if (!remote.Apply(message.Revision, message.Act, message.Floor, message.Status))
            {
                RequiresResync = true;
                return;
            }
            OpponentAdvanced?.Invoke(remote.Act, remote.Floor, remote.Status);
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            service.UnregisterMessageHandler<ProgressMessage>(Receive);
        }
    }
}
