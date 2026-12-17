using System;
using SpireVersus.Combat;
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
        private RaceRules rules;
        private int actCount;
        private long elapsed, freezeStarted;
        private bool frozen;
        private uint? acknowledged;
        public void Configure(RaceRules race, int acts)
        {
            if (!race.IsValid(acts) || local.Revision != 0 || actCount != 0)
                throw new ArgumentException("Race objective is unreachable in this run.");
            rules = race;
            actCount = acts;
        }

        public void Tick(long seconds)
        {
            if (closed || Winner.HasValue || RequiresResync || rules.Goal == RaceGoal.Classic) return;
            elapsed = Math.Max(seconds, elapsed);
            if (frozen && Environment.TickCount64 - freezeStarted > 30000) { RequiresResync = true; return; }
            if (service.Type != NetGameType.Host || local.Revision == 0 || remote.Revision == 0) return;
            if (!frozen)
            {
                if (Decide(false) == RaceDecision.Pending &&
                    !(rules.Goal == RaceGoal.TimedProgression && elapsed >= rules.TimeLimitSeconds)) return;
                Freeze();
                Send(RaceStep.Freeze);
            }
            if (acknowledged == remote.Revision)
            {
                var decision = Decide(true);
                if (decision == RaceDecision.Pending) { RequiresResync = true; return; }
                Award(decision == RaceDecision.Draw ? 0UL : decision == RaceDecision.HostWins ? service.NetId : opponent);
            }
        }

        private RaceDecision Decide(bool settled)
        {
            RaceSnapshot Snapshot(PeerProgress p)
            {
                bool finish = p.Status == RunStatus.Finished;
                int completed = finish ? actCount : p.Act + (p.Status == RunStatus.AtCheckpoint ? 1 : 0);
                return new RaceSnapshot(completed, p.Floor, finish || completed == actCount, p.Status == RunStatus.Defeated);
            }
            return rules.Decide(Snapshot(local), Snapshot(remote), actCount, TimeSpan.FromSeconds(elapsed), settled);
        }

        private void Freeze()
        {
            frozen = true;
            freezeStarted = Environment.TickCount64;
        }

        private void Send(RaceStep step, ulong winner = 0) =>
            service.SendMessage(new RaceResult { Protocol = ProgressMessage.CurrentProtocol, Session = session,
                Step = step, Winner = winner, Revision = local.Revision }, opponent);

        private void Award(ulong winner)
        {
            Send(RaceStep.Decision, winner);
            Winner = winner;
            RaceEnded?.Invoke(winner);
        }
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
            if (Winner.HasValue || frozen) return;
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
            if (rules.Goal != RaceGoal.Classic && (message.Act >= actCount ||
                (message.Status == RunStatus.AtCheckpoint && (rules.Goal != RaceGoal.ActSprint || message.Act+1 != rules.TargetAct)) ||
                (message.Status == RunStatus.Finished && message.Act != actCount-1)))
            { RequiresResync = true; return; }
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
            if (rules.Goal != RaceGoal.Classic || service.Type != NetGameType.Host || Winner.HasValue ||
                (status != RunStatus.Finished && status != RunStatus.Defeated)) return;
            ulong winner = status == RunStatus.Finished ? actor :
                (actor == opponent ? service.NetId : opponent);
            Award(winner);
        }

        private void ReceiveResult(RaceResult result, ulong sender)
        {
            if (closed || RequiresResync || Winner.HasValue || sender != opponent || result.Session != session ||
                result.Protocol != ProgressMessage.CurrentProtocol) return;
            if (result.Step != RaceStep.Decision)
            {
                if (rules.Goal == RaceGoal.Classic) return;
                if (result.Step == RaceStep.Freeze && service.Type == NetGameType.Client && !frozen)
                {
                    Freeze();
                    Send(RaceStep.Frozen);
                }
                else if (result.Step == RaceStep.Frozen && service.Type == NetGameType.Host && frozen &&
                    result.Revision >= remote.Revision && acknowledged == null) acknowledged = result.Revision;
                return;
            }
            if (service.Type != NetGameType.Client || (rules.Goal != RaceGoal.Classic && !frozen) ||
                (result.Winner != opponent && result.Winner != service.NetId &&
                 !(rules.Goal != RaceGoal.Classic && result.Winner == 0))) return;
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

