using System;
using System.Collections.Generic;
using System.Linq;
using RandomNumberGenerator = System.Security.Cryptography.RandomNumberGenerator;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Multiplayer;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Modding;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Blitz;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Platform;
using SpireVersus.Network;

namespace SpireVersus.Integration
{
    [ModInitializer(nameof(Initialize))]
    public static class RaceController
    {
        private static StartRunLobby lobby;
        private static Control lobbyScreen;
        private static Control lobbyPanel;
        private static Label lobbyTitle, lobbyDetails;
        private static VersusHostOptions hostOptions;
        private static string lobbyAddress;
        private static (int Players, int Ready, bool Negotiated)? lastLobbyStatus;
        private static RaceAgreement agreement;
        private static ProgressiveDuel progressive;
        private static CheckpointSession checkpoints;
        private static Control checkpointSurface;
        private static bool passingAct;
        private static Task crossing;
        private static INetGameService service;
        private static ulong opponent;
        private static RunState run;
        private static bool launching, pumping;
        private static double retry;
        private static SceneTree tree;
        private static CanvasLayer overlay;
        private static Label progress;
        private static bool interrupted, reportedEnd;
        private static readonly object initializationLock = new();
        private static bool initialized;

        public static void Initialize()
        {
            lock (initializationLock)
            {
                if (initialized) return;
                try
                {
                    var patches = new StartupHooks(new Harmony("SpireVersus.Race"));
                    VersusMenu.RegisterHooks(patches);
                    NativeDuelEffects.RegisterHooks(patches);
                    foreach (var screen in new[] { typeof(NCharacterSelectScreen), typeof(NBlitzScreen) })
                    {
                        Register(screen, "AfterInitialized", nameof(ShowOption), false);
                        Register(screen, "_Process", nameof(LobbyFrame), false, typeof(double));
                        Register(screen, "CleanUpLobby", nameof(LobbyClosed), false, typeof(bool), typeof(NetError));
                        Register(screen, "OnEmbarkPressed", nameof(CanEmbark), true, typeof(NButton));
                    }
                    Register(typeof(NGame), nameof(NGame.StartNewMultiplayerRun), nameof(Launch), true,
                        typeof(List<Player>), typeof(StartRunLobby), typeof(bool), typeof(IReadOnlyList<ActModel>),
                        typeof(IReadOnlyList<ModifierModel>), typeof(string), typeof(int), typeof(DateTimeOffset?));
                    Register(typeof(RunManager), "CleanUp", nameof(RunClosed), false, typeof(bool));
                    Register(typeof(RunManager), "EnterNextAct", nameof(EnterNextAct), true);
                    Register(typeof(RunManager), "OnEnded", nameof(Ended), true, typeof(bool));
                    patches.Apply();
                    initialized = true;

                    void Register(Type type, string method, string callback, bool prefix, params Type[] parameters) =>
                        patches.Add(StartupHooks.RequireDeclared(type, method, parameters), typeof(RaceController), callback, prefix);
                }
                catch (Exception error)
                {
                    Console.Error.WriteLine($"[Spire Versus] Startup failed. Verify STS2 v0.114.0 (a7b9a9c0) and include this error in the test report.\n{error}");
                    throw;
                }
                Console.WriteLine("[Spire Versus] Startup complete. Menu, lobby, run and duel hooks installed.");
            }
        }

        private static StartRunLobby ScreenLobby(Control screen) => screen is NBlitzScreen blitz
            ? blitz.Lobby : ((NCharacterSelectScreen)screen).Lobby;

        private static void ShowOption(Control __instance)
        {
            var current = ScreenLobby(__instance);
            if (current == null || current == lobby ||
                current.NetService.Type is not (NetGameType.Host or NetGameType.Client)) return;

            // A native host only enters Versus through the dedicated Create Lobby action.
            // Guests listen for an invite without changing the ordinary co-op lobby UI.
            var options = current.NetService.Type == NetGameType.Host ? VersusMenu.TakeHostOptions() : null;
            Reset();
            if (current.NetService.Type == NetGameType.Host && options == null) return;

            lobby = current;
            lobbyScreen = __instance;
            hostOptions = options;
            if (hostOptions?.Transport == VersusTransport.Lan)
                lobbyAddress = VersusLanHost.AddressText();
            RefreshLobby();
        }

        private static void ShowLobbyPanel()
        {
            if (lobbyPanel != null) return;
            lobbyPanel = VersusUi.Parchment();
            lobbyPanel.Name = "SpireVersusLobbyInfo";
            lobbyScreen.AddChild(lobbyPanel);
            lobbyPanel.AnchorLeft = .32f;
            lobbyPanel.AnchorRight = .68f;
            lobbyPanel.OffsetTop = 42;
            lobbyPanel.OffsetBottom = 42;
            var content = VersusUi.Column(3);
            content.MouseFilter = Control.MouseFilterEnum.Ignore;
            lobbyPanel.AddChild(content);
            lobbyTitle = VersusUi.Text("", 29, true);
            lobbyDetails = VersusUi.Text("", 21);
            lobbyTitle.HorizontalAlignment = lobbyDetails.HorizontalAlignment = HorizontalAlignment.Center;
            content.AddChild(lobbyTitle);
            content.AddChild(lobbyDetails);
        }

        private static void RemoveLobbyPanel()
        {
            if (GodotObject.IsInstanceValid(lobbyPanel))
            {
                lobbyPanel.Hide();
                lobbyPanel.QueueFree();
            }
            lobbyPanel = null;
            lobbyTitle = lobbyDetails = null;
            lastLobbyStatus = null;
        }

        private static void RefreshLobby()
        {
            bool negotiated = agreement?.Ready == true;
            if (hostOptions == null && !negotiated)
            {
                RemoveLobbyPanel();
                return;
            }

            var status = (lobby.Players.Count, lobby.Players.Count(player => player.isReady), negotiated);
            if (lastLobbyStatus == status) return;
            lastLobbyStatus = status;
            ShowLobbyPanel();
            var mode = hostOptions?.Mode ?? VersusMode.FromLobby(lobby.GameMode, agreement.Checkpoints, agreement.Progressive);
            var hp = hostOptions?.HpMultiplier ?? agreement.HpMultiplier;
            bool lan = lobby.NetService.Platform == PlatformType.None;
            string connection = lan ? "LAN / Direct IP" : "Steam";
            if (lobbyAddress != null) connection += $" · Listening at {lobbyAddress}";
            string ready = negotiated ? (mode.Progressive ? "Duel ready" : mode.Checkpoints ? "PvP ready" : "Race ready")
                : status.Item1 < 2 ? "Waiting for opponent" : "Negotiating match";
            lobbyTitle.Text = mode.Title;
            lobbyDetails.Text = $"{connection}\n{status.Item1}/2 connected · {status.Item2}/2 ready · {ready}" +
                (mode.HasDuel ? $"\nDuel HP ×{hp}" : "");
        }

        private static void OptIn()
        {
            if (agreement != null || lobby.Players.Count != 2) return;
            service = lobby.NetService;
            opponent = lobby.Players.Single(p => p.id != service.NetId).id;
            ulong session = 0;
            if (service.Type == NetGameType.Host)
                do { session = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8)); } while (session == 0);
            agreement = new RaceAgreement(service, opponent, session, hostOptions?.Mode.Checkpoints == true,
                hostOptions?.Mode.Progressive == true, hostOptions?.HpMultiplier ?? 1);
            agreement.Agreed += () =>
            {
                RefreshLobby();
                if (agreement.Progressive)
                    progressive = new ProgressiveDuel(lobbyScreen, lobbyDetails, lobby, opponent, agreement.Session,
                        agreement.HpMultiplier, hostOptions?.Preparation ?? DuelPreparation.ChooseInLobby);
            };
            if (service.Type == NetGameType.Host) agreement.Invite();
            retry = 1;
        }

        private static void LobbyFrame(Control __instance, double delta)
        {
            if (lobby == null || lobbyScreen != __instance || ScreenLobby(__instance) != lobby || launching) return;
            bool two = lobby.Players.Count == 2;
            if (progressive != null)
            {
                if (!two || !lobby.Players.Any(p => p.id == opponent)) progressive.Interrupt();
                else progressive.Tick(delta);
                return;
            }
            if (agreement != null && (!two || !lobby.Players.Any(p => p.id == opponent)))
            {
                agreement.Dispose();
                agreement = null;
                service = null;
            }
            if (two && agreement == null) OptIn();
            if (agreement != null && !agreement.Ready && service.Type == NetGameType.Host &&
                (retry -= delta) <= 0) { retry = 1; agreement.Invite(); }
            RefreshLobby();
        }

        private static bool CanEmbark(Control __instance)
        {
            if (lobby == null || lobbyScreen != __instance || ScreenLobby(__instance) != lobby) return true;
            if (hostOptions != null) return !hostOptions.Mode.Progressive && agreement?.Ready == true;
            return progressive == null && (agreement == null || agreement.Ready || agreement.Session == 0);
        }

        private static bool Launch(NGame __instance, List<Player> players, StartRunLobby lobby,
            IReadOnlyList<ActModel> acts, IReadOnlyList<ModifierModel> modifiers, string seed,
            int ascensionLevel, ref Task<RunState> __result)
        {
            if (RaceController.lobby != lobby || agreement == null || (agreement.Session==0 && lobby.NetService.Type==NetGameType.Client)) return true;
            if (!agreement.Ready || players.Count != 2 || !players.Any(p => p.NetId == opponent))
                throw new InvalidOperationException("Race lobby changed before launch.");
            launching = true;
            __result = Start(__instance, players.Single(p => p.NetId == service.NetId),
                acts, modifiers, seed, lobby.GameMode, ascensionLevel);
            return false;
        }

        private static async Task<RunState> Start(NGame game, Player player, IReadOnlyList<ActModel> acts,
            IReadOnlyList<ModifierModel> modifiers, string seed, GameMode mode, int ascension)
        {
            try
            {
                run = await IndependentRun.Start(game, player, acts, modifiers, seed, mode, ascension);
                RunManager.Instance.RoomEntered += RoomEntered;
                return run;
            }
            catch { Reset(); throw; }
        }

        private static void LobbyClosed(Control __instance, bool disconnectSession)
        {
            if (lobbyScreen != __instance) return;
            if (!launching || disconnectSession || run == null) { Reset(); return; }
            // The screen has released its lobby. Only now may we tick the borrowed service.
            tree = __instance.GetTree();
            tree.ProcessFrame += Update;
            pumping = true;
            service.SetBufferMessages(false);
            overlay = new CanvasLayer { Layer = 8 };
            progress = VersusUi.Text("", 21);
            tree.Root.AddChild(overlay);
            overlay.AddChild(progress);
            progress.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.TopRight);
            progress.OffsetLeft = -380;
            progress.OffsetRight = -24;
            progress.OffsetTop = 80;
            progress.OffsetBottom = 130;
            progress.MouseFilter = Control.MouseFilterEnum.Ignore;
            agreement.Link.OpponentAdvanced += OnOpponent;
            agreement.Link.RaceEnded += OnResult;
            if (agreement.Checkpoints)
            {
                checkpointSurface = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
                overlay.AddChild(checkpointSurface);
                checkpointSurface.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                checkpoints = new CheckpointSession(service, opponent, agreement.Session, checkpointSurface, progress) { HpMultiplier=agreement.HpMultiplier };
            }
            service.Disconnected += OnDisconnect;
            if (service is INetHostGameService host) host.ClientDisconnected += OnPeerLeft;
            RefreshStatus();
            RemoveLobbyPanel();
            lobbyScreen = null;
            hostOptions = null;
            lobbyAddress = null;
            lobby = null;
            RoomEntered();
        }

        private static void OnOpponent(int act, int floor, RunStatus status) => RefreshStatus();
        private static void OnResult(ulong winner)
        {
            checkpoints?.Stop(winner == service.NetId ? "PvP victory" : "PvP defeat");
            RefreshStatus();
        }

        private static void RefreshStatus()
        {
            if (checkpoints?.Stopped == true) progress.Text = checkpoints.Status;
            else if (agreement.Link.Winner is ulong winner)
                progress.Text = winner == service.NetId ? "Race won" : "Race lost";
            else if (interrupted) progress.Text = "Race interrupted";
            else
            {
                var peer=agreement.Link;
                string detail=peer.OpponentRevision==0 ? "Opponent starting" :
                    $"Opponent {peer.OpponentCharacter}   {peer.OpponentHp}/{peer.OpponentMaxHp} HP   Act {peer.OpponentAct+1}   Floor {peer.OpponentFloor}   {peer.OpponentStatus}";
                progress.Text = checkpoints == null ? detail : $"{detail}\n{checkpoints.LivesDisplay}";
                if (checkpoints?.Status is string status && !status.StartsWith("Lives ",StringComparison.Ordinal))
                    progress.Text += "\n" + status;
            }
        }

        private static void OnPeerLeft(ulong peer, NetErrorInfo info)
        {
            if (peer == opponent) OnDisconnect(info);
        }

        private static void OnDisconnect(NetErrorInfo info)
        {
            interrupted = true;
            checkpoints?.Stop("PvP interrupted");
            RefreshStatus();
        }

        private static void Update()
        {
            if (interrupted) return;
            if (!service.IsConnected || agreement.Link.RequiresResync)
            {
                interrupted = true;
                checkpoints?.Stop("PvP interrupted");
                RefreshStatus();
                return;
            }
            service.Update();
            checkpoints?.Tick(tree.Root.GetProcessDeltaTime());
            if (checkpoints?.Status is string text && !progress.Text.Contains(text.StartsWith("Lives ",StringComparison.Ordinal) ? checkpoints.LivesDisplay : text)) RefreshStatus();
        }

        private static void RoomEntered()
        {
            if (pumping && !interrupted && service.IsConnected && !agreement.Link.RequiresResync &&
                run != null && !run.IsGameOver)
            {
                var player=run.Players[0];
                agreement.Link.Publish(run.CurrentActIndex,run.TotalFloor,RunStatus.Exploring,
                    player.Character.Id.Entry,player.Creature.CurrentHp,player.Creature.MaxHp);
            }
        }

        private static bool EnterNextAct(RunManager __instance, ref Task __result)
        {
            if (passingAct || checkpoints == null || run == null) return true;
            if (crossing == null || crossing.IsCompleted) crossing = CrossAct(__instance, checkpoints);
            __result = crossing;
            return false;
        }

        private static async Task CrossAct(RunManager manager, CheckpointSession session)
        {
            if (!await session.Arrive(run) || session != checkpoints) return;
            Task transition;
            passingAct = true;
            try { transition = manager.EnterNextAct(); }
            finally { passingAct = false; }
            await transition;
        }

        private static void Ended(bool isVictory)
        {
            if (!pumping || interrupted || reportedEnd || !service.IsConnected || agreement.Link.RequiresResync) return;
            if (checkpoints != null && isVictory) return;
            reportedEnd = true;
            agreement.Link.Publish(run.CurrentActIndex, run.TotalFloor,
                isVictory ? RunStatus.Finished : RunStatus.Defeated);
        }

        private static void RunClosed() { if (run != null) Reset(); }

        private static void Reset()
        {
            progressive?.Dispose(); progressive = null;
            checkpoints?.Dispose(); checkpoints = null; crossing = null; checkpointSurface = null;
            RemoveLobbyPanel();
            if (pumping)
            {
                tree.ProcessFrame -= Update;
                service.Disconnected -= OnDisconnect;
                if (service is INetHostGameService host) host.ClientDisconnected -= OnPeerLeft;
                agreement.Link.OpponentAdvanced -= OnOpponent;
                agreement.Link.RaceEnded -= OnResult;
            }
            if (GodotObject.IsInstanceValid(overlay)) overlay.QueueFree();
            progress = null;
            overlay = null;
            interrupted = reportedEnd = false;
            if (run != null) RunManager.Instance.RoomEntered -= RoomEntered;
            agreement?.Dispose();
            if (launching && service != null && service.IsConnected) service.Disconnect(NetError.Quit, false);
            lobby = null;
            lobbyScreen = null;
            hostOptions = null;
            lobbyAddress = null;
            service = null;
            agreement = null;
            tree = null;
            run = null;
            pumping = launching = false;
        }
    }
}











