using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;
using System.Text.Json;
using MegaCrit.Sts2.Core.Map;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Acts;
using MegaCrit.Sts2.Core.Random;
using MegaCrit.Sts2.Core.Saves.Runs;
using ShatteredSpire.Maps;

// Uses real game map generation and serialization, without starting Godot or touching saves.
// The run fixture models navigation bookkeeping; it does NOT execute rooms or reward code.
internal static class Program
{
    private static int checks;

    public static int Main(string[] args)
    {
        if ((args.Length != 1 && args.Length != 3) || !File.Exists(Path.Combine(args[0], "sts2.dll")))
        {
            Console.Error.WriteLine("Pass the game's data directory as the sole argument.");
            return 2;
        }
        var data = Path.GetFullPath(args[0]);
        AssemblyLoadContext.Default.Resolving += (_, name) =>
        {
            var file = Path.Combine(data, name.Name + ".dll");
            return File.Exists(file) ? AssemblyLoadContext.Default.LoadFromAssemblyPath(file) : null;
        };
        if (args.Length == 3 && args[1] == "--patches")
        {
            var harmonyAssembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.Combine(data, "0Harmony.dll"));
            var harmonyType = harmonyAssembly.GetType("HarmonyLib.Harmony")!;
            var harmony = Activator.CreateInstance(harmonyType, "ShatteredSpire.TestPatchRegistration")!;
            var mod = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(args[2]));
            try
            {
                harmonyType.GetMethod("PatchAll", new[] { typeof(Assembly) })!.Invoke(harmony, new object[] { mod });
                var methods = (IEnumerable<MethodBase>)harmonyType.GetMethod("GetPatchedMethods")!.Invoke(harmony, null)!;
                foreach (var method in methods) Console.WriteLine($"Patched: {method.DeclaringType!.Name}.{method.Name}");
                Console.WriteLine("Patch registration passed; gameplay was not executed.");
                return 0;
            }
            finally { harmonyType.GetMethod("UnpatchAll")!.Invoke(harmony, new object[] { "ShatteredSpire.TestPatchRegistration" }); }
        }
        return RunTests();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static int RunTests()
    {
        try
        {
            var probabilityRng = new System.Random(90210);
            int[] counts = new int[4];
            int hiddenCount = 0;
            for (int trial = 0; trial < 200000; trial++)
            {
                counts[GatePlan.RollCount(probabilityRng.NextDouble)]++;
                if (GatePlan.RollHidden(probabilityRng.NextDouble)) hiddenCount++;
            }
            Check(Math.Abs((200000-counts[0])/200000d - .5) < .005, "First gate probability");
            Check(Math.Abs((counts[2]+counts[3])/(double)(200000-counts[0]) - .1) < .005, "Second conditional probability");
            Check(Math.Abs(counts[3]/(double)(counts[2]+counts[3]) - .02) < .005, "Third conditional probability");
            Check(Math.Abs(hiddenCount/200000d - .08) < .005, "Hidden probability");
            Console.WriteLine($"Probability sample: 0/1/2/3={string.Join('/',counts)}, hidden={hiddenCount}/200000");
            int generated = 0, refused = 0;
            for (ulong seed = 1; seed <= 24; seed++)
            {
                Console.WriteLine($"Seed {seed}: generating physical map and Floor-6 path");
                var run = new Fixture(seed);
                var original = run.Map;
                var signature = MirrorMapProbe.Signature(original);
                var placementRng = new System.Random((int)seed);
                var gates = GatePlan.Place(original, placementRng.NextDouble);
                Check(gates.Count <= 3, "Gate cap exceeded");
                var reachable = new HashSet<MapCoord>();
                var pending = new Queue<MapPoint>(); pending.Enqueue(original.StartingMapPoint);
                while (pending.TryDequeue(out var point))
                    if (reachable.Add(point.coord)) foreach (var child in point.Children) pending.Enqueue(child);
                Check(gates.All(reachable.Contains), "Unreachable gate");
                Check(gates.All(c => c.row > 0 && c.row < original.GetRowCount()-1), "Gate on excluded floor");
                Check(signature == MirrorMapProbe.Signature(original), "Gate placement changed graph");
                var history = run.Visited.ToArray();
                MirrorMapProbe probe;
                try { Console.WriteLine("  generating second map"); probe = new MirrorMapProbe(run); }
                catch (InvalidOperationException)
                {
                    Check(ReferenceEquals(original, run.Map), "Failed generation changed physical map");
                    refused++;
                    continue;
                }
                generated++;
                Console.WriteLine("  checking independence, switches, and serialization");
                Check(!ReferenceEquals(original, probe.ShardfieldsMap), "Maps share an object");
                Check(signature != MirrorMapProbe.Signature(probe.ShardfieldsMap), "Maps have identical layouts");
                Check(!original.GetAllMapPoints().Any(p => probe.ShardfieldsMap.GetAllMapPoints().Any(q => ReferenceEquals(p, q))), "Maps share nodes");
                Check(probe.ShardfieldsMap.GetAllMapPoints().Any(p => p.Children.Count > 1), "No branches");
                var repeated = new MirrorMapProbe(run);
                Check(MirrorMapProbe.Signature(repeated.ShardfieldsMap) == MirrorMapProbe.Signature(probe.ShardfieldsMap), "Non-deterministic generation");

                probe.Switch(true, _ => { });
                Check(run.Floor == 6 && run.TotalFloor == 6, "Switch advanced floor");
                Check(run.Visited.SequenceEqual(history), "Switch rewrote history");
                Check(run.Map is RealmMapView, "Second map not active");
                Check(signature == MirrorMapProbe.Signature(original), "Physical topology changed");
                Throws(() => probe.Switch(true, _ => { }), "Double enter accepted");
                foreach (var oldPoint in run.Map.GetAllMapPoints().Where(p => p.coord.row <= 5))
                    Check(!probe.CanTravelTo(oldPoint.coord), "Old floor or same floor accepted");
                var next = run.Map.GetPoint(run.Visited[^1])!.Children.First(p => p.coord.row == 6).coord;
                Check(probe.CanTravelTo(next), "Normal next floor denied");
                Check(!probe.CanTravelTo(run.Map.BossMapPoint.coord), "Floor skip accepted");

                probe.Switch(false, _ => { });
                Check(ReferenceEquals(probe.PhysicalMap, original), "Return did not restore exact original object");
                Check(run.Floor == 6 && run.Visited.SequenceEqual(history), "Return changed progress");
                Throws(() => probe.Switch(true, _ => throw new Exception("Simulated render failure")), "Render failure swallowed");
                Check(!probe.InShardfields && ReferenceEquals(probe.PhysicalMap, original), "Failed transition not rolled back");

                var saved = SerializableActMap.FromActMap(probe.ShardfieldsMap);
                var json = JsonSerializer.Serialize(saved);
                var restored = new SavedActMap(JsonSerializer.Deserialize<SerializableActMap>(json)!);
                Check(MirrorMapProbe.Signature(restored) == MirrorMapProbe.Signature(probe.ShardfieldsMap), "Topology JSON roundtrip failed");

                probe.Switch(true, _ => { });
                run.Advance(next); // Simulated room-entry bookkeeping, not a room/reward test.
                Check(run.Floor == 7 && run.TotalFloor == 7, "Next node did not produce floor 7");
                Check(!probe.CanTravelTo(next), "Repeated room accepted");
                foreach (var p in run.Map.GetPointsInRow(6))
                    Check(!probe.CanTravelTo(p.coord), "Alternate-column replay accepted");
                probe.Switch(false, _ => { });
                Check(run.Floor == 7, "Return after progress reset the floor");
                Check(run.Map.HasPoint(next), "Return did not resolve the foreign coordinate");
                while (run.Floor <= original.GetRowCount())
                {
                    var destination = run.Map.GetPoint(run.Visited[^1])!.Children.OrderBy(p => p.coord.col).First().coord;
                    Check(probe.CanTravelTo(destination), "Forward path/boss blocked");
                    run.Advance(destination);
                    Check(!probe.CanTravelTo(destination), "Completed floor replay allowed");
                    if (run.Floor <= original.GetRowCount()) probe.Switch(!probe.InShardfields, _ => { });
                }
                Check(run.Visited[^1] == original.BossMapPoint.coord, "Did not reach vanilla boss");
                Check(signature == MirrorMapProbe.Signature(original), "Physical map changed after progression");
            }
            Check(generated >= 12, "Too few compatible maps in seed sample");
            Console.WriteLine($"PASS: {checks} checks; {generated}/24 compatible Floor-6 maps; {refused} safe generation refusals.");
            Console.WriteLine("Real generation + topology serialization tested. Run fixture used; Godot UI, actual rooms/rewards and full run save/load remain untested.");
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
    }

    private static void Check(bool condition, string message)
    {
        checks++;
        if (!condition) throw new Exception(message);
    }

    private static void Throws(Action action, string message)
    {
        bool threw = false;
        try { action(); } catch { threw = true; }
        Check(threw, message);
    }

    private sealed class Fixture : IMapProbeRun
    {
        private readonly List<MapCoord> visited = new();
        public ActMap Map { get; set; }
        public ActModel Act { get; } = new Overgrowth();
        public ulong Seed { get; }
        public int ActIndex => 0;
        public int Floor => visited[^1].row + 1;
        public int TotalFloor => visited.Count;
        public IReadOnlyList<MapCoord> Visited => visited;

        public Fixture(ulong seed)
        {
            Seed = seed;
            Map = new StandardActMap(new Rng(seed, "act_1_map"), Act, false, false);
            var point = Map.StartingMapPoint;
            visited.Add(point.coord);
            while (point.coord.row < 5)
            {
                point = point.Children.OrderBy(p => p.coord.col).First();
                visited.Add(point.coord);
            }
        }

        public void Advance(MapCoord next) => visited.Add(next);
    }
}
