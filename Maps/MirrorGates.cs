using System.Runtime.CompilerServices;
using Godot;
using HarmonyLib;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Nodes.Screens.Map;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Rooms;
using MegaCrit.Sts2.Core.Runs;

namespace ShatteredSpire.Maps;

internal static class MirrorGates
{
    private sealed class State
    {
        public State() { }
        internal readonly Dictionary<bool, HashSet<MapCoord>> Visible = new();
        internal readonly HashSet<(bool, MapCoord)> Offered = new();
        internal bool DialogOpen;
    }
    private static readonly ConditionalWeakTable<RunState, State> states = new();
    private static Texture2D? icon;
    internal static bool Eligible(RunState? run) => ExperimentalSession.Enabled && run != null
        && run.CurrentActIndex == 0 && run.Players.Count == 1 && !RunManager.Instance.ShouldSave;
    private static bool Mirror => MapProbeCommand.OwnsCurrentRun() && MapProbeCommand.Probe!.InShardfields;

    private static HashSet<MapCoord> Visible(RunState run, bool mirror)
    {
        var state = states.GetOrCreateValue(run);
        if (!state.Visible.TryGetValue(mirror, out var gates))
        {
            var rng = new Rng(run.Rng.Seed, $"ShatteredSpire.Gates.visible.{run.CurrentActIndex}.{mirror}");
            var source = mirror ? MapProbeCommand.Probe!.ShardfieldsMap : MapProbeCommand.Probe?.PhysicalMap ?? run.Map;
            gates = GatePlan.Place(source, () => rng.NextFloat());
            state.Visible.Add(mirror, gates);
        }
        return gates;
    }

    internal static void Decorate(NNormalMapPoint node, TextureRect texture, TextureRect outline)
    {
        var run = RunManager.Instance.DebugOnlyGetState();
        if (!Eligible(run) || !Visible(run!, Mirror).Contains(node.Point.coord)) return;
        if (icon == null)
        {
            using var stream = typeof(MirrorGates).Assembly.GetManifestResourceStream("ShatteredSpire.MirrorGate.png")!;
            using var bytes = new MemoryStream();
            stream.CopyTo(bytes);
            using var image = new Image();
            if (image.LoadPngFromBuffer(bytes.ToArray()) != Error.Ok) return;
            icon = ImageTexture.CreateFromImage(image);
        }
        texture.Texture = icon;
        outline.Texture = icon;
        node.TooltipText = "Mirror Gate — optional transition after resolving this room";
    }

    internal static void Offer(NMapScreen screen)
    {
        var run = RunManager.Instance.DebugOnlyGetState();
        if (!Eligible(run) || !screen.IsOpen || !screen.IsTravelEnabled || screen.IsTraveling
            || screen.IsDebugTravelEnabled || run!.CurrentMapCoord == null) return;
        var state = states.GetOrCreateValue(run);
        bool mirror = Mirror;
        var coord = run.CurrentMapCoord.Value;
        if (state.DialogOpen || state.Offered.Contains((mirror, coord))) return;
        bool visible = Visible(run, mirror).Contains(coord);
        bool hidden = false;
        if (!mirror && run.CurrentMapPoint?.PointType == MapPointType.Unknown
            && run.CurrentRoom is EventRoom eventRoom && eventRoom.IsPreFinished)
        {
            var rng = new Rng(run.Rng.Seed, $"ShatteredSpire.Gates.hidden.{run.CurrentActIndex}.{coord.row}.{coord.col}");
            hidden = GatePlan.RollHidden(() => rng.NextFloat());
        }
        if (!visible && !hidden) return;
        state.Offered.Add((mirror, coord));
        state.DialogOpen = true;
        var dialog = new ConfirmationDialog
        {
            Title = "Mirror Gate",
            DialogText = mirror ? "Return to the Physical Realm? Your floor and resources stay unchanged." : "Enter The Shardfields? Your floor and resources stay unchanged.",
            OkButtonText = mirror ? "Return" : "Enter",
            CancelButtonText = "Leave"
        };
        void Close() { state.DialogOpen = false; dialog.QueueFree(); }
        dialog.Canceled += Close;
        dialog.Confirmed += () =>
        {
            if (!ReferenceEquals(run, RunManager.Instance.DebugOnlyGetState())
                || run.CurrentMapCoord != coord || Mirror != mirror)
            {
                Close();
                return;
            }
            // Recheck through the same guarded transition used by the test command.
            var result = new MapProbeCommand().Process(null, new[] { mirror ? "return" : "enter" });
            System.Console.WriteLine($"[ShatteredSpire] Mirror Gate: {result.msg}");
            if (!result.success) state.Offered.Remove((mirror, coord));
            Close();
        };
        screen.AddChild(dialog);
        dialog.PopupCentered();
    }
}

[HarmonyPatch(typeof(NNormalMapPoint), "UpdateIcon")]
internal static class GateIconPatch
{
    private static void Postfix(NNormalMapPoint __instance, TextureRect ____icon, TextureRect ____outline) => MirrorGates.Decorate(__instance, ____icon, ____outline);
}

[HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen.Open))]
internal static class GateOfferPatch
{
    private static void Postfix(NMapScreen __instance) => MirrorGates.Offer(__instance);
}

[HarmonyPatch(typeof(NMapScreen), nameof(NMapScreen.SetTravelEnabled))]
internal static class GateTravelEnabledPatch
{
    private static void Postfix(NMapScreen __instance) => MirrorGates.Offer(__instance);
}
