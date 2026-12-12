using System;
using System.Collections.Generic;
using System.Diagnostics;
using Godot;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.GameActions;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Potions;
using MegaCrit.Sts2.Core.Multiplayer.Game;
using MegaCrit.Sts2.Core.Nodes;
using MegaCrit.Sts2.Core.Nodes.CommonUi;
using MegaCrit.Sts2.Core.Nodes.Combat;
using MegaCrit.Sts2.Core.Nodes.Multiplayer;
using MegaCrit.Sts2.Core.Nodes.Rooms;
using MegaCrit.Sts2.Core.Nodes.Screens.Overlays;
using MegaCrit.Sts2.Core.Runs;
using SpireVersus.Network;

namespace SpireVersus.Integration
{
    internal sealed partial class NativeDuel
    {
        private MatchRules rules;
        private bool energyGranted, endRequested;
        private int turnSerial, secondsLeft = -1;
        private long deadlineStart;
        private TurnClockMessage clock;
        private SceneTree clockTree;
        private static bool hidden;
        private static bool HideCursors => RaceController.IndependentSession && !(current?.activeTurn != null && !current.ended);
        private static void CursorVisibility(List<NRemoteMouseCursor> ____cursors)
        {
            if (HideCursors) foreach (var cursor in ____cursors) cursor.Hide();
        }

        internal static void RefreshCursorPhase()
        {
            if (hidden == HideCursors) return;
            hidden = HideCursors;
            // Reapply native screen matching even when neither player moves the mouse.
            NGame.Instance?.RemoteCursorContainer?.ForceUpdateAllCursors();
        }

        private static bool AllowManualPotion(PotionModel __instance)
        {
            var duel = current;
            if (duel?.combat == null || !InArena(__instance.Owner?.Creature.CombatState)) return true;
            return !duel.ended && duel.rules?.NoPotions != true && __instance.Owner == duel.actor &&
                duel.combat.CurrentSide == CombatSide.Player;
        }

        private static void FairyDeath(FairyInABottle __instance, ref bool __result)
        {
            if (current?.rules?.NoPotions == true && InArena(__instance.Owner?.Creature.CombatState))
                __result = true;
        }

        private static void BonusEnergy(PlayerCombatState __instance, Player ____player)
        {
            var duel = current;
            if (duel?.rules?.ExtraEnergy is not > 0 || duel.energyGranted || duel.ended ||
                ____player != duel.actor || !InArena(____player.Creature.CombatState)) return;
            duel.energyGranted = true;
            __instance.GainEnergy(duel.rules.ExtraEnergy);
        }

        private void StartClock(NCombatRoom room)
        {
            if (rules.TurnSeconds == 0 || clockTree != null) return;
            clockTree = room.GetTree();
            clockTree.ProcessFrame += TickClock;
        }

        private void StopClock()
        {
            if (clockTree != null) clockTree.ProcessFrame -= TickClock;
            clockTree = null;
            if (rules.TurnSeconds > 0) service.UnregisterMessageHandler<TurnClockMessage>(ReceiveClock);
        }

        private void ReceiveClock(TurnClockMessage update, ulong sender)
        {
            if (run == null || service.Type != NetGameType.Client || sender != opponent ||
                !update.CanReplace(clock, run.Rng.Seed, turnSerial, rules.TurnSeconds)) return;
            clock = update;
        }

        private void TickClock()
        {
            if (current != this || ended || activeTurn == null || !service.IsConnected ||
                combat.CurrentSide != CombatSide.Player || actor.PlayerCombatState?.Phase != PlayerTurnPhase.Play) return;
            if (service.Type == NetGameType.Host)
            {
                if (deadlineStart == 0) deadlineStart = Stopwatch.GetTimestamp();
                int remaining = Math.Max(0, rules.TurnSeconds - (int)Stopwatch.GetElapsedTime(deadlineStart).TotalSeconds);
                if (secondsLeft != remaining)
                {
                    clock = new TurnClockMessage { Arena = run.Rng.Seed, Actor = actor.NetId, Turn = turnSerial, Seconds = (byte)remaining };
                    service.SendMessage(clock, opponent);
                }
            }
            if (clock.Turn != turnSerial || clock.Actor != actor.NetId) return;
            secondsLeft = clock.Seconds;
            if (secondsLeft != 0 || endRequested || actor.NetId != service.NetId) return;
            var manager = RunManager.Instance;
            var combatManager = CombatManager.Instance;
            var button = NCombatRoom.Instance?.Ui?.EndTurnButton;
            if (!GodotObject.IsInstanceValid(button) || !button.IsEnabled || !button.IsVisibleInTree() ||
                NModalContainer.Instance?.OpenModal != null || NOverlayStack.Instance?.Peek() != null ||
                combatManager.IsPaused || combatManager.PlayerActionsDisabled || combatManager.IsPlayerReadyToEndTurn(actor) ||
                !manager.ActionQueueSet.IsEmpty || manager.ActionQueueSet.ActionQueueIsPaused(actor.NetId) ||
                manager.ActionExecutor.IsPaused || manager.ActionExecutor.CurrentlyRunningAction != null ||
                !(bool)CanEnd.Invoke(button, null)) return;
            endRequested = true;
            manager.ActionQueueSynchronizer.RequestEnqueue(new EndPlayerTurnAction(actor, actor.PlayerCombatState.TurnNumber));
        }

        private static readonly System.Reflection.MethodInfo CanEnd =
            StartupHooks.RequireDeclared(typeof(NEndTurnButton), "get_CanTurnBeEnded", Type.EmptyTypes);
    }
}
