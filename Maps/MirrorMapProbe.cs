using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Random;

namespace ShatteredSpire.Maps;

// In-memory experiment, not a persistent two-realm run implementation.
public sealed class MirrorMapProbe
{
    private readonly IMapProbeRun run;
    private readonly ActMap physical;
    private readonly ActMap shardfields;
    private int highestFloor;

    public bool InShardfields { get; private set; }
    public ActMap PhysicalMap => physical;
    public ActMap ShardfieldsMap => shardfields;

    public MirrorMapProbe(IMapProbeRun run)
    {
        this.run = run;
        if (run.ActIndex != 0 || run.Act.Index != 0 || run.Visited.Count == 0)
            throw new InvalidOperationException("Start the probe at an existing Act I map point.");
        if (run.Map is not StandardActMap)
            throw new InvalidOperationException("This first probe supports standard vanilla maps only.");
        physical = run.Map;
        highestFloor = run.Floor;
        if (!HistoryIsConsistent())
            throw new InvalidOperationException("Floor and coordinate history are inconsistent.");

        // A dedicated RNG leaves the physical generator and encounter RNG untouched.
        // Rejection sampling keeps all historical coordinates resolvable in the map UI.
        // No synthetic current node or alteration to the physical graph is necessary.
        var physicalSignature = Signature(physical);
        for (int attempt = 0; attempt < 128; attempt++)
        {
            var candidate = new StandardActMap(
                new Rng(run.Seed, $"ShatteredSpire.Shardfields.v1.{attempt}"),
                run.Act, false, false, physical.SecondBossMapPoint != null);
            if (candidate.GetRowCount() == physical.GetRowCount()
                && run.Visited.All(candidate.HasPoint)
                && candidate.GetPoint(run.Visited[^1])!.Children.Any(p => p.coord.row == run.Floor)
                && Signature(candidate) != physicalSignature)
            {
                shardfields = candidate;
                return;
            }
        }
        throw new InvalidOperationException("No compatible second map found in 128 attempts. Physical map was not changed.");
    }

    public void Switch(bool toShardfields, Action<ActMap> refreshMap)
    {
        if (toShardfields == InShardfields)
            throw new InvalidOperationException("Already in that realm.");
        var expected = InShardfields ? shardfields : physical;
        if (!ReferenceEquals(run.Map, expected) || !HistoryIsConsistent())
            throw new InvalidOperationException("Run/map changed outside the probe; refusing the transition.");
        var target = toShardfields ? shardfields : physical;
        if (!run.Visited.All(target.HasPoint)
            || !target.GetPoint(run.Visited[^1])!.Children.Any(p => p.coord.row == run.Floor))
            throw new InvalidOperationException("Destination cannot represent the current history and next floor; transition refused.");

        // This is not room entry. Never append coordinates, recreate a room, or grant rewards.
        run.Map = target;
        try { refreshMap(target); }
        catch
        {
            run.Map = expected;
            try { refreshMap(expected); } catch { /* Original failure remains the diagnostic. */ }
            throw;
        }
        InShardfields = toShardfields;
        highestFloor = Math.Max(highestFloor, run.Floor);
    }

    public bool CanTravelTo(MapCoord destination)
    {
        if (!HistoryIsConsistent()
            || !ReferenceEquals(run.Map, InShardfields ? shardfields : physical)) return false;
        highestFloor = Math.Max(highestFloor, run.Floor);
        // Game v0.111.0 computes next ActFloor as destination.row + 1.
        // Guard floors, not just coordinates: another column on an old row is also a replay.
        return destination.row == run.Floor
            && !run.Visited.Any(c => c.row == destination.row)
            && run.Map.GetPoint(run.Visited[^1])!.Children.Any(p => p.coord == destination);
    }

    private bool HistoryIsConsistent()
    {
        if (run.ActIndex != 0 || run.Floor < highestFloor || run.Visited.Count == 0
            || run.Visited[^1].row + 1 != run.Floor) return false;
        for (int i = 1; i < run.Visited.Count; i++)
            if (run.Visited[i].row != run.Visited[i - 1].row + 1) return false;
        return run.Visited.All(run.Map.HasPoint);
    }

    public static string Signature(ActMap map) => string.Join(";",
        map.GetAllMapPoints().Append(map.StartingMapPoint).Append(map.BossMapPoint)
            .OrderBy(p => p.coord.row).ThenBy(p => p.coord.col)
            .Select(p => $"{p.coord.row},{p.coord.col}:{p.PointType}>" + string.Join(",",
                p.Children.OrderBy(c => c.coord.row).ThenBy(c => c.coord.col)
                    .Select(c => $"{c.coord.row}.{c.coord.col}"))));
}
