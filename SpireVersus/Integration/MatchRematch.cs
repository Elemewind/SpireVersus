using System;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Godot;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Multiplayer.Connection;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Screens.Blitz;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Nodes.Screens.MainMenu;
using MegaCrit.Sts2.Core.Runs;
using SpireVersus.Network;

namespace SpireVersus.Integration
{
    internal sealed class MatchRematch : IDisposable, IClientConnectionInitializer
    {
        private readonly INetGameService net;
        private readonly ulong peer, session;
        private readonly GameMode mode;
        private readonly VersusHostOptions hostOptions;
        private readonly Action reset;
        private bool localVote, peerVote, declined, listening, disposed, queued, scheduled;
        internal bool Consented => queued && Available;
        private static MatchRematch handoff;
        internal static bool Retains(INetGameService service) => service != null && handoff?.net == service;

        private bool BeginHandoff()
        {
            if (handoff != null || !Consented) return false;
            handoff = this;
            return true;
        }

        private void EndHandoff()
        {
            if (handoff == this) handoff = null;
            Dispose();
        }

        internal MatchRematch(INetGameService net, ulong peer, ulong session, GameMode mode,
            VersusHostOptions hostOptions, Action reset)
        {
            this.net = net;
            this.peer = peer;
            this.session = session;
            this.mode = mode;
            this.hostOptions = hostOptions;
            this.reset = reset;
            net.RegisterMessageHandler<RematchMessage>(Receive);
        }

        internal bool Available => !disposed && !declined && net.IsConnected &&
            (net is not INetHostGameService host || (hostOptions != null && host.ConnectedPeers.Any(p => p.peerId == peer)));
        internal bool CanVote => Available && !localVote;
        internal string Caption => !Available ? "Rematch unavailable" :
            localVote ? (peerVote ? "Starting rematch" : "Waiting for opponent") :
            peerVote ? "Accept rematch" : "Rematch";

        private void Send(RematchStep step) =>
            net.SendMessage(new RematchMessage { Step = step, Session = session }, peer);

        internal void Vote()
        {
            if (!CanVote) return;
            try { Send(RematchStep.Vote); localVote = true; CheckConsent(); }
            catch (Exception error) { declined = true; GD.PushError($"[Spire Versus] Rematch vote failed: {error}"); }
        }

        internal void Decline()
        {
            if (!Available || Retains(net)) return;
            declined = true;
            try { Send(RematchStep.Decline); }
            catch (Exception error) { GD.PushError($"[Spire Versus] Rematch decline failed: {error}"); }
        }

        private void Receive(RematchMessage message, ulong sender)
        {
            if (disposed || declined || sender != peer || message.Session != session) return;
            switch (message.Step)
            {
                case RematchStep.Vote: peerVote = true; CheckConsent(); break;
                case RematchStep.Decline: declined = true; break;
                case RematchStep.ClientListening when net.Type == NetGameType.Host && localVote && peerVote:
                    listening = true;
                    break;
            }
        }

        private void CheckConsent()
        {
            if (!localVote || !peerVote || queued) return;
            queued = true;
        }

        internal void Tick()
        {
            if (!Consented || scheduled) return;
            scheduled = true;
            // Wait until both the native message bus and the match frame callback return.
            Callable.From(() => { if (Consented) _ = Handoff(); }).CallDeferred();
        }

        private async Task Handoff()
        {
            if (!BeginHandoff()) return;
            Control loading = null;
            bool transferred = false;
            try
            {
                var game = NGame.Instance;
                var tree = game.GetTree();
                // Dispose the old room's borrowed service and match handlers before
                // native CleanUp. Only the physical connection survives this boundary.
                reset();
                await game.ReturnToMainMenuAfterRun();
                var menu = game.MainMenu;
                menu.OpenMultiplayerSubmenu();
                var stack = menu.SubmenuStack;
                loading = GD.Load<PackedScene>("res://scenes/screens/main_menu/loading_overlay.tscn").Instantiate<Control>();
                menu.AddChild(loading);
                loading.Show();
                net.SetBufferMessages(false);
                net.SetGameLoading(false);
                if (net.Type == NetGameType.Host)
                {
                    var start = Stopwatch.GetTimestamp();
                    while (!listening)
                    {
                        if (!Available) throw new InvalidOperationException("Opponent left the rematch.");
                        if (Stopwatch.GetElapsedTime(start) >= TimeSpan.FromSeconds(45))
                            throw new TimeoutException("Opponent did not return to character selection.");
                        net.Update();
                        await menu.ToSignal(tree, SceneTree.SignalName.ProcessFrame);
                    }
                    if (!Available) throw new InvalidOperationException("Opponent left the rematch.");
                    VersusMenu.OpenRematchHost(hostOptions, net, stack);
                }
                else
                {
                    var flow = new JoinFlow((INetClientGameService)net, this);
                    flow.CancelToken.CancelAfter(TimeSpan.FromSeconds(45));
                    var joined = await flow.Begin(tree);
                    if (joined.isCustom || joined.gameMode != mode || !joined.joinResponse.HasValue)
                        throw new InvalidOperationException("The host did not open the expected fresh lobby.");
                    if (mode == GameMode.Blitz)
                    {
                        var screen = stack.GetSubmenuType<NBlitzScreen>();
                        screen.InitializeMultiplayerAsClient(net, joined.joinResponse.Value);
                        stack.Push(screen);
                    }
                    else
                    {
                        var screen = stack.GetSubmenuType<NCharacterSelectScreen>();
                        screen.InitializeMultiplayerAsClient(net, joined.joinResponse.Value);
                        stack.Push(screen);
                    }
                }
                transferred = true;
            }
            catch (Exception error)
            {
                GD.PushError($"[Spire Versus] Rematch handoff failed: {error}");
                if (NModalContainer.Instance is { OpenModal: null } modals)
                    modals.Add(NErrorPopup.Create("Rematch ended", "Could not reopen character selection. Create a new lobby to try again.", false));
            }
            finally
            {
                EndHandoff();
                if (!transferred && net.IsConnected) net.Disconnect(NetError.Quit, false);
                if (GodotObject.IsInstanceValid(loading)) loading.QueueFree();
            }
        }

        // JoinFlow has registered all native handlers before invoking its initializer.
        // Tell the host it can now admit this already-connected client.
        public MegaCrit.Sts2.Core.Platform.PlatformType Platform => net.Platform;
        public ulong? GetHostId() => peer;
        public Task<NetErrorInfo?> Connect(INetClientGameService client, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            if (client != net || !Available) throw new InvalidOperationException("The rematch connection was lost.");
            Send(RematchStep.ClientListening);
            return Task.FromResult<NetErrorInfo?>(null);
        }

        public void Dispose()
        {
            if (disposed || handoff == this) return;
            disposed = true;
            net.UnregisterMessageHandler<RematchMessage>(Receive);
        }
    }
}
