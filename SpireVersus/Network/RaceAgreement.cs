using System;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Serialization;
using MegaCrit.Sts2.Core.Multiplayer.Transport;
using SpireVersus.Combat;

namespace SpireVersus.Network
{
    public enum LobbyStep : byte { Listening, Offer, Accepted, Begin, Invite, Rejected }

    public struct RaceLobbyMessage : INetMessage
    {
        public byte Protocol, HpMultiplier, Preparation;
        public string Recovery;
        public MatchRules Rules;
        public ulong Session;
        public LobbyStep Step;
        public bool Checkpoints, Progressive, NativeDuel;
        public bool ShouldBroadcast => false;
        public bool ShouldBuffer => false;
        public NetTransferMode Mode => NetTransferMode.Reliable;
        public LogLevel LogLevel => LogLevel.Debug;
        public void Serialize(PacketWriter w)
        {
            w.WriteByte(Protocol);
            w.WriteULong(Session);
            w.WriteByte((byte)Step); w.WriteBool(Checkpoints); w.WriteBool(Progressive); w.WriteByte(HpMultiplier);
            w.WriteBool(NativeDuel);
            w.WriteByte(Preparation);
            w.WriteByte(Rules.StartingLives); w.WriteByte(Rules.CheckpointMask);
            w.WriteBool(Rules.NoPotions); w.WriteByte(Rules.ExtraEnergy); w.WriteByte(Rules.TurnSeconds);
            w.WriteByte(Rules.Progressive.StartingDeckSize);
            w.WriteByte((byte)Rules.Progressive.Reward);
            w.WriteByte((byte)Rules.Arena.StartingPlayer);
            w.WriteByte(Rules.Arena.RoundLimit);
            w.WriteByte((byte)Rules.Race.Goal);
            w.WriteByte(Rules.Race.TargetAct);
            w.WriteInt(Rules.Race.TimeLimitSeconds);
            w.WriteString(Recovery ?? "");
            w.WriteByte(0xA8); // A truncated config cannot decode as a default-disabled modifier.
        }
        public void Deserialize(PacketReader r)
        {
            Protocol = r.ReadByte();
            if (Protocol != ProgressMessage.CurrentProtocol) return;
            Session = r.ReadULong();
            Step = (LobbyStep)r.ReadByte(); Checkpoints = r.ReadBool(); Progressive = r.ReadBool(); HpMultiplier = r.ReadByte();
            NativeDuel = r.ReadBool();
            Preparation = r.ReadByte();
            Rules = new MatchRules(r.ReadByte(), r.ReadByte(), r.ReadBool(), r.ReadByte(), r.ReadByte())
            {
                Progressive = new ProgressiveRules(r.ReadByte(), (ProgressiveReward)r.ReadByte()),
                Arena = new ArenaRules((DuelStartingPlayer)r.ReadByte(), r.ReadByte())
            };
            var goal = (RaceGoal)r.ReadByte();
            var target = r.ReadByte();
            int seconds = r.ReadInt();
            if (seconds < 0 || seconds > 3600) { Rules = null; return; }
            Rules = Rules with { Race = new RaceRules(goal, target, (ushort)seconds) };
            Recovery = r.ReadString();
            if (r.ReadByte() != 0xA8) Rules = null;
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
        public ulong Session => session;
        public bool Checkpoints { get; private set; }
        public bool Progressive { get; private set; }
        public bool NativeDuel { get; private set; }
        public byte HpMultiplier { get; private set; }
        public byte Preparation { get; private set; }
        public MatchRules Rules { get; private set; }
        internal Func<LobbyStep, ulong, string, string> RecoveryHandshake;
        private string recovery;
        public string Error { get; private set; }
        private bool offered;
        private bool disposed;
        public RaceLink Link { get; private set; }
        public bool Ready { get; private set; }
        public event Action Agreed;

        public RaceAgreement(INetGameService service, ulong peer, ulong hostSession, bool checkpoints = false,
            bool progressive = false, byte hpMultiplier = 1, bool nativeDuel = false, MatchRules rules = null, byte preparation = 0)
        {
            this.service = service ?? throw new ArgumentNullException(nameof(service));
            if (!Combat.PvpHealth.Valid(hpMultiplier)) throw new ArgumentOutOfRangeException(nameof(hpMultiplier));
            HpMultiplier = checkpoints || progressive ? hpMultiplier : (byte)1;
            Rules = rules ?? MatchRules.Default;
            if (!Rules.IsValid(checkpoints, progressive, nativeDuel) ||
                !ValidPreparation(progressive, nativeDuel, preparation))
                throw new ArgumentException("Invalid Versus match rules.");
            Preparation = preparation;
            Checkpoints = checkpoints;
            Progressive = progressive;
            if (nativeDuel && (!progressive || checkpoints || hpMultiplier != 1))
                throw new ArgumentException("Native duel requires unscaled Progressive Duel.");
            NativeDuel = nativeDuel;
            host = service.Type == NetGameType.Host;
            if ((!host && service.Type != NetGameType.Client) || host != (hostSession != 0) ||
                service.NetId == peer) throw new ArgumentException("Invalid race lobby.");
            this.peer = peer;
            session = hostSession;
            service.RegisterMessageHandler<RaceLobbyMessage>(Receive);
        }

        public void Invite()
        {
            if (!disposed && host && !Ready) Send(LobbyStep.Invite,session);
        }

        public void Announce()
        {
            if (disposed || host || Ready) throw new InvalidOperationException();
            Send(LobbyStep.Listening, 0);
        }

        private void Send(LobbyStep step, ulong id) =>
            service.SendMessage(new RaceLobbyMessage { Protocol = ProgressMessage.CurrentProtocol,
                Session = id, Step = step, Recovery = step == LobbyStep.Offer || step == LobbyStep.Accepted || step == LobbyStep.Begin ? recovery : "", Checkpoints = Checkpoints, Progressive = Progressive,
                NativeDuel = NativeDuel, HpMultiplier = HpMultiplier, Rules = Rules, Preparation = Preparation }, peer);

        private static bool ValidPreparation(bool progressive, bool nativeDuel, byte preparation) =>
            progressive && !nativeDuel ? preparation is >= 1 and <= 3 : preparation == 0;

        private bool Recover(RaceLobbyMessage message)
        {
            try
            {
                if (RecoveryHandshake == null && !string.IsNullOrEmpty(message.Recovery))
                    throw new InvalidOperationException("Recovery unavailable.");
                recovery = RecoveryHandshake?.Invoke(message.Step, session, message.Recovery);
                return true;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("[Spire Versus] Restore: " + ex.Message);
                Error = "Cannot restore · Check both saves, players and game versions";
                Send(LobbyStep.Rejected, session);
                return false;
            }
        }

        private void Receive(RaceLobbyMessage m, ulong sender)
        {
            if (disposed || sender != peer || Ready) return;
            if (m.Protocol != ProgressMessage.CurrentProtocol)
            {
                Error = "Versus version mismatch · Install the same mod on both devices";
                return;
            }
            if (m.Step == LobbyStep.Rejected && m.Session == session && session != 0)
            {
                Error = "Opponent could not restore this match";
                return;
            }
            if (m.Rules == null || !m.Rules.IsValid(m.Checkpoints, m.Progressive, m.NativeDuel) ||
                !ValidPreparation(m.Progressive, m.NativeDuel, m.Preparation))
            {
                Error = "Invalid Versus rules · Recreate the lobby";
                return;
            }
            if (m.Step != LobbyStep.Listening && (host || session != 0))
            {
                if (Preparation != m.Preparation)
                {
                    Error = "Versus deck preparation mismatch · Recreate the lobby";
                    return;
                }
                if (Rules != m.Rules) return;
            }
            if (m.NativeDuel && (!m.Progressive || m.Checkpoints || m.HpMultiplier != 1)) return;
            if (m.Step != LobbyStep.Listening && (host || session != 0) && m.NativeDuel != NativeDuel) return;
            if (!Combat.PvpHealth.Valid(m.HpMultiplier) || (!m.Checkpoints && !m.Progressive && m.HpMultiplier != 1)) return;
            if (m.Step != LobbyStep.Listening && (host || session != 0) && (Checkpoints != m.Checkpoints || Progressive != m.Progressive)) return;
            if (m.Step != LobbyStep.Listening && (host || session != 0) && HpMultiplier != m.HpMultiplier) return;
            if (!host && !Ready && session == 0 && m.Step == LobbyStep.Invite && m.Session != 0)
            {
                Announce();
                return;
            }
            if (host && m.Step == LobbyStep.Listening && m.Session == 0 && !Ready)
            {
                Link ??= new RaceLink(service, peer, session);
                if (!Recover(m)) return;
                offered = true;
                Send(LobbyStep.Offer, session);
            }
            else if (!host && m.Step == LobbyStep.Offer && m.Session != 0 && !Ready &&
                     (session == 0 || session == m.Session))
            {
                Checkpoints=m.Checkpoints; Progressive=m.Progressive; HpMultiplier = m.HpMultiplier;
                NativeDuel = m.NativeDuel;
                Rules = m.Rules;
                Preparation = m.Preparation;
                session = m.Session;
                Link ??= new RaceLink(service, peer, session);
                if (!Recover(m)) return;
                Send(LobbyStep.Accepted, session);
            }
            else if (!Ready && Link != null && m.Session == session &&
                     (host ? offered && m.Step == LobbyStep.Accepted : m.Step == LobbyStep.Begin))
            {
                if (!Recover(m)) return;
                if (host) Send(LobbyStep.Begin, session);
                Error = null;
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


