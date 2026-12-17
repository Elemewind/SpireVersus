using System;
using System.Collections.Generic;
using System.Diagnostics;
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
    public static partial class RaceController
    {
        private static StartRunLobby lobby;
        private static Control lobbyScreen;
        private static Label lobbyLabel;
        private static string displayedLobbyError;
        private static VersusHostOptions hostOptions;
        private static string lobbyAddress;
        private static RaceAgreement agreement;
        private static NativeSeries checkpoints;
        private static Control checkpointSurface;
        private static Task crossing;
        private static INetGameService service;
        private static ulong opponent;
        private static RunState run;
        private static bool launching, pumping;
        internal static bool IndependentSession => launching;
        internal static MatchRules ActiveRules => agreement?.Rules ?? MatchRules.Default;
        private static double retry;
        private static SceneTree tree;
        private static CanvasLayer overlay;
        private static MatchHud hud;
        private static MatchFeedback feedback;
        private static long matchStarted;
        private static MatchDetails details;
        private static bool displayedReady;
        private static string displayedTurn;
        private static string displayedStatus;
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
                    NativeDuel.RegisterHooks(patches);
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
                    Register(typeof(RunManager), "SetStartedWithNeowFlag", nameof(PreparationMap), false);
                    System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(ArenaRun).TypeHandle);
#if STS2_115
                    Register(typeof(RunManager), "RollRoomTypeFor", nameof(BeforeRoomRoll), true,
                        typeof(MegaCrit.Sts2.Core.Map.MapPointType), typeof(IEnumerable<MegaCrit.Sts2.Core.Rooms.RoomType>));
                    Register(typeof(MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu.NPauseMenu), "OnSaveAndQuitButtonPressed",
                        nameof(SaveAndQuit), true, typeof(NButton));
                    Register(typeof(MegaCrit.Sts2.Core.Nodes.Screens.PauseMenu.NPauseMenu), "OnSubmenuOpened",
                        nameof(ShowSave), false);
#endif
                    patches.Apply();
                    initialized = true;

                    void Register(Type type, string method, string callback, bool prefix, params Type[] parameters) =>
                        patches.Add(StartupHooks.RequireDeclared(type, method, parameters), typeof(RaceController), callback, prefix);
                }
                catch (Exception error)
                {
                    Console.Error.WriteLine($"[Spire Versus] Startup failed. Verify that the installed STS2 build matches this package and include this error in the test report.\n{error}");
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
            if (options?.CustomSeed is string seed)
                current.SetSeed(seed);
            if (current.NetService.Platform == PlatformType.None)
                lobbyAddress = current.NetService.Type == NetGameType.Host ? VersusLanHost.AddressText(1) : VersusDesktopJoin.HostAddress(current.NetService);
            RefreshLobby();
        }

        private static void RemoveLobbyLabel()
        {
            if (GodotObject.IsInstanceValid(lobbyLabel))
            {
                lobbyLabel.Hide();
                lobbyLabel.QueueFree();
            }
            lobbyLabel = null;
            displayedLobbyError = null;
        }

        private static void RefreshLobby()
        {
            if (hostOptions == null && agreement?.Ready != true && agreement?.Error == null)
            {
                RemoveLobbyLabel();
                return;
            }
            if (GodotObject.IsInstanceValid(lobbyLabel))
            {
                if (displayedLobbyError == agreement?.Error) return;
                RemoveLobbyLabel();
            }

            var mode = hostOptions?.Mode ?? VersusMode.FromLobby(lobby.GameMode, agreement.Checkpoints, agreement.Progressive);
            var hp = hostOptions?.HpMultiplier ?? agreement.HpMultiplier;
            bool lan = lobby.NetService.Platform == PlatformType.None;
            string caption = mode.LobbySummary(lan, hp, lobbyAddress, (hostOptions?.Rules ?? agreement.Rules).StartingLives);
            if (!mode.HasDuel) caption += "\n" + (hostOptions?.Rules ?? agreement.Rules).Race.Caption;
            if (hostOptions?.NativeDuel == true || agreement?.NativeDuel == true)
                caption = "Native duel · One fight · Vanilla HP\n" + (lan ? "LAN " + lobbyAddress : "Steam");
            else if (mode.Progressive)
                caption += $"\nDeck preparation · {hostOptions?.Preparation ?? (DuelPreparation)agreement.Preparation}";
#if STS2_115
            if (recovery?.Entry != null || hostOptions?.RestoreSlot != null)
                caption += "\nRestoring saved characters, Ascension and progress";
#endif
            displayedLobbyError = agreement?.Error;
            lobbyLabel = VersusUi.Text(displayedLobbyError ?? caption, 22);
            lobbyLabel.Name = "SpireVersusMatchSummary";
            lobbyLabel.HorizontalAlignment = HorizontalAlignment.Center;
            lobbyLabel.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, .85f));
            lobbyLabel.AddThemeConstantOverride("outline_size", 7);

            // Draw a short caption below the native act/Blitz heading without changing
            // the player roster, invite button or character selection layout.
            lobbyScreen.AddChild(lobbyLabel);
            lobbyLabel.AnchorLeft = .35f;
            lobbyLabel.AnchorRight = .65f;
            lobbyLabel.OffsetTop = 224;
            lobbyLabel.OffsetBottom = 224;
        }

        private static ulong NewSession()
        {
            ulong id;
            do { id = BitConverter.ToUInt64(RandomNumberGenerator.GetBytes(8)); } while (id == 0);
            return id;
        }

        private static void OptIn()
        {
            if (agreement != null || lobby.Players.Count != 2) return;
            service = lobby.NetService;
            opponent = lobby.Players.Single(p => p.id != service.NetId).id;
            ulong session = service.Type == NetGameType.Host ? NewSession() : 0;
            agreement = new RaceAgreement(service, opponent, session, hostOptions?.Mode.Checkpoints == true,
                hostOptions?.Mode.Progressive == true, hostOptions?.HpMultiplier ?? 1, hostOptions?.NativeDuel == true,
                hostOptions?.Rules, (byte)(hostOptions?.Preparation ?? DuelPreparation.None));
#if STS2_115
            recovery = new MatchRecovery(agreement, hostOptions?.RestoreSlot, service.Type == NetGameType.Host,
                service.Platform == PlatformType.None, service.NetId, opponent);
            agreement.RecoveryHandshake = recovery.Exchange;
#endif
            agreement.Agreed += RefreshLobby;
            if (service.Type == NetGameType.Host) agreement.Invite();
            retry = 1;
        }

        private static void LobbyFrame(Control __instance, double delta)
        {
            if (lobby == null || lobbyScreen != __instance || ScreenLobby(__instance) != lobby || launching) return;
            bool two = lobby.Players.Count == 2;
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
            if (agreement?.Error != null) return false;
            if (hostOptions != null) return agreement?.Ready == true;
            return agreement == null || agreement.Ready || agreement.Session == 0;
        }

        private static bool Launch(NGame __instance, List<Player> players, StartRunLobby lobby,
            IReadOnlyList<ActModel> acts, IReadOnlyList<ModifierModel> modifiers, string seed,
            int ascensionLevel, ref bool shouldSave, ref Task<RunState> __result)
        {
            if (RaceController.lobby != lobby || agreement == null || (agreement.Session==0 && lobby.NetService.Type==NetGameType.Client)) return true;
            if (!agreement.Ready || players.Count != 2 || !players.Any(p => p.NetId == opponent))
                throw new InvalidOperationException("Race lobby changed before launch.");
            var mode = VersusMode.FromLobby(lobby.GameMode, agreement.Checkpoints, agreement.Progressive);
            details = new MatchDetails(mode, service.Platform == PlatformType.None, lobbyAddress, players.Count,
                agreement.HpMultiplier, players.Single(p => p.NetId == service.NetId).Character,
                players.Single(p => p.NetId == opponent).Character, agreement.NativeDuel, agreement.Rules,
                (DuelPreparation)agreement.Preparation, mode.Progressive ? null : seed);
#if STS2_115
            if (recovery?.Entry is { } saved)
            {
                var setup = MatchRecovery.Setup(saved);
                bool host = service.Type == NetGameType.Host;
                var mine = ModelDb.AllCharacters.Single(c => c.Id.Entry == (host ? setup.HostCharacter : setup.GuestCharacter));
                var rival = ModelDb.AllCharacters.Single(c => c.Id.Entry == (host ? setup.GuestCharacter : setup.HostCharacter));
                details = details with { LocalCharacter = mine, Opponent = rival, Seed = mode.Progressive ? null : saved.Progress.Seed };
            }
#endif
            if (agreement.NativeDuel)
            {
                shouldSave = false;
                NativeDuel.Arm(service, opponent, agreement.Session, details);
                // The native multiplayer RunManager owns the service and pumps it from here.
                Reset();
                return true;
            }
            tree = __instance.GetTree();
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
#if STS2_115
                if (recovery?.Native != null)
                {
                    if (mode != recovery.Native.GameMode) throw new InvalidOperationException("Saved game mode mismatch.");
                    run = await ArenaRun.Restore(recovery.Native, recovery.Entry.Progress.Boundary is
                        Save.SaveBoundary.DuelStart or Save.SaveBoundary.BetweenRounds);
                }
                else
#endif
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
            // A vanilla lobby hands its input synchronizer to a shared run. Independent
            // runs instead own their own service, so release the outgoing lobby cursors.
            NGame.Instance.RemoteCursorContainer.Deinitialize();
            tree.ProcessFrame += Update;
            pumping = true;
            overlay = new CanvasLayer { Layer = 8 };
            tree.Root.AddChild(overlay);
            if (agreement.Checkpoints)
            {
                var mask = (byte)SpireVersus.Combat.CheckpointSeries.Reachable(agreement.Rules.CheckpointMask, run.Acts.Count);
                details = details with { Rules = agreement.Rules with { CheckpointMask = mask } };
            }
            hud = new MatchHud(overlay, details);
            feedback = new MatchFeedback(overlay, new MatchRematch(service, opponent, agreement.Session,
                details.Mode.GameMode, VersusSeed.ForRematch(hostOptions, details.Seed), Reset));
            matchStarted = Stopwatch.GetTimestamp();
            agreement.Link.OpponentAdvanced += OnOpponent;
            agreement.Link.RaceEnded += OnResult;
            if (agreement.Checkpoints || agreement.Progressive)
            {
                checkpointSurface = new Control { MouseFilter = Control.MouseFilterEnum.Ignore };
                overlay.AddChild(checkpointSurface);
                checkpointSurface.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
                checkpoints = new NativeSeries(service, opponent, agreement, checkpointSurface, run);
                checkpoints.Notice += feedback.Notice;
            }
            service.Disconnected += OnDisconnect;
            if (service is INetHostGameService host) host.ClientDisconnected += OnPeerLeft;
#if STS2_115
            BeginSaving();
#endif
            if (!details.Mode.HasDuel)
            {
                if (!agreement.Rules.Race.IsValid(run.Acts.Count))
                    Interrupt("Selected sprint act is unavailable in this run");
                else agreement.Link.Configure(agreement.Rules.Race, run.Acts.Count);
            }
            service.SetBufferMessages(false);
#if STS2_115
            if (recovery?.Entry?.Progress.Boundary == Save.SaveBoundary.BetweenRounds && !agreement.Progressive)
                crossing = RunManager.Instance.EnterAct(run.CurrentActIndex + 1, false);
            else if (recovery?.Entry?.Progress.Boundary == Save.SaveBoundary.DuelStart || agreement.Progressive)
#else
            if (agreement.Progressive)
#endif
                crossing = checkpoints.Arrive();
            RefreshStatus();
            RemoveLobbyLabel();
            lobbyScreen = null;
            hostOptions = null;
            lobbyAddress = null;
            lobby = null;
            RoomEntered();
        }

        private static void OnOpponent(int act, int floor, RunStatus status)
        {
            if (status == RunStatus.AtCheckpoint && checkpoints != null) feedback?.Notice("Opponent reached the checkpoint");
            else if (status == RunStatus.Finished) feedback?.Notice("Opponent finished the run");
            RefreshStatus();
        }
        private static void OnResult(ulong winner)
        {
            bool won = winner == service.NetId;
            var outcome = winner == 0 ? MatchOutcome.Draw : won ? MatchOutcome.Victory : MatchOutcome.Defeat;
            if (checkpoints != null) checkpoints.Stop(won ? "PvP victory" : "PvP defeat", outcome);
            else PresentResult(outcome);
            RefreshStatus();
        }

        private static void PresentResult(MatchOutcome outcome, string note = null)
        {
            if (feedback == null || feedback.HasResult || details == null) return;
#if STS2_115
            if (outcome != MatchOutcome.Interrupted && saves != null)
            {
                try { saves.Finish(); }
                catch (Exception e) { GD.PushError($"[Spire Versus] Could not retire save: {e}"); }
                saves = null;
            }
#endif
            string ownName = details.LocalCharacter.Title.GetFormattedText();
            string peerName = details.Opponent.Title.GetFormattedText();
            ResultPlayer own, rival;
            if (checkpoints != null)
            {
                int startingLives = agreement.Rules.StartingLives;
                own = ResultPlayer.Duel(ownName, startingLives - checkpoints.OpponentLives, checkpoints.LocalLives, startingLives);
                rival = ResultPlayer.Duel(peerName, startingLives - checkpoints.LocalLives, checkpoints.OpponentLives, startingLives);
            }
            else
            {
                var link = agreement.Link;
                var local = link.LocalProgress;
                own = ResultPlayer.Race(ownName, local.Status, local.Act, local.Floor, local.Revision > 0);
                rival = ResultPlayer.Race(peerName, link.OpponentStatus, link.OpponentAct, link.OpponentFloor,
                    link.OpponentRevision > 0);
                note ??= "Race progress at the last update";
            }
            feedback.End(new MatchResult(outcome, details.Mode.Title, own, rival, Stopwatch.GetElapsedTime(matchStarted), note));
        }

        private static void RefreshStatus()
        {
            if (hud == null) return;
            displayedStatus = checkpoints?.Status;
            displayedTurn = NativeDuel.TurnCaption;
            var peer = agreement.Link;
            displayedReady = checkpoints?.PeerReady == true;
            bool inDuel = checkpoints?.InCombat == true || agreement.Progressive;
            string title = inDuel ? $"Duel {checkpoints.RoundNumber}" : details.Mode.Title;
            bool connected = service.IsConnected && !interrupted;
            string connection = interrupted && agreement.Link.RequiresResync ? "Interrupted" : connected ? "Connected" : "Disconnected";
            string message;
            if (checkpoints?.Stopped == true) message = checkpoints.Status;
            else if (peer.Winner is ulong winner) message = winner == 0 ? "Race draw" : winner == service.NetId ? "Race won" : "Race lost";
            else if (interrupted) message = "Race interrupted";
            else if (displayedStatus == "Confirming duel result") message = displayedStatus;
            else if (checkpoints?.InCombat == true && displayedTurn != null) message = displayedTurn;
            else if (displayedStatus != null || agreement.Progressive) message = displayedStatus;
            else message = peer.OpponentRevision == 0 ? "Opponent starting" : HudState.Activity(peer.OpponentStatus);
            if (agreement.Progressive && checkpoints?.InCombat == false && displayedReady && checkpoints?.Stopped == false)
                message = string.IsNullOrEmpty(message) ? "Opponent ready" : message + "\nOpponent ready";
            bool exploration = !inDuel && peer.OpponentRevision > 0;
            hud.Display(new HudState(title, message,
                exploration ? $"Act {peer.OpponentAct + 1} · Floor {peer.OpponentFloor}" : null,
                exploration ? peer.OpponentHp : 0, exploration ? peer.OpponentMaxHp : 0,
                checkpoints?.LocalLives, checkpoints?.OpponentLives, connection));
        }

        private static void OnPeerLeft(ulong peer, NetErrorInfo info)
        {
            if (peer == opponent) OnDisconnect(info);
        }

        private static void OnDisconnect(NetErrorInfo info)
        {
            Interrupt("Connection lost · Match ended");
        }

        private static void Interrupt(string reason)
        {
#if STS2_115
            if (leavingSave) return;
#endif
            if (interrupted) return;
            interrupted = true;
            checkpoints?.Stop(reason);
            PresentResult(checkpoints?.Outcome ?? MatchOutcome.Interrupted, reason);
            RefreshStatus();
        }

        private static void Update()
        {
#if STS2_115
            saves?.Tick();
            if (leavingSave) return;
#endif
            NativeDuel.RefreshCursorPhase();
            if (checkpoints?.Stopped == true)
                PresentResult(checkpoints.Outcome, checkpoints.Outcome == MatchOutcome.Interrupted ? checkpoints.Status : null);
            feedback?.Tick();
            if (interrupted) return;
            if (!service.IsConnected || agreement.Link.RequiresResync)
            {
                Interrupt(agreement.Link.RequiresResync ? "Match interrupted · Progress out of sync" : "Connection lost · Match ended");
                return;
            }
            service.Update();
            if (!pumping || interrupted || agreement == null) return;
            if (checkpoints == null) agreement.Link.Tick(RunManager.Instance.RunTime);
            if (hud != null && checkpoints != null && (displayedStatus != checkpoints.Status || displayedTurn != NativeDuel.TurnCaption || displayedReady != checkpoints.PeerReady)) RefreshStatus();
        }

        private static void RoomEntered()
        {
            if (pumping && checkpoints?.InCombat != true && !agreement.Progressive && !interrupted && service.IsConnected && !agreement.Link.RequiresResync &&
                run != null && !run.IsGameOver)
            {
                var player=run.Players[0];
                agreement.Link.Publish(run.CurrentActIndex,run.TotalFloor,RunStatus.Exploring,
                    player.Character.Id.Entry,player.Creature.CurrentHp,player.Creature.MaxHp);
            }
        }

        private static void PreparationMap(RunManager __instance)
        {
            if (launching && agreement?.Progressive == true && !agreement.NativeDuel)
                __instance.DebugOnlyGetState().ExtraFields.StartedWithNeow = false;
        }

        private static bool EnterNextAct(RunManager __instance, ref Task __result)
        {
            if (run == null || __instance.DebugOnlyGetState() != run) return true;
            if (checkpoints == null)
            {
                if (!pumping || interrupted || agreement.Rules.Race.Goal != Combat.RaceGoal.ActSprint ||
                    agreement.Rules.Race.TargetAct != run.CurrentActIndex + 1) return true;
                if (!reportedEnd)
                {
                    reportedEnd = true;
                    agreement.Link.Publish(run.CurrentActIndex, run.TotalFloor, RunStatus.AtCheckpoint);
                }
                __result = Task.CompletedTask;
                return false;
            }
            if (!agreement.Progressive && !checkpoints.UsesCheckpoint(run.CurrentActIndex)) return true;
            if (!agreement.Progressive && (crossing == null || crossing.IsCompleted))
            {
                if (!interrupted && service.IsConnected && !agreement.Link.RequiresResync && agreement.Link.Winner == null)
                {
                    var player = run.Players[0];
                    agreement.Link.Publish(run.CurrentActIndex, run.TotalFloor, RunStatus.AtCheckpoint,
                        player.Character.Id.Entry, player.Creature.CurrentHp, player.Creature.MaxHp);
                }
                crossing = checkpoints.Arrive();
            }
            __result = Task.CompletedTask;
            return false;
        }

        private static void Ended(bool isVictory)
        {
            if (!pumping || interrupted || reportedEnd || !service.IsConnected || agreement.Link.RequiresResync) return;
            if (checkpoints != null && (isVictory || checkpoints.InCombat || agreement.Progressive)) return;
            reportedEnd = true;
            var player = run.Players[0];
            agreement.Link.Publish(run.CurrentActIndex, run.TotalFloor,
                isVictory ? RunStatus.Finished : RunStatus.Defeated, player.Character.Id.Entry,
                player.Creature.CurrentHp, player.Creature.MaxHp);
        }

        private static void RunClosed()
        {
            NativeDuel.Close();
            if (run != null && checkpoints?.Switching != true) Reset();
        }

        private static void Reset()
        {
#if STS2_115
            saves?.Dispose(); saves = null; recovery = null; setup = null; earlyRun = null; leavingSave = false;
#endif
            feedback?.Dispose();
            feedback = null;
            checkpoints?.Dispose(); checkpoints = null; crossing = null; checkpointSurface = null;
            RemoveLobbyLabel();
            if (pumping)
            {
                tree.ProcessFrame -= Update;
                service.Disconnected -= OnDisconnect;
                if (service is INetHostGameService host) host.ClientDisconnected -= OnPeerLeft;
                agreement.Link.OpponentAdvanced -= OnOpponent;
                agreement.Link.RaceEnded -= OnResult;
            }
            if (GodotObject.IsInstanceValid(overlay)) overlay.QueueFree();
            hud = null;
            details = null;
            displayedTurn = displayedStatus = null;
            overlay = null;
            interrupted = reportedEnd = false;
            if (run != null) RunManager.Instance.RoomEntered -= RoomEntered;
            agreement?.Dispose();
            if (launching && service != null && service.IsConnected && !MatchRematch.Retains(service)) service.Disconnect(NetError.Quit, false);
            lobby = null;
            lobbyScreen = null;
            hostOptions = null;
            lobbyAddress = null;
            service = null;
            agreement = null;
            tree = null;
            run = null;
            pumping = launching = false;
            NativeDuel.RefreshCursorPhase();
        }
    }
}











