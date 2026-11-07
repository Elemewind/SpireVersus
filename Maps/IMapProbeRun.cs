using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Runs;

namespace ShatteredSpire.Maps;

// Narrow seam for testing the policy without a Godot scene tree.
public interface IMapProbeRun
{
    ActMap Map { get; set; }
    ActModel Act { get; }
    ulong Seed { get; }
    int ActIndex { get; }
    int Floor { get; }
    int TotalFloor { get; }
    IReadOnlyList<MapCoord> Visited { get; }
}

internal sealed class LiveMapProbeRun(RunState state) : IMapProbeRun
{
    public ActMap Map { get => state.Map; set => state.Map = value; }
    public ActModel Act => state.Act;
    public ulong Seed => state.Rng.Seed;
    public int ActIndex => state.CurrentActIndex;
    public int Floor => state.ActFloor;
    public int TotalFloor => state.TotalFloor;
    public IReadOnlyList<MapCoord> Visited => state.VisitedMapCoords;
}
