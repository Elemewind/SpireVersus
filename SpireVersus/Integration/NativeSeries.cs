using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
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
        private readonly CheckpointSeries series;
        private readonly int multiplier, seat;
        private readonly ProgressiveDuel preparation;
        private readonly CancellationTokenSource stop = new();
        private readonly Dictionary<(int, ArenaStep), TaskCompletionSource<CheckpointReady>> inbox = new();
        internal bool Switching => arena.Switching;
        internal bool InCombat => arena.InCombat;
        internal bool Stopped => stop.IsCancellationRequested;
        internal string Status { get; private set; }
        internal int RoundNumber => series.Winner >= 0 ? series.Round : series.Round + 1;
        internal string LivesDisplay => $"Lives   You {series.Lives(seat)}/3   Opponent {series.Lives(1-seat)}/3";

        internal NativeSeries(INetGameService net, ulong peer, RaceAgreement agreement, Control surface, RunState solo)
        {
            this.net = net;
            this.peer = peer;
            this.surface = surface;
            this.solo = solo;
            arena = new ArenaRun(solo);
            session = agreement.Session;
            multiplier = agreement.HpMultiplier;
            seat = net.Type == NetGameType.Host ? 0 : 1;
            series = new CheckpointSeries(3, (int)(session & 1));
            if (agreement.Progressive)
                preparation = new ProgressiveDuel(solo.Players.Single(), surface, text => Status = text);
            net.RegisterMessageHandler<CheckpointReady>(Receive);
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
            var reply = await pending.Task.WaitAsync(stop.Token);
            stop.Token.ThrowIfCancellationRequested();
            if (reply.Act != series.Act || reply.Final != series.Final || reply.Winner != winner ||
                (step == ArenaStep.Build ? reply.Roster.Length == 0 : !data.SequenceEqual(reply.Roster)))
                throw new InvalidOperationException($"Peers disagree at {step}, round {series.Round}.");
            return reply.Roster;
        }

        private async Task NextFrame()
        {
            await surface.ToSignal(surface.GetTree(), SceneTree.SignalName.ProcessFrame);
            stop.Token.ThrowIfCancellationRequested();
        }

        internal async Task Arrive(DuelPreparation mode = DuelPreparation.ChooseInLobby)
        {
            if (Stopped) return;
            try
            {
                await NextFrame();
                if (preparation != null)
                {
                    NMapScreen.Instance.SetTravelEnabled(false);
                    NMapScreen.Instance.Close(false);
                    await preparation.Prepare(mode);
                }
                do
                {
                    stop.Token.ThrowIfCancellationRequested();
                    int act = preparation == null ? solo.CurrentActIndex : series.Act;
                    bool final = preparation == null && act == solo.Acts.Count - 1;
                    if (!series.Ready(act, final, true)) throw new InvalidOperationException("Unexpected checkpoint.");
                    Status = "Waiting for opponent";
                    var local = CheckpointPlayer.Capture(solo.Players.Single());
                    byte[] mine = local.Export();
                    byte[] theirs = await Exchange(ArenaStep.Build, mine);
                    var remote = CheckpointPlayer.Import(theirs);
                    if (!series.Ready(act, final, false)) throw new InvalidOperationException("Duplicate checkpoint.");
                    byte[] digest = SHA256.HashData(seat == 0 ? mine : theirs)
                        .Concat(SHA256.HashData(seat == 0 ? theirs : mine)).ToArray();
                    do
                    {
                        await NextFrame();
                        Status = $"Loading duel {series.Round + 1}";
                        var result = new TaskCompletionSource<ulong>(TaskCreationOptions.RunContinuationsAsynchronously);
                        var state = arena.Bind(net, peer, local, remote, FormattableString.Invariant($"SV{session:X16}R{series.Round}"),
                            multiplier, series.Starter, winner => result.TrySetResult(winner));
                        await Exchange(ArenaStep.Armed, digest);
                        await arena.Enter(state);
                        stop.Token.ThrowIfCancellationRequested();
                        Status = $"Duel {series.Round + 1}";
                        ulong winner = await result.Task.WaitAsync(stop.Token);
                        Status = "Confirming duel result";
                        await Exchange(ArenaStep.Result, Array.Empty<byte>(), winner);
                        if (winner == 0) { Stop("PvP draw"); return; }
                        int winningSeat = winner == net.NetId ? seat : winner == peer ? 1-seat : -1;
                        int round = series.Round;
                        if (!series.Finish(act, round, winningSeat)) throw new InvalidOperationException("Invalid duel result.");
                        foreach (var step in Enum.GetValues<ArenaStep>()) inbox.Remove((round, step));
                        if (series.Winner >= 0)
                        {
                            Stop(series.Winner == seat ? "PvP victory" : "PvP defeat");
                            return;
                        }
                    } while (final);
                    await NextFrame();
                    Status = null;
                    await arena.Resume(preparation != null);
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
                Stop("Duel failed · Check game log");
                try { if (net.IsConnected) net.SendMessage(new CheckpointReady { Session = session, Abort = true }, peer); }
                catch (Exception sendError) { GD.PushError(sendError.ToString()); }
            }
        }

        internal void Stop(string reason)
        {
            if (Stopped) return;
            Status = reason;
            if (arena.InCombat) NativeDuel.InterruptRound();
            stop.Cancel();
            preparation?.Dispose();
            if (GodotObject.IsInstanceValid(surface))
            {
                var exit = VersusUi.Action(surface, "Main Menu", () => { _ = NGame.Instance.ReturnToMainMenuAfterRun(); });
                exit.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center, Control.LayoutPresetMode.KeepSize);
            }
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
