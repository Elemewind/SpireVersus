using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace SpireVersus.Integration
{
    internal sealed partial class NativeDuel
    {
        private static void RegisterConditionalCardHooks(StartupHooks hooks)
        {
            var card = typeof(GoForTheEyes);
            var play = StartupHooks.RequireDeclared(card, "OnPlay", typeof(PlayerChoiceContext), typeof(CardPlay));
            var stateMachine = play.GetCustomAttribute<AsyncStateMachineAttribute>()?.StateMachineType ??
                throw new InvalidOperationException("Go for the Eyes play has no async state machine.");
            hooks.AddTranspiler(StartupHooks.RequireDeclared(stateMachine, "MoveNext"),
                typeof(NativeDuel), nameof(EyesIntentTranspiler));
            hooks.Add(StartupHooks.RequireDeclared(card, "get_ShouldGlowGoldInternal"),
                typeof(NativeDuel), nameof(EyesGlow), prefix: true);
        }

        private static IEnumerable<CodeInstruction> EyesIntentTranspiler(IEnumerable<CodeInstruction> source)
        {
            var code = source.ToList();
            var monster = StartupHooks.RequireDeclared(typeof(Creature), "get_Monster");
            var intent = StartupHooks.RequireDeclared(typeof(MonsterModel), "get_IntendsToAttack");
            var replacement = StartupHooks.RequireDeclared(typeof(NativeDuel), nameof(EyesAttackIntent), typeof(Creature));
            int match = -1;
            for (int i = 0; i + 1 < code.Count; i++)
            {
                if (!code[i].Calls(monster) || !code[i + 1].Calls(intent)) continue;
                if (match >= 0) throw new InvalidOperationException("Go for the Eyes reads attack intent more than once.");
                match = i;
            }
            if (match < 0) throw new InvalidOperationException("Go for the Eyes attack intent call changed.");

            // Leave the attack, hit effects, Weak application and outer card wrapper in native IL.
            code[match].opcode = OpCodes.Nop;
            code[match].operand = null;
            code[match + 1].opcode = OpCodes.Call;
            code[match + 1].operand = replacement;
            return code;
        }

        private static bool EyesAttackIntent(Creature target) =>
            TryGetEyesDuelIntent(target, out bool result) ? result : target.Monster.IntendsToAttack;

        private static bool TryGetEyesDuelIntent(Creature target, out bool result)
        {
            result = false;
            var duel = current;
            if (duel?.activeTurn == null || target?.Player == null || !InArena(target.CombatState))
                return false;
            // Player decks have no public attack intent. A living PvP target can attack.
            // The attack may have ended the duel before the native intent read.
            result = !duel.ended && target.IsAlive;
            return true;
        }

        private static bool EyesGlow(GoForTheEyes __instance, ref bool __result)
        {
            var duel = current;
            if (duel?.activeTurn == null || duel.ended || !InArena(__instance.CombatState))
                return true;
            var owner = __instance.Owner;
            if (owner == null) return true;
            __result = duel.combat.GetOpponentsOf(owner.Creature).Any(target =>
                TryGetEyesDuelIntent(target, out bool mayAttack) && mayAttack && target.IsHittable);
            return false;
        }
    }
}
