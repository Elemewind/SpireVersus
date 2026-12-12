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
        public ulong? Winner { get; private set; }
        internal PeerProgress LocalProgress => local;
        public int OpponentAct => remote.Act;
        public RunStatus OpponentStatus => remote.Status;
        public string OpponentCharacter { get; private set; }
        public int OpponentHp { get; private set; }
        public int OpponentMaxHp { get; private set; }
        public int OpponentFloor => remote.Floor;
        public uint OpponentRevision => remote.Revision;
        public event Action<ulong> RaceEnded;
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
            service.RegisterMessageHandler<RaceResult>(ReceiveResult);
        }

        public void Publish(int act,int floor,RunStatus status,string character = "",int hp = 0,int maxHp = 0)
        {
            if (Winner.HasValue) return;
            if (closed || RequiresResync || !service.IsConnected)
                throw new InvalidOperationException("Race link is unavailable.");
            if (!local.Apply(unchecked(local.Revision + 1), act, floor, status))
                throw new InvalidOperationException("Invalid race progress.");
            try
            {
                service.SendMessage(new ProgressMessage {
                    Protocol = ProgressMessage.CurrentProtocol, Session = session,
                    Revision = local.Revision, Act = act, Floor = floor, Status = status, Character=character, Hp=hp, MaxHp=maxHp
                }, opponent);
                Adjudicate(service.NetId, status);
            }
            catch
            {
                RequiresResync = true;
                throw;
            }
        }

        private void Receive(ProgressMessage message, ulong sender)
        {
            if (closed || Winner.HasValue || RequiresResync || sender != opponent || message.Session != session) return;
            if (message.Protocol != ProgressMessage.CurrentProtocol) { RequiresResync = true; return; }
            if (message.Revision <= remote.Revision) return;
            if (!remote.Apply(message.Revision, message.Act, message.Floor, message.Status))
            {
                RequiresResync = true;
                return;
            }
            if (!string.IsNullOrEmpty(message.Character)) OpponentCharacter = message.Character;
            if (message.MaxHp > 0 && message.Hp >= 0 && message.Hp <= message.MaxHp)
            {
                OpponentHp = message.Hp;
                OpponentMaxHp = message.MaxHp;
            }
            OpponentAdvanced?.Invoke(remote.Act, remote.Floor, remote.Status);
            Adjudicate(sender, remote.Status);
        }

        private void Adjudicate(ulong actor, RunStatus status)
        {
            if (service.Type != NetGameType.Host || Winner.HasValue ||
                (status != RunStatus.Finished && status != RunStatus.Defeated)) return;
            ulong winner = status == RunStatus.Finished ? actor :
                (actor == opponent ? service.NetId : opponent);
            service.SendMessage(new RaceResult { Protocol = ProgressMessage.CurrentProtocol,
                Session = session, Winner = winner }, opponent);
            Winner = winner;
            RaceEnded?.Invoke(winner);
        }

        private void ReceiveResult(RaceResult result, ulong sender)
        {
            if (closed || RequiresResync || Winner.HasValue || service.Type != NetGameType.Client ||
                sender != opponent || result.Session != session ||
                result.Protocol != ProgressMessage.CurrentProtocol ||
                (result.Winner != opponent && result.Winner != service.NetId)) return;
            Winner = result.Winner;
            RaceEnded?.Invoke(result.Winner);
        }

        public void Dispose()
        {
            if (closed) return;
            closed = true;
            service.UnregisterMessageHandler<ProgressMessage>(Receive);
            service.UnregisterMessageHandler<RaceResult>(ReceiveResult);
        }
    }
}

