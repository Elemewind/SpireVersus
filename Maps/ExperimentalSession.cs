using HarmonyLib;
using MegaCrit.Sts2.Core.Runs;

namespace ShatteredSpire.Maps;

internal static class ExperimentalSession
{
    internal static bool Enabled => Environment.GetEnvironmentVariable("SHATTERED_SPIRE_EXPERIMENT") == "1";
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpNewSingleplayer))]
internal static class ExperimentalNewRun
{
    private static void Prefix(ref bool shouldSave, DateTimeOffset? dailyTime)
    {
        if (!ExperimentalSession.Enabled) return;
        if (dailyTime != null) throw new InvalidOperationException("Experimental mode does not support daily runs.");
        shouldSave = false;
    }
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.SetUpSavedSingleplayer))]
internal static class ExperimentalLoadGuard
{
    private static void Prefix()
    {
        if (ExperimentalSession.Enabled)
            throw new InvalidOperationException("Saved runs cannot be loaded in Shattered Spire experimental mode. Start a new single-player run.");
    }
}
