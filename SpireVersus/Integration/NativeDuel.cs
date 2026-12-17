using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using SpireVersus.Network;
using System.Threading.Tasks;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Multiplayer.Game.Lobby;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace SpireVersus.Integration
{
    // One live native multiplayer run. No parallel card state, damage queue or UI simulation.
    internal sealed partial class NativeDuel
    {
        private static NativeDuel current;
        private readonly INetGameService service;
        private readonly ulong opponent;
        private MatchDetails starterDetails;
        private MatchFeedback starterFeedback;
        private CanvasLayer starterResultLayer, starterHudLayer;
        private long starterStarted;
        private int nextSeat;
        private RunState run;
        private CombatState combat;
        private Player actor;
        private bool ended;
        private object activeTurn;
        private Action<ulong> completed;
        private readonly Action<ulong?> roundEnded;
        private const string Mirrored = "spire_versus_mirrored";

        // Internal in 0.114.0. Resolve these at startup so an incompatible build fails before embark.
        private static readonly Type Turn = typeof(CombatManager).Assembly.GetType(
            "MegaCrit.Sts2.Core.Combat.CombatTurnState", true);
        private static readonly PropertyInfo TurnCombat = RequireProperty("State", typeof(CombatState));
        private static readonly MethodInfo CancelTurn = StartupHooks.RequireDeclared(Turn, "Cancel", Type.EmptyTypes);
        private static readonly PropertyInfo Participants = RequireProperty("PlayersTakingExtraTurn", typeof(List<Player>));
        private static readonly FieldInfo Monsters = AccessTools.DeclaredField(typeof(EncounterModel), "_monstersWithSlots");

        private static PropertyInfo RequireProperty(string name, Type expected)
        {
            var property = Turn.GetProperty(name);
            if (property?.PropertyType != expected) throw new MissingMemberException(Turn.FullName, name);
            return property;
        }

        internal static void RegisterHooks(StartupHooks hooks)
        {
            if (Monsters?.FieldType != typeof(IReadOnlyList<(MonsterModel, string)>))
                throw new MissingFieldException(typeof(EncounterModel).FullName, "_monstersWithSlots");
            void Add(Type type, string method, string patch, bool prefix = true) =>
                hooks.Add(StartupHooks.RequireDeclared(type, method, _ => true), typeof(NativeDuel), patch, prefix);

            Add(typeof(MegaCrit.Sts2.Core.Nodes.Multiplayer.NRemoteMouseCursorContainer), "UpdateCursorVisibility", nameof(CursorVisibility), false);
            Add(typeof(MegaCrit.Sts2.Core.Nodes.Multiplayer.NRemoteMouseCursorContainer), "AddCursor", nameof(CursorVisibility), false);
            Add(typeof(PotionModel), "EnqueueManualUse", nameof(AllowManualPotion));
            Add(typeof(MegaCrit.Sts2.Core.Models.Potions.FairyInABottle), "ShouldDie", nameof(FairyDeath), false);
            Add(typeof(PlayerCombatState), "ResetEnergy", nameof(BonusEnergy), false);
            Add(typeof(PlayerCombatState), "AddMaxEnergyToCurrent", nameof(BonusEnergy), false);
            RegisterPowerTimingHooks(hooks);
            Add(typeof(RunManager), "SetUpNewMultiplayer", nameof(BindRun));
            Add(typeof(RunManager), "CreateRoom", nameof(CreateArena));
            Add(typeof(RunManager), "RemotePlayerDisconnected", nameof(PeerLeft), false);
            Add(typeof(NCombatRoom), "PositionPlayersAndPets", nameof(Position), false);
            Add(typeof(CombatState), "GetOpponentsOf", nameof(Opponents));
            Add(typeof(CombatState), "GetTeammatesOf", nameof(Teammates));
            Add(typeof(CombatState), "get_HittableEnemies", nameof(Hittable));
            Add(typeof(CardModel), "IsValidTarget", nameof(CardTarget));
            Add(typeof(PotionModel), "IsValidTarget", nameof(PotionTarget));
            Add(typeof(NTargetManager), "AllowedToTargetCreature", nameof(PointerTarget));
            Add(typeof(CombatManager), "StartTurn", nameof(SelectActor));
            Add(typeof(PlayerCombatState), "IncrementTurnNumber", nameof(AdvanceActor));
            Add(typeof(ActionQueueSynchronizer), "RequestEnqueue", nameof(LocalAction));
            Add(typeof(ActionQueueSynchronizer), "EnqueueAction", nameof(HostAction));
            Add(typeof(CombatManager), "IsCombatEnding", nameof(KeepArenaOpen));
            hooks.Add(StartupHooks.RequireDeclared(typeof(CombatManager), "CheckWinCondition", Turn),
                typeof(NativeDuel), nameof(CheckOutcome), true);
            RegisterConditionalCardHooks(hooks);
        }

        private NativeDuel(INetGameService service, ulong opponent, ulong session)
        {
            this.service = service;
            this.opponent = opponent;
            nextSeat = (int)(session & 1);
            roundEnded = winner => Callable.From(() =>
            {
                if (current != this) return;
                Log.Info($"[Spire Versus] Native duel turn loop stopped. Winner {winner?.ToString() ?? "draw"}.");
                if (completed != null) completed(winner ?? 0);
                else ShowResult(winner == null ? MatchOutcome.Draw :
                    winner == service.NetId ? MatchOutcome.Victory : MatchOutcome.Defeat);
            }).CallDeferred();
        }

        internal static void Arm(INetGameService service, ulong opponent, ulong session, MatchDetails details = null)
        {
            if (current != null) throw new InvalidOperationException("A native duel is already active.");
            current = new NativeDuel(service, opponent, session)
            {
                rules = details?.Rules ?? RaceController.ActiveRules,
                starterDetails = details,
                starterStarted = details != null ? Stopwatch.GetTimestamp() : 0
            };
            if (current.rules.TurnSeconds > 0) service.RegisterMessageHandler<TurnClockMessage>(current.ReceiveClock);
        }

        internal static void Close()
        {
            var duel = current;
            current = null;
            duel?.StopClock();
            duel?.starterFeedback?.Dispose();
            if (GodotObject.IsInstanceValid(duel?.starterResultLayer)) duel.starterResultLayer.QueueFree();
        }

        internal static void BeginRound(INetGameService service, ulong opponent, int starter,
            RunState run, Action<ulong> completed)
        {
            Arm(service, opponent, (ulong)starter);
            current.run = run;
            current.completed = completed;
        }

        private static void BindRun(RunState state, StartRunLobby lobby)
        {
            var duel = current;
            if (duel == null || duel.service != lobby.NetService) return;
            if (state.Players.Count != 2 || !state.Players.Any(p => p.NetId == duel.opponent) ||
                !state.Players.Any(p => p.NetId == duel.service.NetId))
                throw new InvalidOperationException("Native duel roster changed during launch.");
            duel.run = state;
            // Use the normal starting coordinate, room history, loading barrier and combat sync.
            state.ExtraFields.StartedWithNeow = true;
            Log.Info("[Spire Versus] Native duel bound to multiplayer run.");
        }

        private static bool CreateArena(RunManager __instance, ref AbstractRoom __result)
        {
            var duel = current;
            if (duel?.run == null || __instance.DebugOnlyGetState() != duel.run || duel.combat != null) return true;
            // Keep a real mutable encounter for background, assets, history and model identity.
            var encounter = duel.run.Act.PullNextEncounter(RoomType.Monster).ToMutable();
            Monsters.SetValue(encounter, Array.Empty<(MonsterModel, string)>());
            var room = new CombatRoom(encounter, duel.run);
            duel.combat = room.CombatState;
            duel.actor = duel.run.Players[duel.nextSeat];
            __result = room;
            Log.Info($"[Spire Versus] Native arena created. Starter seat {duel.nextSeat}.");
            return false;
        }

        private static Player Owner(Creature creature) => creature.Player ?? creature.PetOwner;

        private static bool InArena(ICombatState state) => state != null && ReferenceEquals(current?.combat, state);

        private static void Position(NCombatRoom __instance, List<NCreature> creatureNodes)
        {
            var duel = current;
            if (duel?.combat == null) return;
            duel.StartClock(__instance);
            if (duel.completed == null && __instance.GetNodeOrNull<CanvasLayer>("SpireVersusStarterHud") == null)
            {
                var layer = new CanvasLayer { Name = "SpireVersusStarterHud", Layer = 8 };
                duel.starterHudLayer = layer;
                __instance.AddChild(layer);
                var hud = new MatchHud(layer, duel.starterDetails);
                var tree = __instance.GetTree();
                string previous = null;
                bool wasConnected = false;
                void UpdateHud()
                {
                    string caption = duel.ended ? "Fight over" : TurnCaption ?? "Starting duel";
                    bool connected = duel.service.IsConnected;
                    if (caption == previous && connected == wasConnected) return;
                    previous = caption;
                    wasConnected = connected;
                    hud.Display(new HudState("Starter fight", caption, Connection: connected ? "Connected" : "Disconnected"));
                }
                tree.ProcessFrame += UpdateHud;
                layer.TreeExiting += () => tree.ProcessFrame -= UpdateHud;
                UpdateHud();
            }
            foreach (var node in creatureNodes)
            {
                if (!InArena(node.Entity.CombatState) || Owner(node.Entity)?.NetId != duel.opponent) continue;
                // Flip the visual parent once. Replacement bodies, layered skins and animations
                // inherit its transform while health bars and the creature hitbox stay upright.
                var visuals = node.Visuals;
                if (GodotObject.IsInstanceValid(visuals) && !visuals.HasMeta(Mirrored))
                {
                    visuals.Transform = MirrorVisuals(visuals.Transform);
                    visuals.SetMeta(Mirrored, true);
                }
                // Mirror only the presentation. Combat IDs and player order must match on both peers.
                var point = node.GetGlobalTransformWithCanvas().Origin;
                var width = node.GetViewportRect().Size.X;
                if (point.X < width / 2)
                {
                    var parent = node.GetParent<CanvasItem>().GetGlobalTransformWithCanvas();
                    node.Position = parent.AffineInverse() * new Vector2(width - point.X, point.Y);
                }
            }
        }

        internal static Transform2D MirrorVisuals(Transform2D authored) =>
            new(new Vector2(-authored.X.X, authored.X.Y), new Vector2(-authored.Y.X, authored.Y.Y), authored.Origin);

        internal static string TurnCaption
        {
            get
            {
                var duel = current;
                if (duel?.actor == null || duel.activeTurn == null || duel.ended) return null;
                if (duel.combat.CurrentSide != CombatSide.Player) return "Resolving turn";
                string turn = duel.actor.NetId == duel.opponent ? "Opponent’s turn" : "Your turn";
                return duel.rules?.TurnSeconds > 0 && duel.secondsLeft >= 0 ? $"{turn} · {duel.secondsLeft}s" : turn;
            }
        }

        private static bool Opponents(CombatState __instance, Creature creature, ref IReadOnlyList<Creature> __result)
        {
            if (!InArena(__instance) || Owner(creature) == null) return true;
            __result = __instance.Creatures.Where(c => c.IsPlayer && c.Player != Owner(creature)).ToArray();
            return false;
        }

        private static bool Teammates(CombatState __instance, Creature creature, ref IReadOnlyList<Creature> __result)
        {
            if (!InArena(__instance) || Owner(creature) == null) return true;
            __result = __instance.Creatures.Where(c => Owner(c) == Owner(creature)).ToArray();
            return false;
        }

        private static bool Hittable(CombatState __instance, ref IReadOnlyList<Creature> __result)
        {
            if (!InArena(__instance)) return true;
            __result = __instance.GetOpponentsOf(current.actor.Creature).Where(c => c.IsHittable).ToArray();
            return false;
        }

        private static bool Validate(Player owner, TargetType type, Creature target, ref bool result)
        {
            if (owner == null || !InArena(owner.Creature.CombatState)) return true;
            if (type == TargetType.AnyEnemy)
                result = target != null && InArena(target.CombatState) && target.IsPlayer &&
                    target.Player != owner && target.IsHittable;
            else if (type == TargetType.AnyAlly)
                result = target != null && InArena(target.CombatState) && Owner(target) == owner && target.IsAlive;
            else return true;
            return false;
        }

        private static bool CardTarget(CardModel __instance, Creature target, ref bool __result) =>
            current?.combat == null || Validate(__instance.Owner, __instance.TargetType, target, ref __result);

        private static bool PotionTarget(PotionModel __instance, Creature target, ref bool __result) =>
            current?.combat == null || Validate(__instance.Owner, __instance.TargetType, target, ref __result);

        private static bool PointerTarget(Creature creature, TargetType ____validTargetsType, ref bool __result)
        {
            if (!InArena(creature.CombatState)) return true;
            var me = current.run.Players.Single(p => p.NetId == current.service.NetId);
            return Validate(me, ____validTargetsType, creature, ref __result);
        }

        private static bool OurTurnState(object turnState) =>
            current?.combat != null && turnState != null && ReferenceEquals(TurnCombat.GetValue(turnState), current.combat);

        private static void SelectActor(object turnState)
        {
            if (!OurTurnState(turnState)) return;
            current.activeTurn = turnState;
            if (current.ended) { CancelTurn.Invoke(turnState, null); return; }
            if (current.combat.CurrentSide != CombatSide.Player) return;
            var duel = current;
            // The native single-participant path handles hand setup, readiness of nonparticipants
            // and end-of-turn pile processing. The engine clears the list before testing bonus turns.
            var participants = (List<Player>)Participants.GetValue(turnState);
            // Resolve at the next regular turn boundary. Pending bonus turns still belong to the prior pair.
            if (participants.Count == 0 && duel.rules?.Arena.ReachedRoundLimit(duel.regularTurns) == true)
            {
                var alive = duel.run.Players.Where(p => p.Creature.IsAlive).ToArray();
                duel.StopTurns(turnState);
                duel.roundEnded(alive.Length == 1 ? alive[0].NetId : null);
                return;
            }
            duel.ChooseActor(participants);
            Log.Info($"[Spire Versus] Native turn {duel.combat.RoundNumber}, actor {duel.actor.NetId}.");
        }

        private int regularTurns;

        private void ChooseActor(List<Player> participants)
        {
            // A vanilla bonus turn must not consume the opponent's next regular turn.
            if (participants.Count == 0)
            {
                regularTurns++;
                participants.Add(run.Players[nextSeat]);
                nextSeat = 1 - nextSeat;
            }
            actor = participants[0];
            energyGranted = false;
            deadlineStart = 0;
            turnSerial++;
            secondsLeft = -1;
            endRequested = false;
        }

        private static bool AdvanceActor(Player ____player) =>
            current?.combat == null || !InArena(____player.Creature.CombatState) || ____player == current.actor;

        private static bool Allows(GameAction action, ulong sender)
        {
            var duel = current;
            if (duel?.combat == null) return true;
            if (action is not (PlayCardAction or UsePotionAction or EndPlayerTurnAction or UndoEndPlayerTurnAction))
                return true;
            if (action is UsePotionAction && duel.rules?.NoPotions == true) return false;

            return !duel.ended && duel.combat.CurrentSide == CombatSide.Player &&
                sender == duel.actor.NetId && action.OwnerId == sender;
        }

        private static bool LocalAction(GameAction action)
        {
            if (current == null) return true;
            // Reject an undo before it enters the queue. Received actions must never
            // be filtered according to when a clock packet reached this client.
            if (action is UndoEndPlayerTurnAction && current.rules?.TurnSeconds > 0 && current.secondsLeft == 0)
                return false;
            return Allows(action, current.service.NetId);
        }
        private static bool HostAction(GameAction action, ulong actionOwnerId) => Allows(action, actionOwnerId);

        private static bool KeepArenaOpen(object turnState, ref bool __result)
        {
            if (!OurTurnState(turnState)) return true;
            __result = current.ended;
            return false;
        }

        private static bool CheckOutcome(object turnState, ref Task<bool> __result)
        {
            if (!OurTurnState(turnState)) return true;
            var duel = current;
            if (!duel.ended)
            {
                var alive = duel.run.Players.Where(p => p.Creature.IsAlive).ToArray();
                if (alive.Length == 2) return true;
                // StartCombatInternal tests IsLive independently of CheckWinCondition's result.
                // Cancel also wakes pending turn signals before the deferred room handoff.
                duel.StopTurns(turnState);
                duel.roundEnded(alive.Length == 1 ? alive[0].NetId : null);
            }
            __result = Task.FromResult(true);
            return false;
        }

        private static void PeerLeft(ulong __0)
        {
            if (current?.opponent == __0 && current.completed == null) current.Finish("Opponent disconnected");
        }

        private void StopTurns(object turnState)
        {
            ended = true;
            if (turnState != null) CancelTurn.Invoke(turnState, null);
        }

        internal static void InterruptRound()
        {
            if (current != null && !current.ended) current.StopTurns(current.activeTurn);
        }

        private void Finish(string result)
        {
            if (ended) return;
            StopTurns(activeTurn);
            Callable.From(() => { if (current == this) ShowResult(MatchOutcome.Interrupted, result); }).CallDeferred();
        }

        private void ShowResult(MatchOutcome outcome, string note = null)
        {
            if (starterDetails == null || starterFeedback != null) return;
            if (GodotObject.IsInstanceValid(starterHudLayer)) starterHudLayer.Hide();
            Log.Info($"[Spire Versus] Native duel ended. {outcome}.");
            var tree = NGame.Instance.GetTree();
            starterResultLayer = new CanvasLayer { Layer = 8 };
            tree.Root.AddChild(starterResultLayer);
            var feedback = starterFeedback = new MatchFeedback(starterResultLayer);
            tree.ProcessFrame += feedback.Tick;
            starterResultLayer.TreeExiting += () => tree.ProcessFrame -= feedback.Tick;
            var local = new ResultPlayer(starterDetails.LocalCharacter.Title.GetFormattedText(),
                outcome == MatchOutcome.Victory ? "Rounds won  1" : "Rounds won  0");
            var rival = new ResultPlayer(starterDetails.Opponent.Title.GetFormattedText(),
                outcome == MatchOutcome.Defeat ? "Rounds won  1" : "Rounds won  0");
            feedback.End(new MatchResult(outcome, "Progressive Duel · Starter fight", local, rival,
                Stopwatch.GetElapsedTime(starterStarted), note));
            feedback.Tick();
        }
    }
}
