using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using SpireVersus.Integration;
using SpireVersus.Network;

internal static class ResultsChecks
{
    public static void Verify()
    {
        var assembly = typeof(RaceController).Assembly;
        var eligibility = assembly.GetType("SpireVersus.Integration.ProgressiveDuel", true)
            .GetMethod("Eligible", BindingFlags.Static | BindingFlags.NonPublic);
        var target = typeof(CardModel).GetField("<TargetType>k__BackingField", BindingFlags.Instance | BindingFlags.NonPublic);
        bool Eligible(Type card, TargetType type, bool needAttack)
        {
            object model = RuntimeHelpers.GetUninitializedObject(card);
            target.SetValue(model, type);
            return (bool)eligibility.Invoke(null, new[] { model, (object)needAttack });
        }
        if (Eligible(typeof(BeaconOfHope), TargetType.AnyEnemy, false) ||
            Eligible(typeof(BeaconOfHope), TargetType.AnyEnemy, true) ||
            !Eligible(typeof(StrikeIronclad), TargetType.AnyEnemy, true) ||
            !Eligible(typeof(DefendIronclad), TargetType.Self, false) ||
            Eligible(typeof(DefendIronclad), TargetType.Self, true))
            throw new InvalidOperationException("Progressive Duel card eligibility changed.");

        var player = assembly.GetType("SpireVersus.Integration.ResultPlayer", true);
        var duel = player.GetMethod("Duel", BindingFlags.Static | BindingFlags.NonPublic);
        var race = player.GetMethod("Race", BindingFlags.Static | BindingFlags.NonPublic);
        var own = duel.Invoke(null, new object[] { "The Silent", 3, 1, 3 });
        var rival = duel.Invoke(null, new object[] { "The Ironclad", 2, 0, 3 });
        if ((string)player.GetProperty("FirstStat").GetValue(own) != "Rounds won  3" ||
            (string)player.GetProperty("SecondStat").GetValue(rival) != "Lives  0/3")
            throw new InvalidOperationException("Duel results misreported the score or lives.");
        var noProgress = race.Invoke(null, new object[] { "The Silent", RunStatus.Exploring, 0, 0, false });
        var finished = race.Invoke(null, new object[] { "The Ironclad", RunStatus.Finished, 2, 48, true });
        if (player.GetProperty("SecondStat").GetValue(noProgress) != null ||
            (string)player.GetProperty("FirstStat").GetValue(finished) != "Finished" ||
            (string)player.GetProperty("SecondStat").GetValue(finished) != "Act 3 · Floor 48")
            throw new InvalidOperationException("Race results misreported progress.");

        var result = assembly.GetType("SpireVersus.Integration.MatchResult", true);
        var outcome = assembly.GetType("SpireVersus.Integration.MatchOutcome", true);
        foreach (var kind in new[] { "Victory", "Defeat", "Draw", "Interrupted" })
        {
            var snapshot = Activator.CreateInstance(result, Enum.Parse(outcome, kind),
                "Progressive Duel", own, rival, TimeSpan.FromSeconds(83), null);
            if ((bool)result.GetProperty("LocalWon", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(snapshot) != (kind == "Victory") ||
                (bool)result.GetProperty("OpponentWon", BindingFlags.Instance | BindingFlags.NonPublic)
                    .GetValue(snapshot) != (kind == "Defeat"))
                throw new InvalidOperationException($"Incorrect winner highlight for {kind}.");
        }
        Console.WriteLine("Passed co-op card eligibility, result scores, race progress, and local/remote winner highlighting.");
    }
}
