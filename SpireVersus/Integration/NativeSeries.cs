using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using SpireVersus.Combat;
using SpireVersus.Network;

namespace SpireVersus.Integration
{
    internal sealed class NativeSeries : IDisposable
    {
        private readonly INetGameService net;
        private readonly ulong peer, session;
        private readonly Control surface;
        private readonly RunState solo;
        private readonly ArenaRun arena;
        private CheckpointSeries series;
        private readonly ArenaRules arenaRules;
        private ulong matchSeed;
        private readonly int multiplier, seat;
#if STS2_115
        internal SeriesCheckpoint Snapshot() => series.Capture(matchSeed);
        private byte[] restoredRoster;
        internal Save.SaveBoundary? ResumeAt { get; private set; }
        internal void Restore(MatchRecovery recovery)
        {
            if (recovery?.Series == null) return;
            series = CheckpointSeries.Restore(recovery.Series);
            matchSeed = recovery.Series.MatchSeed;
            restoredRoster = recovery.Roster;
            ResumeAt = recovery.Entry.Progress.Boundary;
        }
#endif
        private readonly ProgressiveDuel preparation;
        private readonly CancellationTokenSource stop = new();
        private readonly Dictionary<(int, ArenaStep), TaskCompletionSource<CheckpointReady>> inbox = new();
        internal bool Switching => arena.Switching;
        internal bool InCombat => arena.InCombat;
        internal bool UsesCheckpoint(int act) => series.Includes(act);
        internal bool Stopped => stop.IsCancellationRequested;
        internal string Status { get; private set; }
        internal MatchOutcome Outcome { get; private set; } = MatchOutcome.Interrupted;
        internal int RoundNumber => series.Winner >= 0 ? series.Round : series.Round + 1;
        internal int LocalLives => series.Lives(seat);
        internal int OpponentLives => series.Lives(1-seat);
        // Receive already filters sender and session. A buffered build can arrive before
        // the local deck is ready. Its header must still describe this exact checkpoint.
        internal bool PeerReady => !Stopped && !InCombat &&
            inbox.TryGetValue((series.Round, ArenaStep.Build), out var ready) &&
            ready.Task.IsCompletedSuccessfully &&
            IsReadyBuild(ready.Task.Result, series.Round, series.Act,
                series.LastSelected(series.Act));
        internal event Action<string> Notice;

        private static bool IsReadyBuild(CheckpointReady build, int round, int act, bool final) =>
            build.Step == ArenaStep.Build && !build.Abort && build.Round == round && build.Act == act &&
            build.Final == final && build.Winner == 0 && build.Roster is { Length: > 0 and <= CheckpointReady.MaxRosterBytes };

        internal NativeSeries(INetGameService net, ulong peer, RaceAgreement agreement, Control surface, RunState solo)
        {
            this.net = net;
            this.peer = peer;
            this.surface = surface;
            this.solo = solo;
            arena = new ArenaRun(solo);
            matchSeed = session = agreement.Session;
            arenaRules = agreement.Rules.Arena;
            multiplier = agreement.HpMultiplier;
            seat = net.Type == NetGameType.Host ? 0 : 1;
            int mask = agreement.Checkpoints ? CheckpointSeries.Reachable(agreement.Rules.CheckpointMask, solo.Acts.Count) : 0;
            bool unreachable = agreement.Checkpoints && mask == 0;
            series = new CheckpointSeries(agreement.Rules.StartingLives, (int)(session & 1), mask);
            if (agreement.Progressive)
                preparation = new ProgressiveDuel(solo.Players.Single(), surface, text => Status = text,
                    (DuelPreparation)agreement.Preparation, agreement.Rules.Progressive);
            net.RegisterMessageHandler<CheckpointReady>(Receive);
            if (unreachable) Stop("Match interrupted · No selected checkpoint exists in this run");
        }

        private TaskCompletionSource<CheckpointReady> Slot(int round, ArenaStep step)
        {
            if (!inbox.TryGetValue((round, step), out var slot))
                inbox[(round, step)] = slot = new(TaskCreationOptions.RunContinuationsAsynchronously);
            return slot;
        }

        private void Receive(CheckpointReady message, ulong sender)
        {
            if (Stopped || sender != peer || message.Session != session) return;
            if (message.Abort) { Stop("Opponent ended the checkpoint"); return; }
            if (message.Round < series.Round || message.Round > series.Round + 1 ||
                !Enum.IsDefined(message.Step)) return;
            Slot(message.Round, message.Step).TrySetResult(message);
        }

        private async Task<byte[]> Exchange(ArenaStep step, byte[] data, ulong winner = 0)
        {
            stop.Token.ThrowIfCancellationRequested();
            var pending = Slot(series.Round, step);
            net.SendMessage(new CheckpointReady { Session = session, Act = series.Act, Round = series.Round,
                Final = series.Final, Step = step, Winner = winner, Roster = data }, peer);
            // Build includes the opponent's independent run or deck selection.
            // Armed and Result acknowledge work that both simulations already started.
            var reply = await WaitForPeer(step, pending.Task, TimeSpan.FromSeconds(90), stop.Token);
            stop.Token.ThrowIfCancellationRequested();
            if (reply.Act != series.Act || reply.Final != series.Final || reply.Winner != winner ||
                (step == ArenaStep.Build ? reply.Roster.Length == 0 : !data.SequenceEqual(reply.Roster)))
                throw new InvalidOperationException($"Peers disagree at {step}, round {series.Round}.");
            return reply.Roster;
        }

        private static Task<CheckpointReady> WaitForPeer(ArenaStep step, Task<CheckpointReady> pending,
            TimeSpan timeout, CancellationToken token) => step == ArenaStep.Build
                ? pending.WaitAsync(token) : pending.WaitAsync(timeout, token);

        private async Task NextFrame()
        {
            await surface.ToSignal(surface.GetTree(), SceneTree.SignalName.ProcessFrame);
            stop.Token.ThrowIfCancellationRequested();
        }

        internal async Task Arrive()
        {
            if (Stopped) return;
            try
            {
                await NextFrame();
                if (preparation != null)
                {
                    NMapScreen.Instance.SetTravelEnabled(false);
                    NMapScreen.Instance.Close(false);
#if STS2_115
                    if (ResumeAt == Save.SaveBoundary.BetweenRounds) await preparation.Reward();
                    else if (ResumeAt != Save.SaveBoundary.DuelStart)
#endif
                    await preparation.Prepare();
                }
                do
                {
                    stop.Token.ThrowIfCancellationRequested();
                    int act = preparation == null ? solo.CurrentActIndex : series.Act;
                    bool final = series.LastSelected(act);
                    if (!series.Ready(act, final, true)) throw new InvalidOperationException("Unexpected checkpoint.");
                    Status = "Waiting for opponent";
#if STS2_115
                    var local = restoredRoster == null ? CheckpointPlayer.Capture(solo.Players.Single())
                        : CheckpointPlayer.Import(restoredRoster);
                    restoredRoster = null;
#else
                    var local = CheckpointPlayer.Capture(solo.Players.Single());
#endif
                    byte[] mine = local.Export();
                    byte[] theirs = await Exchange(ArenaStep.Build, mine);
                    var remote = CheckpointPlayer.Import(theirs);
                    if (!series.Ready(act, final, false)) throw new InvalidOperationException("Duplicate checkpoint.");
                    byte[] digest = SHA256.HashData(seat == 0 ? mine : theirs)
                        .Concat(SHA256.HashData(seat == 0 ? theirs : mine)).ToArray();
#if STS2_115
                    var native = RaceController.CaptureSolo();
#endif
                    do
                    {
                        await NextFrame();
#if STS2_115
                        if (ResumeAt != Save.SaveBoundary.DuelStart)
                            await RaceController.SaveRound(native, mine, new Save.SavedDuel(series.RoundSeed(matchSeed),
                                arenaRules.Starter(matchSeed, series.Round), digest), stop.Token);
                        ResumeAt = null;
#endif
                        Status = $"Loading duel {series.Round + 1}";
                        var result = new TaskCompletionSource<ulong>(TaskCreationOptions.RunContinuationsAsynchronously);
                        var state = await arena.Bind(net, peer, local, remote, series.RoundSeed(matchSeed),
                            multiplier, arenaRules.Starter(matchSeed, series.Round), winner => result.TrySetResult(winner), stop.Token);
                        await Exchange(ArenaStep.Armed, digest);
                        await arena.Enter(state, stop.Token);
                        stop.Token.ThrowIfCancellationRequested();
                        Status = $"Duel {series.Round + 1}";
                        Notice?.Invoke(Status);
                        ulong winner = await result.Task.WaitAsync(stop.Token);
                        Status = "Confirming duel result";
                        await Exchange(ArenaStep.Result, Array.Empty<byte>(), winner);
                        if (winner == 0) { Stop("PvP draw", MatchOutcome.Draw); return; }
                        int winningSeat = winner == net.NetId ? seat : winner == peer ? 1-seat : -1;
                        int round = series.Round;
                        if (!series.Finish(act, round, winningSeat)) throw new InvalidOperationException("Invalid duel result.");
                        foreach (var step in Enum.GetValues<ArenaStep>()) inbox.Remove((round, step));
                        if (series.Winner >= 0)
                        {
                            bool won = series.Winner == seat;
                            Stop(won ? "PvP victory" : "PvP defeat", won ? MatchOutcome.Victory : MatchOutcome.Defeat);
                            return;
                        }
                        Notice?.Invoke(winningSeat == seat ? "Duel won · Opponent lost a life" : "Duel lost · You lost a life");
                    } while (final);
                    await NextFrame();
                    Status = null;
#if STS2_115
                    await RaceController.SaveRound(native, null, null, stop.Token);
#endif
                    await arena.Resume(preparation != null, stop.Token);
                    stop.Token.ThrowIfCancellationRequested();
                    if (preparation == null) return;
                    await preparation.Reward();
                } while (!Stopped);
            }
            catch (OperationCanceledException) when (Stopped) { }
            catch (Exception error)
            {
                if (Stopped) return;
                GD.PushError($"[Spire Versus] Native round {series.Round} failed: {error}");
                Stop(error is TimeoutException ? "Checkpoint synchronization timed out" : "Duel failed · Check game log");
                try { if (net.IsConnected) net.SendMessage(new CheckpointReady { Session = session, Abort = true }, peer); }
                catch (Exception sendError) { GD.PushError(sendError.ToString()); }
            }
        }

        internal void Stop(string reason, MatchOutcome outcome = MatchOutcome.Interrupted)
        {
            if (Stopped) return;
            Status = reason;
            Outcome = outcome;
            if (arena.InCombat) NativeDuel.InterruptRound();
            stop.Cancel();
            preparation?.Dispose();
        }

        public void Dispose()
        {
            net.UnregisterMessageHandler<CheckpointReady>(Receive);
            stop.Cancel();
            preparation?.Dispose();
            arena.Dispose();
        }
    }
}
