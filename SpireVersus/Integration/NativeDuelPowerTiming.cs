using System.Collections.Generic;
using System.Linq;
using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Powers;

namespace SpireVersus.Integration
{
    internal sealed partial class NativeDuel
    {
        private static void RegisterPowerTimingHooks(StartupHooks hooks)
        {
            foreach (var power in new[] { typeof(IntangiblePower), typeof(TemporaryThornsPower),
                typeof(WeakPower), typeof(FrailPower), typeof(VulnerablePower) })
            {
                var target = StartupHooks.RequireDeclared(power, nameof(PowerModel.AfterSideTurnEnd),
                    typeof(PlayerChoiceContext), typeof(CombatSide), typeof(IEnumerable<Creature>));
                hooks.Add(target, typeof(NativeDuel), nameof(MapDuelPowerBoundary), true);
            }
        }

        private static void MapDuelPowerBoundary(PowerModel __instance, ref CombatSide side)
        {
            var duel = current;
            if (duel?.actor == null || duel.activeTurn == null || duel.ended ||
                !InArena(duel.actor.Creature.CombatState)) return;
            var creature = __instance.Owner;
            if (!InArena(creature?.CombatState)) return;
            var owner = Owner(creature);
            if (owner == null || !duel.run.Players.Contains(owner)) return;

            // The native empty enemy phase cannot count as a player's attack or use window.
            // Feed only these power callbacks the boundary they expect. Keep their native
            // tick-down, flash, and amount-change behavior, and leave the combat side intact.
            bool ownTurn = owner == duel.actor;
            // Hostile Vulnerable can be used by remaining hits in the applying turn. A
            // self-applied stack must instead survive to the other player's attack window.
            bool waitsForOpponent = __instance is IntangiblePower or TemporaryThornsPower ||
                __instance is VulnerablePower && (__instance.Applier == null || Owner(__instance.Applier) == owner);
            side = side == CombatSide.Player && ownTurn != waitsForOpponent ? CombatSide.Enemy : CombatSide.Player;
        }
    }
}
