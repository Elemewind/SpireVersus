using System;
using System.Linq;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Runs;
using SpireVersus.Combat;
using SpireVersus.Network;

namespace SpireVersus.Integration
{
    internal sealed class CheckpointSession : IDisposable
    {
        private readonly INetGameService net;
        private readonly ulong peer, session;
        private readonly CheckpointSeries series;
        private readonly Control surface;
        private readonly Label label;
        private CheckpointPlayer local, remote;
        private DuelLink fight;
        private QuickDuelPanel panel;
        private TaskCompletionSource<bool> gate;
        private bool stopped, disposed;
        private double retry;
        private CheckpointReady? early;
        private int idleTurns, previousActive, previousHp;
        private bool roundScheduled;
        public string LivesDisplay => $"Lives {series.Lives(Host?0:1)}   Opponent {series.Lives(Host?1:0)}";
        public bool Stopped => stopped;
        public string Status { get; private set; }
        internal byte HpMultiplier { get; init; } = 1;
        private readonly bool progressive;
        private bool Host => net.Type == NetGameType.Host;

        public CheckpointSession(INetGameService net, ulong peer, ulong session, Control surface, Label label, bool progressive = false)
        {
            this.progressive = progressive;
            this.net = net; this.peer = peer; this.session = session;
            this.surface = surface; this.label = label;
            series = new CheckpointSeries(3,(int)(session & 1));
            net.RegisterMessageHandler<CheckpointReady>(Receive);
        }

        public int Stage => series.Act;
        public Task<bool> Arrive(RunState run) => Arrive(run.Players.Single(),run.CurrentActIndex,run.CurrentActIndex == run.Acts.Count-1);

        public Task<bool> Arrive(MegaCrit.Sts2.Core.Entities.Players.Player player, int act, bool final)
        {
            if (stopped) return Task.FromResult(false);
            if (gate != null) return gate.Task;
            if (!series.Ready(act,final,true)) { Stop("Checkpoint mismatch"); return Task.FromResult(false); }
            gate = new TaskCompletionSource<bool>();
            var waiting = gate.Task;
            try
            {
                local = CheckpointPlayer.Capture(player);
                Status = "Checkpoint · Waiting for opponent";
                net.SendMessage(new CheckpointReady { Session = session, Act = act, Final = final,
                    Roster = Host ? Array.Empty<byte>() : local.Export() },peer);
                StartIfReady();
            }
            catch (Exception e) { Abort(e); }
            return waiting;
        }

        private void Receive(CheckpointReady m, ulong sender)
        {
            if (stopped || sender != peer || m.Session != session) return;
            if (m.Abort) { Stop("Opponent ended the checkpoint"); return; }
            if (m.Act == series.Act+1 && !series.Final && roundScheduled) { early ??= m; return; }
            if ((m.Roster.Length > 0) != Host ||
                !series.Ready(m.Act,m.Final,false)) return;
            if (Host) remote = CheckpointPlayer.Import(m.Roster);
            StartIfReady();
        }

        private void StartIfReady()
        {
            if (!series.BothReady || gate == null || stopped || fight != null) return;
            try
            {
                ulong nonce = unchecked(session + (ulong)series.Round + 1);
                if (nonce == 0) nonce = ulong.MaxValue;
                QuickDuel game = null;
                if (Host)
                {
                    var effects = NativeDuelEffects.FromScaledCheckpoint(local, net.NetId, remote, peer,HpMultiplier);
                    game = new QuickDuel(new Random(),series.Starter,1,1,0,1,1,effects,effects);
                }
                fight = new DuelLink(net,peer,nonce,game,nonce);
                if (surface != null)
                {
                    panel = new QuickDuelPanel(surface,fight,label);
                    panel.CloseRequested += Forfeit;
                }
                fight.PeerLeft += OpponentLeft;
                idleTurns = 0;
                fight.Changed += Changed;
                Status = $"Lives {series.Lives(Host?0:1)} · Opponent {series.Lives(Host?1:0)}";
                fight.Join();
                retry = 1;
            }
            catch (Exception e) { Abort(e); }
        }

        private void Abort(Exception e)
        {
            GD.PushError(e.Message);
            try { if (net.IsConnected) net.SendMessage(new CheckpointReady { Session=session,Act=series.Act,Abort=true },peer); }
            finally { Stop("Checkpoint unavailable"); }
        }

        private void Changed()
        {
            if (fight.View.Winner >= 0) { roundScheduled = true; return; }
            var view = fight.View;
            int hp = view.Hp + view.OpponentHp;
            if (view.Sequence == 0 || hp != previousHp) idleTurns = 0;
            else if (view.Active != previousActive && ++idleTurns >= 200) ForfeitDraw();
            previousActive = view.Active;
            previousHp = hp;
        }

        public void Tick(double delta)
        {
            if (stopped || fight == null) return;
            if (!fight.Started && (retry -= delta) <= 0) { retry = 1; fight.Join(); }
            if (!roundScheduled) return;
            roundScheduled = false;
            int winner = fight.View.Winner;
            if (!series.Finish(series.Act,series.Round,winner)) return;
            CloseRound();
            if (series.Winner >= 0) { Stop(series.Winner == (Host?0:1) ? "PvP victory" : "PvP defeat"); return; }
            if (series.Final) { StartIfReady(); return; }
            Status = $"Lives {series.Lives(Host?0:1)} · Opponent {series.Lives(Host?1:0)}";
            var completed = gate;
            gate = null;
            local = remote = null;
            if (early is CheckpointReady future) { early = null; Receive(future,peer); }
            completed.TrySetResult(true);
        }

        private void Forfeit() { fight.Leave(); Stop("PvP match conceded"); }
        private void ForfeitDraw() => Stop("PvP draw · 200 turns without HP change");
        private void OpponentLeft() => Stop("Opponent left the duel");
        private void CloseRound()
        {
            panel?.Dispose(); panel = null;
            fight?.Dispose(); fight = null;
        }
        public void Stop(string reason)
        {
            if (stopped) return;
            stopped = true;
            Status = reason;
            CloseRound();
            gate?.TrySetResult(false);
            if (!disposed && surface != null && GodotObject.IsInstanceValid(surface))
            {
                var exit = GD.Load<PackedScene>("res://scenes/ui/abandon_run_yes_button.tscn").Instantiate<NPopupYesNoButton>();
                surface.AddChild(exit);
                exit.DisconnectHotkeys();
                exit.SetText("Main Menu");
                exit.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center,Control.LayoutPresetMode.KeepSize);
                exit.Released += _ => { exit.SetEnabled(false); var transition = progressive ? NGame.Instance.ReturnToMainMenu() : NGame.Instance.ReturnToMainMenuAfterRun(); };
            }
        }
        public void Dispose()
        {
            disposed = true;
            net.UnregisterMessageHandler<CheckpointReady>(Receive);
            Stop("PvP match ended");
        }
    }
}





