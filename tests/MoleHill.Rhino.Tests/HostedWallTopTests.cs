using System.Collections;
using System.Reflection;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Geometry.Intersect;

namespace MoleHill.Rhino.Tests;

/// <summary>
/// Invoke inside an owned Rhino (see <c>docs/rhino-live-testing.md</c>). Freestanding walls with drawn
/// <c>WallTops</c>: wall curves sketched flat at z = 0 over sloping ground, tops drawn as 3D curves over them.
/// Straight (stepped, sloped along a face), L-shaped (full top past both ends, partial top with and without a
/// Wall Height), curved with an arched top, a closed ring, a top dipping below the ground, and a wall with no
/// top. Each is built, baked and measured: the solid's top under vertical probes, the ground untouched, the
/// terrain hole-free. Every check prints PASS or throws.
/// </summary>
public static class HostedWallTopTests
{
    private const BindingFlags Flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static;
    private const double TopTolerance = 0.005;
    private static Assembly _plugin = null!;
    private static object _controller = null!;
    private static readonly List<string> Failures = new();

    private static double Ground(double x, double y) => 0.05 * x + 0.03 * y;

    public static void Run(RhinoDoc doc)
    {
        var plugIn = global::Rhino.PlugIns.PlugIn.Find(new Guid("0c0b9e83-4959-437e-a935-4addf0d3f886"));
        _plugin = plugIn!.GetType().Assembly;
        _controller = _plugin.GetType("MoleHill.Rhino.Services.TerrainController")!.GetProperty("Instance", Flags)!.GetValue(null)!;
        doc.ModelUnitSystem = UnitSystem.Meters;
        doc.ModelAbsoluteTolerance = 0.001;
        Console.WriteLine("RHP " + _plugin.ManifestModule.ModuleVersionId + " at " + _plugin.Location);

        Failures.Clear();
        WithFallbackHeight(doc);
        WithoutFallbackHeight(doc);
        Require(Failures.Count == 0, $"{Failures.Count} probe(s) failed: " + string.Join("; ", Failures));
        Console.WriteLine("PASS all wall-top probes");
    }

    // Wall Height 0.5 on the card: walls without a top over them stand 0.5 above their higher side.
    private static void WithFallbackHeight(RhinoDoc doc)
    {
        var walls = new List<Curve>();
        var tops = new List<Curve>();

        // A: straight two-point wall, stepped top drawn down the middle and past both ends.
        walls.Add(Flat((5, 10), (15, 10)));
        walls.Add(Flat((5, 10.3), (15, 10.3)));
        tops.Add(Poly((4, 10.15, 2.0), (9, 10.15, 2.0), (9.1, 10.15, 2.6), (16, 10.15, 2.6)));

        // B: straight wall, sloping top drawn along one face.
        walls.Add(Flat((5, 14), (15, 14)));
        walls.Add(Flat((5, 14.3), (15, 14.3)));
        tops.Add(Poly((5, 14.3, 2.0), (15, 14.3, 3.0)));

        // C: L-shaped wall, top round the corner, level then rising, running past both ends.
        walls.Add(Flat((20, 5), (30, 5), (30, 15)));
        walls.Add(Flat((20, 5.3), (29.7, 5.3), (29.7, 15)));
        tops.Add(Poly((19, 5.15, 3.0), (29.85, 5.15, 3.0), (29.85, 16, 4.0)));

        // D: L-shaped wall, top over the first leg only: the rest stands by the Wall Height.
        walls.Add(Flat((20, 25), (30, 25), (30, 35)));
        walls.Add(Flat((20, 25.3), (29.7, 25.3), (29.7, 35)));
        tops.Add(Poly((19, 25.15, 3.5), (27, 25.15, 3.5)));

        var (terrain, solids) = Build(doc, "Wall tops, Wall Height 0.5", walls, tops, wallHeight: 0.5);

        ExpectTop(solids, 6, 10.15, 2.0, "A stepped, low run");
        ExpectTop(solids, 12, 10.15, 2.6, "A stepped, high run");
        ExpectTop(solids, 5.05, 10.15, 2.0, "A start end");
        ExpectTop(solids, 14.95, 10.15, 2.6, "A far end");

        ExpectTop(solids, 7, 14.15, 2.2, "B sloped along a face");
        ExpectTop(solids, 13, 14.15, 2.8, "B sloped along a face");

        ExpectTop(solids, 25, 5.15, 3.0, "C first leg");
        ExpectTop(solids, 29.85, 10, 3.0 + (10 - 5.15) / (16 - 5.15), "C second leg rising");
        ExpectTop(solids, 29.85, 14.9, 3.0 + (14.9 - 5.15) / (16 - 5.15), "C far end");

        ExpectTop(solids, 23, 25.15, 3.5, "D covered leg");
        ExpectTop(solids, 29.85, 32, Ground(30, 32) + 0.5, "D uncovered leg, Wall Height");
        ExpectTop(solids, 28.5, 25.15, Ground(28.5, 25.3) + 0.5, "D past the top's end, Wall Height");
        // The top stops where it is drawn and the wall steps there, rather than ramping to the next station.
        ExpectTop(solids, 26.97, 25.15, 3.5, "D just before the top's end");
        ExpectTop(solids, 27.05, 25.15, Ground(27.05, 25.3) + 0.5, "D just past the top's end");

        if (HasNoWallTopDiagnostic(doc, terrain))
            Failures.Add("a Wall Height card reported a wall without a top");
        Console.WriteLine($"done fallback: {solids.Count} solids, every probed top as drawn");
    }

    // Wall Height 0: a top's coverage is the wall. A top dipping below the ground cuts the wall there.
    private static void WithoutFallbackHeight(RhinoDoc doc)
    {
        var walls = new List<Curve>();
        var tops = new List<Curve>();

        // E: L-shaped wall, top over the first leg only: the second leg has no solid.
        walls.Add(Flat((20, 50), (30, 50), (30, 60)));
        walls.Add(Flat((20, 50.3), (29.7, 50.3), (29.7, 60)));
        tops.Add(Poly((19, 50.15, 4.0), (27, 50.15, 4.0)));

        // F: straight wall whose top dips below the ground in the middle: two solids.
        walls.Add(Flat((5, 40), (15, 40)));
        walls.Add(Flat((5, 40.3), (15, 40.3)));
        tops.Add(Poly((4, 40.15, 2.5), (8, 40.15, 2.5), (9, 40.15, 1.0), (11, 40.15, 1.0), (12, 40.15, 2.5), (16, 40.15, 2.5)));

        // G: curved wall with an arched top drawn down its middle.
        double CurveY(double x) => 10 + 2 * Math.Sin((x - 40) / 20.0 * Math.PI);
        double ArchZ(double x) => 4 + 0.8 * Math.Sin((x - 40) / 20.0 * 2 * Math.PI);
        var xs = Enumerable.Range(0, 81).Select(k => 40 + k * 0.25).ToArray();
        walls.Add(new PolylineCurve(xs.Select(x => new Point3d(x, CurveY(x), 0))));
        walls.Add(new PolylineCurve(xs.Select(x => new Point3d(x, CurveY(x) + 0.3, 0))));
        tops.Add(new PolylineCurve(xs.Select(x => new Point3d(x, CurveY(x) + 0.15, ArchZ(x)))));

        // H: closed square ring, top sloping with x.
        walls.Add(Flat((45, 30), (55, 30), (55, 40), (45, 40), (45, 30)));
        walls.Add(Flat((45.3, 30.3), (54.7, 30.3), (54.7, 39.7), (45.3, 39.7), (45.3, 30.3)));
        double RingZ(double x) => 5 + 0.1 * (x - 45);
        tops.Add(new PolylineCurve(new[] { (45.15, 30.15), (54.85, 30.15), (54.85, 39.85), (45.15, 39.85), (45.15, 30.15) }
            .Select(p => new Point3d(p.Item1, p.Item2, RingZ(p.Item1)))));

        // J: closed square ring with a top over two sides only: the ring is cut square at both ends of the top.
        walls.Add(Flat((60, 50), (70, 50), (70, 60), (60, 60), (60, 50)));
        walls.Add(Flat((60.3, 50.3), (69.7, 50.3), (69.7, 59.7), (60.3, 59.7), (60.3, 50.3)));
        tops.Add(Poly((62, 50.15, 6.5), (69.85, 50.15, 6.5), (69.85, 57, 6.5)));

        // I: a wall with no top near it: breaklines only, and the card says so.
        walls.Add(Flat((5, 60), (15, 60)));
        walls.Add(Flat((5, 60.3), (15, 60.3)));

        var (terrain, solids) = Build(doc, "Wall tops, no Wall Height", walls, tops, wallHeight: 0.0);

        ExpectTop(solids, 23, 50.15, 4.0, "E covered leg");
        ExpectNoSolid(solids, 29.85, 56, "E uncovered leg");
        ExpectTop(solids, 26.97, 50.15, 4.0, "E just before the top's end");
        ExpectNoSolid(solids, 27.05, 50.15, "E just past the top's end");

        ExpectTop(solids, 6, 40.15, 2.5, "F before the dip");
        ExpectTop(solids, 13, 40.15, 2.5, "F after the dip");
        ExpectNoSolid(solids, 10, 40.15, "F in the dip");
        int fPieces = solids.Count(b => b.GetBoundingBox(true) is var box && box.Min.Y > 39 && box.Max.Y < 41);
        if (fPieces != 2)
            Failures.Add($"F: expected 2 solids either side of the dip, got {fPieces}");
        Console.WriteLine($"  F pieces: {fPieces}");

        foreach (double x in new[] { 42.6, 45.0, 50.0, 53.1, 55.0, 58.4 })
            ExpectTop(solids, x, CurveY(x) + 0.15, ArchZ(x), $"G arched top at x {x}", tolerance: 0.01);

        ExpectTop(solids, 50, 30.15, RingZ(50), "H south side");
        ExpectTop(solids, 54.85, 35, RingZ(54.85), "H east side");
        ExpectTop(solids, 45.15, 35, RingZ(45.15), "H west side");
        ExpectTop(solids, 50, 39.85, RingZ(50), "H north side");

        ExpectTop(solids, 65, 50.15, 6.5, "J ring under the top");
        ExpectTop(solids, 69.85, 55, 6.5, "J ring round the corner");
        ExpectTop(solids, 62.03, 50.15, 6.5, "J just inside the top's start");
        ExpectNoSolid(solids, 61.97, 50.15, "J just before the top's start");
        ExpectTop(solids, 69.85, 56.97, 6.5, "J just inside the top's end");
        ExpectNoSolid(solids, 69.85, 57.03, "J just past the top's end");
        ExpectNoSolid(solids, 65, 59.85, "J far side");

        ExpectNoSolid(solids, 10, 60.15, "I without a top");
        if (!HasNoWallTopDiagnostic(doc, terrain))
            Failures.Add("the wall without a top was not reported");
        Console.WriteLine($"done no fallback: {solids.Count} solids, partial leg and dip cut, curved and ring tops as drawn, wall without a top reported");
    }

    private static (object Terrain, List<Brep> Solids) Build(
        RhinoDoc doc, string name, List<Curve> walls, List<Curve> tops, double wallHeight)
    {
        using var ground = new Mesh();
        int n = 81;
        for (int j = 0; j < n; j++)
            for (int i = 0; i < n; i++)
                ground.Vertices.Add(i, j, Ground(i, j));
        for (int j = 0; j + 1 < n; j++)
            for (int i = 0; i + 1 < n; i++)
            {
                int a = j * n + i;
                ground.Faces.AddFace(a, a + 1, a + n + 1);
                ground.Faces.AddFace(a, a + n + 1, a + n);
            }
        ground.Normals.ComputeNormals();
        Guid meshId = doc.Objects.AddMesh(ground);
        object terrain = Call(_controller, "CreateTerrainFromTinMeshId", doc, meshId, name)!;
        Set(terrain, "LiveUpdateEnabled", false);
        Guid terrainId = (Guid)Get(terrain, "TerrainId");
        Call(_controller, "AddModifier", doc, terrainId, "retaining-wall");
        object wall = ((IList)Get(terrain, "Modifiers")).Cast<object>().Last(m => m.GetType().Name == "RetainingWallModifierDefinition");
        Set(wall, "MaxWallWidth", 0.5);
        Set(wall, "WallHeight", wallHeight);
        var wallIds = (IList)Get(Get(wall, "WallCurves"), "ObjectIds");
        foreach (Curve curve in walls)
            wallIds.Add(doc.Objects.AddCurve(curve));
        var topIds = (IList)Get(Get(wall, "WallTops"), "ObjectIds");
        foreach (Curve curve in tops)
            topIds.Add(doc.Objects.AddCurve(curve));
        Require((bool)Get(wall, "IsFreestanding") && !(bool)Get(wall, "GradesTerrain"), name + ": card is not freestanding");

        var buildMode = Enum.Parse(_plugin.GetType("MoleHill.Rhino.Services.TerrainBuildMode")!, "Final");
        Require((bool)Call(_controller, "BuildTerrainSynchronously", doc, Call(_controller, "GetState", doc)!, terrain, buildMode, null)!,
            name + ": build failed: " + BuildMessage(terrain));
        Call(_controller, "BakeTerrain", doc, terrainId);
        Require(((IList)Get(terrain, "BakedObjectIds")).Count > 0, name + ": bake created no outputs");

        List<Brep> solids = WallSolids(doc, terrain);
        Require(solids.Count > 0, name + ": no wall solids. " + BuildMessage(terrain));
        Require(solids.All(b => b.IsSolid && b.IsValid), name + ": a wall solid is open or invalid");

        Mesh mesh = TerrainMesh(doc, terrain);
        AssertHoleFree(mesh, name);
        double worst = 0;
        foreach (Point3d p in mesh.Vertices)
            worst = Math.Max(worst, Math.Abs(p.Z - Ground(p.X, p.Y)));
        Require(worst < 0.001, $"{name}: the walls moved the ground by {worst * 1000:0.0} mm");
        foreach (Curve curve in walls)
        {
            curve.TryGetPolyline(out Polyline points);
            foreach (Point3d p in points)
            {
                double z = TerrainZ(mesh, p.X, p.Y);
                if (!(Math.Abs(z - Ground(p.X, p.Y)) < 0.001))
                    Failures.Add($"{name}: terrain at wall curve point ({p.X:0.###}, {p.Y:0.###}) is {z:0.####}, ground {Ground(p.X, p.Y):0.####}");
            }
        }

        Console.WriteLine($"  {name}: {solids.Count} solids, ground unchanged (worst {worst * 1000:0.00} mm), terrain hole-free");
        return (terrain, solids);
    }

    private static void ExpectTop(List<Brep> solids, double x, double y, double expected, string label, double tolerance = TopTolerance)
    {
        double? top = TopAt(solids, x, y);
        string line = !top.HasValue
            ? $"{label}: no wall solid at ({x:0.##}, {y:0.##})"
            : $"{label}: top {top:0.####}, expected {expected:0.####} ({(top - expected) * 1000:0.0} mm)";
        bool ok = top.HasValue && Math.Abs(top.Value - expected) <= tolerance;
        if (!ok)
            Failures.Add(line);
        Console.WriteLine((ok ? "  ok   " : "  FAIL ") + line);
    }

    private static void ExpectNoSolid(List<Brep> solids, double x, double y, string label)
    {
        double? top = TopAt(solids, x, y);
        string line = top.HasValue ? $"{label}: expected no solid at ({x:0.##}, {y:0.##}), found a top at {top:0.###}" : $"{label}: no solid";
        if (top.HasValue)
            Failures.Add(line);
        Console.WriteLine((top.HasValue ? "  FAIL " : "  ok   ") + line);
    }

    private static double? TopAt(List<Brep> solids, double x, double y)
    {
        double? best = null;
        using var probe = new LineCurve(new Point3d(x, y, -100), new Point3d(x, y, 100));
        foreach (Brep brep in solids)
        {
            if (!Intersection.CurveBrep(probe, brep, 0.0001, out _, out Point3d[] points) || points.Length == 0)
                continue;
            double z = points.Max(p => p.Z);
            best = best.HasValue ? Math.Max(best.Value, z) : z;
        }

        return best;
    }

    private static double TerrainZ(Mesh mesh, double x, double y)
    {
        Point3d mp = mesh.ClosestPoint(new Point3d(x, y, Ground(x, y)));
        return Math.Abs(mp.X - x) < 1e-4 && Math.Abs(mp.Y - y) < 1e-4 ? mp.Z : double.NaN;
    }

    private static bool HasNoWallTopDiagnostic(RhinoDoc doc, object terrain)
    {
        object cache = Call(_controller, "GetRuntimeCache", doc.RuntimeSerialNumber, (Guid)Get(terrain, "TerrainId"))!;
        object? display = cache.GetType().GetProperty("DisplayState", Flags)!.GetValue(cache);
        if (display == null)
            return false;
        return ((IEnumerable)Get(display, "RuntimeOverlays")).Cast<object>()
            .Any(o => (Get(o, "Code")?.ToString() ?? string.Empty).Contains("wall_top", StringComparison.OrdinalIgnoreCase));
    }

    private static PolylineCurve Flat(params (double X, double Y)[] points) =>
        new(points.Select(p => new Point3d(p.X, p.Y, 0)));

    private static PolylineCurve Poly(params (double X, double Y, double Z)[] points) =>
        new(points.Select(p => new Point3d(p.X, p.Y, p.Z)));

    private static IEnumerable<RhinoObject> Baked(RhinoDoc doc, object terrain) =>
        ((IList)Get(terrain, "BakedObjectIds")).Cast<Guid>().Select(id => doc.Objects.FindId(id)).Where(o => o != null)!;

    private static List<Brep> WallSolids(RhinoDoc doc, object terrain) =>
        Baked(doc, terrain)
            .Where(o => o.Attributes.Name?.Contains(":: Wall ", StringComparison.Ordinal) == true)
            .Select(o => o.Geometry)
            .Select(g => g is Extrusion e ? e.ToBrep() : g as Brep)
            .Where(b => b != null)
            .ToList()!;

    private static Mesh TerrainMesh(RhinoDoc doc, object terrain) =>
        Baked(doc, terrain).Select(o => o.Geometry).OfType<Mesh>().OrderByDescending(m => m.Faces.Count).First();

    private static void AssertHoleFree(Mesh mesh, string label)
    {
        int nonManifold = 0;
        for (int e = 0; e < mesh.TopologyEdges.Count; e++)
            if (mesh.TopologyEdges.GetConnectedFaces(e).Length > 2)
                nonManifold++;
        int loops = (mesh.GetNakedEdges() ?? Array.Empty<Polyline>()).Length;
        Require(nonManifold == 0 && loops == 1, $"{label}: terrain has {nonManifold} non-manifold edges and {loops} border loops");
    }

    private static string BuildMessage(object terrain) => Get(terrain, "LastBuildMessage")?.ToString() ?? string.Empty;

    private static object Get(object value, string name) => value.GetType().GetProperty(name, Flags)!.GetValue(value)!;
    private static void Set(object value, string name, object data) => value.GetType().GetProperty(name, Flags)!.SetValue(value, data);
    private static object? Call(object value, string name, params object?[] args) => value.GetType().GetMethods(Flags).Single(method => method.Name == name && method.GetParameters().Length == args.Length).Invoke(value, args);
    private static void Require(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
}
