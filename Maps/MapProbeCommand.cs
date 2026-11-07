using HarmonyLib;
using MegaCrit.Sts2.Core.DevConsole;
using MegaCrit.Sts2.Core.DevConsole.ConsoleCommands;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Runs;
using MegaCrit.Sts2.Core.Saves;

namespace ShatteredSpire.Maps;

// Discovered through the game's AbstractConsoleCmd mod-subtype scan.
public sealed class MapProbeCommand : AbstractConsoleCmd
{
    public override string CmdName => "shardfields_probe";
    public override string Args => "enter | return | end | status";
    public override string Description => "Experimental two-map probe; non-saving single-player Act I test runs only.";
    public override bool IsNetworked => false;
    public override bool DebugOnly => false;

    internal static MirrorMapProbe? Probe;
    private static RunState? owner;

    internal static bool OwnsCurrentRun()
    {
        if (!ReferenceEquals(owner, RunManager.Instance.DebugOnlyGetState())
            || owner?.CurrentActIndex != 0)
        {
            Probe = null;
            owner = null;
        }
        return Probe != null;
    }

    public override CmdResult Process(Player? issuingPlayer, string[] args)
    {
        OwnsCurrentRun();
        if (args.Length != 1) return new CmdResult(false, Args);
        if (args[0] == "status")
            return new CmdResult(true, Probe == null ? "Probe inactive." : Probe.InShardfields ? "The Shardfields (test)." : "Physical Realm (test).");
        var manager = RunManager.Instance;
        var state = manager.DebugOnlyGetState();
        var screen = NMapScreen.Instance;
        if (state == null || manager.ShouldSave || state.Players.Count != 1 || !manager.IsSingleplayerOrFakeMultiplayer)
            return new CmdResult(false, "Requires a non-saving single-player test run. Normal saved runs are deliberately unsupported.");
        if (screen == null || !screen.IsOpen || !screen.IsTravelEnabled || screen.IsTraveling || screen.IsDebugTravelEnabled)
            return new CmdResult(false, "Open the map after resolving the room/rewards, with normal travel enabled and no transition in progress.");
        try
        {
            switch (args[0])
            {
                case "enter":
                    if (Probe == null)
                    {
                        Probe = new MirrorMapProbe(new LiveMapProbeRun(state));
                        owner = state;
                    }
                    Probe.Switch(true, m => { screen.SetMap(m, state.Rng.Seed, clearDrawings: false); screen.InitMarker(state.CurrentMapCoord!.Value); });
                    break;
                case "return":
                    if (Probe == null) return new CmdResult(false, "Probe inactive.");
                    Probe.Switch(false, m => { screen.SetMap(m, state.Rng.Seed, clearDrawings: false); screen.InitMarker(state.CurrentMapCoord!.Value); });
                    break;
                case "end":
                    if (Probe?.InShardfields == true) return new CmdResult(false, "Return to the Physical Realm before ending the probe.");
                    Probe = null;
                    owner = null;
                    break;
                default: return new CmdResult(false, Args);
            }
            return new CmdResult(true, $"{(Probe?.InShardfields == true ? "The Shardfields" : "Physical Realm")}; Act {state.CurrentActIndex + 1}, floor {state.ActFloor}. No room entered by transition.");
        }
        catch (Exception ex) { return new CmdResult(false, ex.Message); }
    }

    internal static bool AllowTravel(MapCoord coord) => !OwnsCurrentRun()
        || (!RunManager.Instance.ShouldSave && Probe!.CanTravelTo(coord));
}

[HarmonyPatch(typeof(RunManager), nameof(RunManager.EnterMapCoord))]
internal static class ProbeRoomEntryGuard
{
    private static bool Prefix(MapCoord coord, ref Task __result)
    {
        if (MapProbeCommand.AllowTravel(coord)) return true;
        __result = Task.CompletedTask;
        return false;
    }
}

[HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen.TravelToMapCoord))]
internal static class ProbeTravelGuard
{
    private static bool Prefix(MapCoord coord, ref Task __result)
    {
        if (MapProbeCommand.AllowTravel(coord)) return true;
        __result = Task.CompletedTask;
        return false;
    }
}

// SaveManager.SaveRun also writes profile progress before delegating to RunSaveManager.
// Even non-saving test runs must bypass the outer call while the probe is active.
[HarmonyPatch(typeof(SaveManager), nameof(SaveManager.SaveRun))]
internal static class ProbeSaveGuard
{
    private static bool Prefix(ref Task __result)
    {
        if (!ExperimentalSession.Enabled && !MapProbeCommand.OwnsCurrentRun()) return true;
        __result = Task.CompletedTask;
        return false;
    }
}
