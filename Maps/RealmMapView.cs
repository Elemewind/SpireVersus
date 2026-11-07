using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Saves.Runs;

namespace ShatteredSpire.Maps;

// A disposable navigation view. Neither retained realm graph is modified.
public sealed class RealmMapView : ActMap
{
    protected override MapPoint?[,] Grid { get; }
    public override MapPoint StartingMapPoint { get; }
    public override MapPoint BossMapPoint { get; }
    public override MapPoint? SecondBossMapPoint { get; }

    public RealmMapView(ActMap source, IReadOnlyList<MapCoord> history)
    {
        var copy = new SavedActMap(SerializableActMap.FromActMap(source));
        Grid = new MapPoint?[copy.GetColumnCount(), copy.GetRowCount()];
        foreach (var point in copy.GetAllMapPoints()) Grid[point.coord.col, point.coord.row] = point;
        StartingMapPoint = copy.StartingMapPoint;
        BossMapPoint = copy.BossMapPoint;
        SecondBossMapPoint = copy.SecondBossMapPoint;
        startMapPoints.UnionWith(copy.startMapPoints);

        foreach (var coord in history)
        {
            if (HasPoint(coord)) continue;
            if (coord.col < 0 || coord.col >= GetColumnCount() || coord.row <= 0 || coord.row >= GetRowCount())
                throw new InvalidOperationException("History coordinate is outside this Act's map.");
            Grid[coord.col, coord.row] = new MapPoint(coord.col, coord.row) { PointType = MapPointType.Monster };
        }
        var current = history[^1];
        if (current.row >= GetRowCount()) return; // Boss belongs to the ordinary Act exit flow.
        var anchor = GetPoint(current)!;
        if (anchor.Children.Count != 0) return;
        // Choose a deterministic landing point on the SAME completed row, then expose
        // its existing forward branches. The landing room is never entered or rewarded.
        var landing = copy.GetPointsInRow(current.row)
            .Where(p => p.Children.Any(c => c.coord.row == current.row + 1))
            .OrderBy(p => Math.Abs(p.coord.col - current.col)).ThenBy(p => p.coord.col).FirstOrDefault();
        if (landing == null) throw new InvalidOperationException("No forward continuation at the current floor.");
        foreach (var child in landing.Children) anchor.AddChildPoint(child);
    }
}
