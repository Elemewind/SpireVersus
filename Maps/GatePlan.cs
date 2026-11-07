using MegaCrit.Sts2.Core.Map;

namespace ShatteredSpire.Maps;

public static class GatePlan
{
    public static int RollCount(Func<double> roll)
    {
        if (roll() >= .50) return 0;
        if (roll() >= .10) return 1;
        return roll() < .02 ? 3 : 2;
    }

    public static bool RollHidden(Func<double> roll) => roll() < .08;

    public static HashSet<MapCoord> Place(ActMap map, Func<double> roll)
    {
        int count = RollCount(roll);
        var reachable = new HashSet<MapCoord>();
        var queue = new Queue<MapPoint>();
        queue.Enqueue(map.StartingMapPoint);
        while (queue.TryDequeue(out var node))
        {
            if (!reachable.Add(node.coord)) continue;
            foreach (var child in node.Children) queue.Enqueue(child);
        }
        var choices = map.GetAllMapPoints().Where(p => reachable.Contains(p.coord)
            && p.coord.row > 0 && p.coord.row < map.GetRowCount() - 1
            && p.Children.Any(c => c.coord.row == p.coord.row + 1))
            .OrderBy(p => p.coord.row).ThenBy(p => p.coord.col).Select(p => p.coord).ToList();
        var result = new HashSet<MapCoord>();
        while (result.Count < count && choices.Count > 0)
        {
            int index = Math.Min((int)(roll() * choices.Count), choices.Count - 1);
            result.Add(choices[index]);
            choices.RemoveAt(index);
        }
        return result;
    }
}
