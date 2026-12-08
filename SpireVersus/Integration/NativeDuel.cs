using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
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
    internal sealed class NativeDuel
    {
        private static NativeDuel current;
        private readonly INetGameService service;
        private readonly ulong opponent;
        private int nextSeat;
        private RunState run;
        private CombatState combat;
        private Player actor;
        private bool ended;
        private Action<ulong> completed;

        // Internal in 0.114.0. Resolve these at startup so an incompatible build fails before embark.
        private static readonly Type Turn = typeof(CombatManager).Assembly.GetType(
            "MegaCrit.Sts2.Core.Combat.CombatTurnState", true);
        private static readonly PropertyInfo TurnCombat = RequireProperty("State", typeof(CombatState));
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
        }

        private NativeDuel(INetGameService service, ulong opponent, ulong session)
        {
            this.service = service;
            this.opponent = opponent;
            nextSeat = (int)(session & 1);
        }

        internal static void Arm(INetGameService service, ulong opponent, ulong session)
        {
            if (current != null) throw new InvalidOperationException("A native duel is already active.");
            current = new NativeDuel(service, opponent, session);
        }

        internal static void Close() => current = null;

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

        private static void Position(List<NCreature> creatureNodes)
        {
            var duel = current;
            if (duel?.combat == null) return;
            foreach (var node in creatureNodes)
            {
                if (!InArena(node.Entity.CombatState) || Owner(node.Entity)?.NetId != duel.opponent) continue;
                var body = node.Visuals.GetCurrentBody();
                body.Scale = new Vector2(-Math.Abs(body.Scale.X), body.Scale.Y);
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
            if (!OurTurnState(turnState) || current.combat.CurrentSide != CombatSide.Player || current.ended) return;
            var duel = current;
            // The native single-participant path handles hand setup, readiness of nonparticipants
            // and end-of-turn pile processing. The engine clears the list before testing bonus turns.
            var participants = (List<Player>)Participants.GetValue(turnState);
            duel.ChooseActor(participants);
            Log.Info($"[Spire Versus] Native turn {duel.combat.RoundNumber}, actor {duel.actor.NetId}.");
        }

        private void ChooseActor(List<Player> participants)
        {
            // A vanilla bonus turn must not consume the opponent's next regular turn.
            if (participants.Count == 0)
            {
                participants.Add(run.Players[nextSeat]);
                nextSeat = 1 - nextSeat;
            }
            actor = participants[0];
        }

        private static bool AdvanceActor(Player ____player) =>
            current?.combat == null || !InArena(____player.Creature.CombatState) || ____player == current.actor;

        private static bool Allows(GameAction action, ulong sender)
        {
            var duel = current;
            if (duel?.combat == null) return true;
            if (action is not (PlayCardAction or UsePotionAction or EndPlayerTurnAction or UndoEndPlayerTurnAction))
                return true;
            return !duel.ended && duel.combat.CurrentSide == CombatSide.Player &&
                sender == duel.actor.NetId && action.OwnerId == sender;
        }

        private static bool LocalAction(GameAction action) => current == null || Allows(action, current.service.NetId);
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
            var alive = duel.run.Players.Where(p => p.Creature.IsAlive).ToArray();
            if (!duel.ended && alive.Length == 2) return true;
            if (!duel.ended && duel.completed != null)
            {
                duel.ended = true;
                ulong winner = alive.Length == 1 ? alive[0].NetId : 0;
                Callable.From(() =>
                {
                    if (current == duel) duel.completed(winner);
                }).CallDeferred();
            }
            else if (!duel.ended)
                duel.Finish(alive.Length == 0 ? "Draw" : alive[0].NetId == duel.service.NetId ? "Victory" : "Defeat");
            __result = Task.FromResult(true);
            return false;
        }

        private static void PeerLeft(ulong __0)
        {
            if (current?.opponent == __0 && current.completed == null) current.Finish("Opponent disconnected");
        }

        private void Finish(string result)
        {
            if (ended) return;
            ended = true;
            Log.Info($"[Spire Versus] Native duel ended. {result}.");
            Callable.From(() =>
            {
                if (current != this) return;
                var popup = NErrorPopup.Create("Spire Versus", result, false);
                popup.TreeExited += () =>
                {
                    if (current == this && !RunManager.Instance.IsCleaningUp)
                        _ = NGame.Instance.ReturnToMainMenuAfterRun();
                };
                NModalContainer.Instance.Add(popup);
            }).CallDeferred();
        }
    }
}
