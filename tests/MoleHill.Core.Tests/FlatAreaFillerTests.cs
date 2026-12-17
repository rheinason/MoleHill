using System.Diagnostics;
using System.Globalization;
using MoleHill.Core.Engine;
using MoleHill.Core.Processing;
using Xunit;
using Xunit.Abstractions;

namespace MoleHill.Core.Tests;

public class FlatAreaFillerTests
{
    private readonly ITestOutputHelper _output;

    public FlatAreaFillerTests(ITestOutputHelper output) => _output = output;

    /// <summary>
    /// A U-shaped contour at z=10 bending up a valley: higher ground (a z=20 contour) beyond its tip and
    /// sides, the valley mouth opening onto a z=0 contour. The lobe's inside triangulates into flat
    /// triangles; the fill must leave none, keep every contour edge, and put every added point strictly
    /// between the lobe's level and the next contour down.
    /// </summary>
    [Fact]
    public void Fill_ContourLobe_RemovesFlatTrianglesAndKeepsContours()
    {
        var lobe = new List<double>();
        // Lobe: up the left side, round the tip, down the right side; narrow (4 wide), long (30).
        for (int i = 0; i <= 15; i++) lobe.AddRange(new[] { -2.0, i * 2.0, 10.0 });
        for (int i = 1; i < 6; i++)
        {
            double a = Math.PI - i * Math.PI / 6;
            lobe.AddRange(new[] { 2.0 * Math.Cos(a), 30.0 + 2.0 * Math.Sin(a), 10.0 });
        }
        for (int i = 15; i >= 0; i--) lobe.AddRange(new[] { 2.0, i * 2.0, 10.0 });

        var outer = new List<double>();
        for (int i = 0; i <= 20; i++) outer.AddRange(new[] { -12.0 + i * 1.2, 45.0, 20.0 });
        var mouth = new List<double>();
        for (int i = 0; i <= 20; i++) mouth.AddRange(new[] { -12.0 + i * 1.2, -10.0, 0.0 });

        (TinResult tin, TinEngine engine) = Triangulate(new[] { lobe.ToArray(), outer.ToArray(), mouth.ToArray() });
        int flatBefore = CountFlat(tin.Vertices, tin.Faces, tin.FaceCount);
        Assert.True(flatBefore > 0, "the lobe should triangulate with flat triangles");

        FlatAreaFiller.Result? filled = FlatAreaFiller.Fill(
            tin.Vertices, tin.VertexCount, tin.Faces, tin.FaceCount, tin.SourceIds,
            (mask, visit) => engine.VisitConstraintEdges(tin, mask, visit), 1e-6);

        Assert.NotNull(filled);
        int flatInLobe = CountFlatAt(filled!.Vertices, filled.Faces, filled.FaceCount, 10.0);
        Assert.Equal(0, flatInLobe);
        for (int v = tin.VertexCount; v < filled.VertexCount; v++)
        {
            double z = filled.Vertices[v * 3 + 2];
            Assert.InRange(z, 0.0 + 1e-9, 10.0 - 1e-9);
        }

        // Every original constraint edge is still an edge.
        var edges = IndexedMeshTools.CreateEdgeKeySet();
        for (int f = 0; f < filled.FaceCount; f++)
            for (int k = 0; k < 3; k++)
                edges.Add(IndexedMeshTools.GetEdgeKey(filled.Faces[f * 3 + k], filled.Faces[f * 3 + (k + 1) % 3]));
        var all = new bool[tin.VertexCount];
        Array.Fill(all, true);
        int constraintCount = 0;
        engine.VisitConstraintEdges(tin, all, (a, b) =>
        {
            constraintCount++;
            Assert.Contains(IndexedMeshTools.GetEdgeKey(a, b), edges);
        });
        Assert.True(constraintCount > 0);

        AssertManifoldAndOriented(filled.Faces, filled.FaceCount, filled.Vertices);
    }

    /// <summary>A closed contour with nothing inside is a summit: its interior rises, below one interval.</summary>
    [Fact]
    public void Fill_ClosedContourSummit_RisesInsideBelowOneInterval()
    {
        var top = new List<double>();
        for (int i = 0; i < 24; i++)
        {
            double a = i * Math.PI * 2 / 24;
            top.AddRange(new[] { 10 * Math.Cos(a), 10 * Math.Sin(a), 30.0 });
        }
        top.AddRange(top.Take(3));
        var lower = new List<double>();
        for (int i = 0; i < 24; i++)
        {
            double a = i * Math.PI * 2 / 24;
            lower.AddRange(new[] { 20 * Math.Cos(a), 20 * Math.Sin(a), 20.0 });
        }
        lower.AddRange(lower.Take(3));

        (TinResult tin, TinEngine engine) = Triangulate(new[] { top.ToArray(), lower.ToArray() });
        FlatAreaFiller.Result? filled = FlatAreaFiller.Fill(
            tin.Vertices, tin.VertexCount, tin.Faces, tin.FaceCount, tin.SourceIds,
            (mask, visit) => engine.VisitConstraintEdges(tin, mask, visit), 1e-6);

        Assert.NotNull(filled);
        Assert.Equal(0, CountFlatAt(filled!.Vertices, filled.Faces, filled.FaceCount, 30.0));
        for (int v = tin.VertexCount; v < filled.VertexCount; v++)
            Assert.InRange(filled.Vertices[v * 3 + 2], 30.0 + 1e-9, 40.0);
        AssertManifoldAndOriented(filled.Faces, filled.FaceCount, filled.Vertices);
    }

    [Fact]
    public void Fill_NoFlatTriangles_ReturnsNull()
    {
        double[] xyz = { 0, 0, 0, 1, 0, 1, 0, 1, 2 };
        int[] faces = { 0, 1, 2 };
        Assert.Null(FlatAreaFiller.Fill(xyz, 3, faces, 1, null, (_, _) => true, 1e-9));
    }

    /// <summary>
    /// Probe on a real contour export. Set MOLEHILL_FLATFILL_POLYS to a text file of polylines
    /// ("P layer|closed|count" then "x y z" lines) and optionally MOLEHILL_FLATFILL_LAYERS (comma list of
    /// layer substrings) and MOLEHILL_FLATFILL_CLIP ("xmin,ymin,xmax,ymax"). Writes timings, and an OBJ of
    /// before/after to MOLEHILL_FLATFILL_OUT when set.
    /// </summary>
    [Fact]
    public void Probe_RealContours()
    {
        string? path = Environment.GetEnvironmentVariable("MOLEHILL_FLATFILL_POLYS");
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
            return;
        string[] layers = (Environment.GetEnvironmentVariable("MOLEHILL_FLATFILL_LAYERS") ?? "kurvar")
            .Split(',', StringSplitOptions.RemoveEmptyEntries);
        double[]? clip = Environment.GetEnvironmentVariable("MOLEHILL_FLATFILL_CLIP")?
            .Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray();

        var polylines = ReadPolylines(path, layers, clip);
        _output.WriteLine($"{polylines.Count} polylines, {polylines.Sum(p => p.Length / 3):N0} vertices");

        var sw = Stopwatch.StartNew();
        var processed = TerrainConstraintPreprocessor.ProcessSeparately(Array.Empty<double[]>(), polylines, 0.01);
        var contours = processed.Contours.Where(p => p != null).Select(p => p!).ToList();
        var data = BreaklineDiscretizer.Process(contours);
        var merged = PointCloudProcessor.Merge(Array.Empty<double>(), 0, data, 0.01);
        _output.WriteLine($"prep {sw.ElapsedMilliseconds} ms: {merged.VertexCount:N0} vertices, {merged.SegmentCount:N0} segments");

        var engine = new TinEngine();
        sw.Restart();
        TinResult? tin = engine.Build(merged.XyCoords, merged.ZValues, merged.Segments, QualitySettings.None,
            out string? error, useConvexHull: true, boundaryPeelSettings: BoundaryTrianglePeelSettings.Disabled,
            includeEdgeTopology: false);
        long tinMs = sw.ElapsedMilliseconds;
        Assert.True(tin != null, error);
        _output.WriteLine($"TIN {tinMs} ms: {tin!.VertexCount:N0} vertices, {tin.FaceCount:N0} faces, {CountFlat(tin.Vertices, tin.Faces, tin.FaceCount):N0} flat");

        FlatAreaFiller.Result? filled = null;
        for (int run = 0; run < 4; run++)
        {
            sw.Restart();
            filled = FlatAreaFiller.Fill(tin.Vertices, tin.VertexCount, tin.Faces, tin.FaceCount, tin.SourceIds,
                (mask, visit) => engine.VisitConstraintEdges(tin, mask, visit), 1e-5);
            _output.WriteLine($"fill run {run}: {sw.ElapsedMilliseconds} ms");
        }

        Assert.NotNull(filled);
        _output.WriteLine(
            $"fill: {filled!.FlatFaceCount:N0} flat faces, {filled.RegionCount:N0} regions, +{filled.AddedVertexCount:N0} vertices, " +
            $"{filled.UnresolvedFlatFaceCount:N0} unresolved, {CountFlat(filled.Vertices, filled.Faces, filled.FaceCount):N0} flat after");
        AssertManifoldAndOriented(filled.Faces, filled.FaceCount, filled.Vertices);

        string? outDir = Environment.GetEnvironmentVariable("MOLEHILL_FLATFILL_OUT");
        if (!string.IsNullOrEmpty(outDir))
        {
            Directory.CreateDirectory(outDir);
            WriteObj(Path.Combine(outDir, "before.obj"), tin.Vertices, tin.VertexCount, tin.Faces, tin.FaceCount);
            WriteObj(Path.Combine(outDir, "after.obj"), filled.Vertices, filled.VertexCount, filled.Faces, filled.FaceCount);
        }
    }

    private static (TinResult Tin, TinEngine Engine) Triangulate(IReadOnlyList<double[]> polylines)
    {
        var data = BreaklineDiscretizer.Process(polylines);
        var merged = PointCloudProcessor.Merge(Array.Empty<double>(), 0, data, 1e-6);
        var engine = new TinEngine();
        TinResult? tin = engine.Build(merged.XyCoords, merged.ZValues, merged.Segments, QualitySettings.None,
            out string? error, boundaryPeelSettings: BoundaryTrianglePeelSettings.Disabled);
        Assert.True(tin != null, error);
        return (tin!, engine);
    }

    private static int CountFlat(double[] xyz, int[] faces, int faceCount)
    {
        int count = 0;
        for (int f = 0; f < faceCount; f++)
        {
            double z0 = xyz[faces[f * 3] * 3 + 2], z1 = xyz[faces[f * 3 + 1] * 3 + 2], z2 = xyz[faces[f * 3 + 2] * 3 + 2];
            if (Math.Max(z0, Math.Max(z1, z2)) - Math.Min(z0, Math.Min(z1, z2)) <= 1e-6)
                count++;
        }
        return count;
    }

    private static int CountFlatAt(double[] xyz, int[] faces, int faceCount, double level)
    {
        int count = 0;
        for (int f = 0; f < faceCount; f++)
        {
            bool all = true;
            for (int k = 0; k < 3; k++)
                all &= Math.Abs(xyz[faces[f * 3 + k] * 3 + 2] - level) <= 1e-6;
            if (all) count++;
        }
        return count;
    }

    private static void AssertManifoldAndOriented(int[] faces, int faceCount, double[] xyz)
    {
        var directed = new HashSet<(int, int)>();
        var counts = IndexedMeshTools.CountFaceEdges(faces, faceCount);
        foreach (int c in counts.Values)
            Assert.InRange(c, 1, 2);
        for (int f = 0; f < faceCount; f++)
        {
            int a = faces[f * 3], b = faces[f * 3 + 1], c = faces[f * 3 + 2];
            Assert.True(directed.Add((a, b)) && directed.Add((b, c)) && directed.Add((c, a)), "inconsistent winding");
            double cross = (xyz[b * 3] - xyz[a * 3]) * (xyz[c * 3 + 1] - xyz[a * 3 + 1]) -
                           (xyz[b * 3 + 1] - xyz[a * 3 + 1]) * (xyz[c * 3] - xyz[a * 3]);
            Assert.True(cross > 0, $"face {f} is inverted or degenerate in plan");
        }
    }

    private static List<double[]> ReadPolylines(string path, string[] layers, double[]? clip)
    {
        var result = new List<double[]>();
        using var reader = new StreamReader(path);
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            if (!line.StartsWith("P ", StringComparison.Ordinal))
                continue;
            string[] head = line[2..].Split('|');
            int count = int.Parse(head[2], CultureInfo.InvariantCulture);
            bool closed = head[1] == "1";
            bool keep = layers.Any(l => head[0].Contains(l, StringComparison.OrdinalIgnoreCase));
            var pts = new List<double>(count * 3);
            var run = new List<double>();
            for (int i = 0; i < count; i++)
            {
                string[] p = reader.ReadLine()!.Split(' ');
                if (!keep) continue;
                double x = double.Parse(p[0], CultureInfo.InvariantCulture);
                double y = double.Parse(p[1], CultureInfo.InvariantCulture);
                double z = double.Parse(p[2], CultureInfo.InvariantCulture);
                bool inside = clip == null || (x >= clip[0] && y >= clip[1] && x <= clip[2] && y <= clip[3]);
                if (inside)
                {
                    run.Add(x); run.Add(y); run.Add(z);
                }
                else
                {
                    if (run.Count >= 6) result.Add(run.ToArray());
                    run.Clear();
                    closed = false;
                }
            }
            if (!keep) continue;
            if (closed && run.Count >= 9 && clip == null)
            {
                run.Add(run[0]); run.Add(run[1]); run.Add(run[2]);
            }
            if (run.Count >= 6) result.Add(run.ToArray());
        }
        return result;
    }

    private static void WriteObj(string path, double[] xyz, int vertexCount, int[] faces, int faceCount)
    {
        using var w = new StreamWriter(path);
        for (int i = 0; i < vertexCount; i++)
            w.WriteLine(string.Create(CultureInfo.InvariantCulture, $"v {xyz[i * 3]} {xyz[i * 3 + 1]} {xyz[i * 3 + 2]}"));
        for (int f = 0; f < faceCount; f++)
            w.WriteLine($"f {faces[f * 3] + 1} {faces[f * 3 + 1] + 1} {faces[f * 3 + 2] + 1}");
    }
}
