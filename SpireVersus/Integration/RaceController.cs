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
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.GodotExtensions;
using MegaCrit.Sts2.Core.Nodes.Screens.Blitz;
using MegaCrit.Sts2.Core.Nodes.Screens.CharacterSelect;
using MegaCrit.Sts2.Core.Runs;
using SpireVersus.Network;

namespace SpireVersus.Integration
{
    [ModInitializer(nameof(Initialize))]
    public static class RaceController
    {
        private const string ButtonScene = "res://scenes/ui/abandon_run_yes_button.tscn";
        private static StartRunLobby lobby;
        private static NPopupYesNoButton button;
        private static RaceAgreement agreement;
        private static NPopupYesNoButton pvpButton;
        private static ProgressiveDuel progressive;
        private static CheckpointSession checkpoints;
        private static NPopupYesNoButton healthButton;
        private static int selectedMode=-1;
        private static byte hpMultiplier = 1;
        private static Control checkpointSurface;
        private static bool passingAct;
        private static Task crossing;
        private static NPopupYesNoButton duelButton;
        private static DuelLink duel;
        private static QuickDuelPanel duelPanel;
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
            if (current == null || (current.NetService.Type != NetGameType.Host &&
                                    current.NetService.Type != NetGameType.Client)) return;
            if (lobby == current) return;
            Reset();
            lobby = current;
            selectedMode = VersusMenu.TakeMode();
            button = GD.Load<PackedScene>(ButtonScene).Instantiate<NPopupYesNoButton>();
            var option = button;
            option.Ready += () =>
            {
                option.DisconnectHotkeys();
                option.SetText("Race");
            };
            __instance.AddChild(option);
            button.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.KeepSize);
            button.Position -= new Vector2(0, 108);
            button.Released += _ => OptIn(false);
            pvpButton = GD.Load<PackedScene>(ButtonScene).Instantiate<NPopupYesNoButton>();
            var pvp = pvpButton;
            pvp.Ready += () => { pvp.DisconnectHotkeys(); pvp.SetText("PvP"); };
            __instance.AddChild(pvp);
            pvp.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.KeepSize);
            pvp.Position -= new Vector2(225,108);
            pvp.Released += _ => OptIn(true);
            hpMultiplier = 1;
            if (current.NetService.Type == NetGameType.Host)
            {
                var hp = GD.Load<PackedScene>(ButtonScene).Instantiate<NPopupYesNoButton>();
                healthButton = hp;
                hp.Ready += () => { hp.DisconnectHotkeys(); hp.SetText("PvP HP \u00d71"); };
                __instance.AddChild(hp);
                hp.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom,Control.LayoutPresetMode.KeepSize);
                hp.Position -= new Vector2(225,216);
                hp.Released += _ => {
                    if (agreement != null) return;
                    hpMultiplier = (byte)(hpMultiplier % 4 + 1);
                    hp.SetText($"PvP HP \u00d7{hpMultiplier}");
                };
            }
            duelButton = GD.Load<PackedScene>(ButtonScene).Instantiate<NPopupYesNoButton>();
            var quick = duelButton;
            quick.Ready += () => { quick.DisconnectHotkeys(); quick.SetText("Progressive Duel"); };
            __instance.AddChild(quick);
            quick.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.CenterBottom, Control.LayoutPresetMode.KeepSize);
            quick.Position -= new Vector2(-225,108);
            quick.Released += _ => OptIn(false,true);
        }

        private static void ToggleDuel(Control screen)
        {
            if (duel != null) { LeaveDuel(); return; }
            if (lobby == null || agreement != null || lobby.Players.Count != 2 ||
                lobby.Players.Any(p => p.isReady)) return;
            var net = lobby.NetService;
            opponent = lobby.Players.Single(p => p.id != net.NetId).id;
            ulong nonce;
            do { nonce = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8)); } while (nonce == 0);
            duel = new DuelLink(net, opponent, nonce, net.Type == NetGameType.Host ? QuickDuelPanel.NewMatch(lobby) : null);
            try
            {
                duelPanel = new QuickDuelPanel(screen, duel, button.GetNode<Label>("Visuals/Label"));
                duelPanel.CloseRequested += LeaveDuel;
                duel.PeerLeft += CloseDuel;
                duel.Join();
                retry = 1;
            }
            catch { CloseDuel(); throw; }
        }

        private static void LeaveDuel()
        {
            try { duel?.Leave(); }
            finally { CloseDuel(); }
        }

        private static void CloseDuel()
        {
            duelPanel?.Dispose();
            duelPanel = null;
            duel?.Dispose();
            duel = null;
        }

        private static void OptIn(bool pvp, bool direct = false)
        {
            if (duel != null || agreement != null || lobby == null || lobby.Players.Count != 2 || lobby.LocalPlayer.isReady) return;
            service = lobby.NetService;
            opponent = lobby.Players.Single(p => p.id != service.NetId).id;
            ulong session = 0;
            if (service.Type == NetGameType.Host)
                do { session = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8)); } while (session == 0);
            agreement = new RaceAgreement(service, opponent, session, pvp, direct,hpMultiplier);
            var selected = direct ? duelButton : pvp ? pvpButton : button;
            agreement.Agreed += () =>
            {
                if (agreement.Progressive) progressive = new ProgressiveDuel((Control)button.GetParent(),button.GetNode<Label>("Visuals/Label"),lobby,opponent,agreement.Session,agreement.HpMultiplier);
                else (agreement.Checkpoints ? pvpButton : button).SetText(agreement.Checkpoints ? "PvP ready" : "Race ready");
            };
            if (service.Type == NetGameType.Host) selected.SetText("Waiting");
            if (service.Type == NetGameType.Host) agreement.Invite();
            retry = 1;
        }

        private static void LobbyFrame(Control __instance, double delta)
        {
            if (lobby == null || ScreenLobby(__instance) != lobby || launching) return;
            bool two = lobby.Players.Count == 2;
            if (two && agreement == null && duel == null &&
                (selectedMode >= 0 || lobby.NetService.Type == NetGameType.Client))
                OptIn(selectedMode==2 || selectedMode==3,selectedMode==4);
            if (progressive != null)
            {
                if (!two || !lobby.Players.Any(p=>p.id==opponent)) progressive.Interrupt();
                else progressive.Tick(delta);
                return;
            }
            if (agreement != null && (!two || !lobby.Players.Any(p => p.id == opponent)))
            {
                agreement.Dispose();
                agreement = null;
                service = null;
                button.SetText("Race");
                pvpButton.SetText("PvP");
            }
            if (duel != null)
            {
                if (!two || !lobby.Players.Any(p => p.id == opponent)) CloseDuel();
                else if (!duel.Started && (retry -= delta) <= 0) { retry = 1; duel.Join(); }
            }
            bool duelEligible = two && agreement == null && !lobby.Players.Any(p => p.isReady);
            if (duelButton.IsEnabled != duelEligible) duelButton.SetEnabled(duelEligible);
            bool eligible = duel == null && two && !lobby.LocalPlayer.isReady;
            if (pvpButton.IsEnabled != eligible) pvpButton.SetEnabled(eligible);
            if (button.IsEnabled != eligible) button.SetEnabled(eligible);
            if (agreement != null && !agreement.Ready && service.Type == NetGameType.Host &&
                (retry -= delta) <= 0) { retry = 1; agreement.Invite(); }
        }

        private static bool CanEmbark(Control __instance) => lobby == null ||
            ScreenLobby(__instance) != lobby || (progressive == null && duel == null && (agreement == null || agreement.Ready || (agreement.Session==0 && lobby.NetService.Type==NetGameType.Client)));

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
            if (button == null || !GodotObject.IsInstanceValid(button) || button.GetParent() != __instance) return;
            if (!launching || disconnectSession || run == null) { Reset(); return; }
            // The screen has released its lobby. Only now may we tick the borrowed service.
            tree = __instance.GetTree();
            tree.ProcessFrame += Update;
            pumping = true;
            service.SetBufferMessages(false);
            overlay = new CanvasLayer { Layer = 8 };
            progress = (Label)button.GetNode<Label>("Visuals/Label").Duplicate(0);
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
            button.QueueFree();
            button = null;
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
            CloseDuel();
            if (GodotObject.IsInstanceValid(healthButton)) healthButton.QueueFree();
            healthButton=null;
            if (GodotObject.IsInstanceValid(pvpButton)) pvpButton.QueueFree();
            pvpButton = null;
            if (GodotObject.IsInstanceValid(duelButton)) duelButton.QueueFree();
            duelButton = null;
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
            if (GodotObject.IsInstanceValid(button)) button.QueueFree();
            lobby = null;
            button = null;
            service = null;
            agreement = null;
            tree = null;
            run = null;
            pumping = launching = false;
        }
    }
}











