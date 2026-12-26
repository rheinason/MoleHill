using MoleHill.Core.Engine;
using TriangleNet;
using TriangleNet.Geometry;
using TriangleNet.Meshing.Algorithm;
using TriangleNet.Topology;
using Xunit;

namespace MoleHill.Core.Tests;

/// <summary>
/// A dragged breakline re-triangulates the survey every frame, so the triangulation runs in parallel and keeps
/// its triangles and scratch arrays from one rebuild to the next. None of it may show: a frame has to be the
/// terrain a cold build gives, also where cocircular points leave the diagonal to the algorithm's order.
/// </summary>
public class RebuildReuseTests
{
    private static double[] Points(string layout)
    {
        var random = new Random(7);
        var xy = new List<double>();
        for (int i = 0; i < 60; i++)
        {
            for (int j = 0; j < 60; j++)
            {
                switch (layout)
                {
                    case "grid": // every cell is a tie
                        xy.AddRange(new[] { i * 0.5, j * 0.5 });
                        break;
                    case "far grid": // ties and near ties, in coordinates that do not subtract exactly
                        xy.AddRange(new[] { 412345.678 + (i * 0.1), 7123456.789 + (j * 0.1) });
                        break;
                    case "duplicates":
                        xy.AddRange(new[] { (double)(i % 50), j % 45 });
                        break;
                    default:
                        xy.AddRange(new[] { random.NextDouble() * 100, random.NextDouble() * 100 });
                        break;
                }
            }
        }

        return xy.ToArray();
    }

    private static string Triangulate(double[] xy, int threshold, TrianglePool? pool = null)
    {
        var vertices = new Vertex[xy.Length / 2];
        for (int i = 0; i < vertices.Length; i++)
            vertices[i] = new Vertex(xy[i * 2], xy[(i * 2) + 1]) { ID = i };

        var predicates = new RobustPredicates();
        var configuration = new Configuration(() => predicates, () => pool?.Restart() ?? new TrianglePool());
        var mesh = new Dwyer { ParallelThreshold = threshold }.Triangulate(vertices, configuration);
        return string.Join(";", mesh.Triangles.Select(static t =>
            $"{t.ID}:{t.GetVertexID(0)},{t.GetVertexID(1)},{t.GetVertexID(2)}" +
            $"/{t.GetNeighborID(0)},{t.GetNeighborID(1)},{t.GetNeighborID(2)}"));
    }

    [Theory]
    [InlineData("grid")]
    [InlineData("far grid")]
    [InlineData("duplicates")]
    [InlineData("random")]
    public void Dwyer_InParallel_GivesTheSameTrianglesInTheSameOrder(string layout)
    {
        double[] xy = Points(layout);
        string serial = Triangulate(xy, threshold: 0);

        foreach (int threshold in new[] { 4, 5, 64, 1000 })
            Assert.Equal(serial, Triangulate(xy, threshold));
    }

    [Fact]
    public void Dwyer_ReusedPool_GivesTheSameTrianglesAsAFreshOne()
    {
        var pool = new TrianglePool();
        foreach (string layout in new[] { "random", "grid", "duplicates", "far grid", "grid" })
        {
            double[] xy = Points(layout);
            Assert.Equal(Triangulate(xy, 0), Triangulate(xy, 64, pool));
            Assert.Equal(Triangulate(xy, 0), Triangulate(xy, 0, pool));
        }
    }

    [Fact]
    public void VertexSorter_AlternatingCuts_GiveOneOrderWhateverThePivots()
    {
        // The halves of a large array are partitioned in parallel with pivots of their own, which is sound
        // only while the order does not depend on the pivots.
        int[] Order(int seed)
        {
            var vertices = new Vertex[30_000];
            for (int i = 0; i < vertices.Length; i++)
                {
                int cell = (int)(i * 7919L % vertices.Length); // a shuffled 200 x 150 grid
                vertices[i] = new Vertex(cell % 200, cell / 200) { ID = i };
            }

            TriangleNet.Tools.VertexSorter.Sort(vertices, seed);
            for (int i = 1; i < vertices.Length; i++)
                Assert.False(vertices[i].X == vertices[i - 1].X && vertices[i].Y == vertices[i - 1].Y);
            TriangleNet.Tools.VertexSorter.Alternate(vertices, vertices.Length, seed);
            return vertices.Select(static v => v.ID).ToArray();
        }

        Assert.Equal(Order(1), Order(2));
    }

    [Fact]
    public void TrianglePool_ReservedButNeverTaken_StillHandsOutTriangles()
    {
        var pool = new TrianglePool();
        Assert.True(pool.TryReserve(3000));
        pool.Take(5);
        pool.Restart();

        for (int i = 0; i < 4000; i++)
        {
            Triangle triangle = pool.Get();
            Assert.Equal(i, triangle.ID);
        }
    }

    [Fact]
    public void RobustPredicates_ReusedInstance_MatchesAFreshOneOnNearDegenerateInput()
    {
        var random = new Random(3);
        var reused = new RobustPredicates();
        int nonZero = 0;
        for (int i = 0; i < 20_000; i++)
        {
            // Corners of a turned square, each nudged by a few units in the last place: too close to call in
            // plain arithmetic, so every stage of the exact path runs, over whatever the last call left behind.
            double cx = random.NextDouble() * 1000, cy = random.NextDouble() * 1000;
            double angle = random.NextDouble() * Math.PI, radius = 0.001 + random.NextDouble();
            var p = new Point[4];
            for (int k = 0; k < 4; k++)
            {
                double a = angle + (k * Math.PI / 2);
                p[k] = new Point(
                    cx + (radius * Math.Cos(a)) + ((random.Next(3) - 1) * 1e-13),
                    cy + (radius * Math.Sin(a)) + ((random.Next(3) - 1) * 1e-13));
            }

            var fresh = new RobustPredicates();
            double expected = fresh.InCircle(p[0], p[1], p[2], p[3]);
            Assert.Equal(expected, reused.InCircle(p[0], p[1], p[2], p[3]));
            if (expected != 0)
                nonZero++;

            var middle = new Point((p[0].X + p[2].X) / 2, (p[0].Y + p[2].Y) / 2);
            Assert.Equal(
                fresh.CounterClockwise(p[0], middle, p[2]),
                reused.CounterClockwise(p[0], middle, p[2]));
        }

        Assert.True(nonZero > 1000);
    }

    private static (double[] Xy, double[] Z, int[] Segments) Survey(double shift)
    {
        var xy = new List<double>();
        for (int i = 0; i < 70; i++)
        {
            for (int j = 0; j < 70; j++)
                xy.AddRange(new[] { (double)i, j });
        }

        var segments = new List<int>();
        int first = xy.Count / 2;
        for (int i = 0; i < 20; i++)
        {
            xy.AddRange(new[] { 10.3 + (i * 2.0) + shift, 20.7 + (i * 1.1) + (shift * 0.5) });
            if (i > 0)
                segments.AddRange(new[] { first + i - 1, first + i });
        }

        double[] z = Enumerable.Range(0, xy.Count / 2).Select(static i => Math.Sin(i * 0.1)).ToArray();
        return (xy.ToArray(), z, segments.ToArray());
    }

    private static TinResult Build(TinEngine engine, (double[] Xy, double[] Z, int[] Segments) input, Func<bool>? cancel = null)
    {
        TinResult? result = engine.Build(
            input.Xy, input.Z, input.Segments, QualitySettings.None, out _, shouldCancel: cancel);
        Assert.NotNull(result);
        return result!;
    }

    [Fact]
    public void Build_AfterAFarLargerTerrain_MatchesAColdBuild()
    {
        var engine = new TinEngine();
        double[] xy = Enumerable.Range(0, 60_000).SelectMany(static i => new[] { i % 300, (double)(i / 300) }).ToArray();
        Build(engine, (xy, new double[xy.Length / 2], Array.Empty<int>()));

        AssertSame(Build(new TinEngine(), Survey(0)), Build(engine, Survey(0)));
    }

    private static void AssertSame(TinResult expected, TinResult actual)
    {
        Assert.Equal(expected.Vertices, actual.Vertices);
        Assert.Equal(expected.Faces, actual.Faces);
        Assert.Equal(expected.SourceIds, actual.SourceIds);
    }

    [Fact]
    public void Build_DraggedBreakline_EveryFrameMatchesAColdBuild()
    {
        var engine = new TinEngine();
        for (int frame = 0; frame < 12; frame++)
        {
            var input = Survey(frame * 0.37);
            AssertSame(Build(new TinEngine(), input), Build(engine, input));
        }
    }

    [Fact]
    public void Build_CancelledRebuild_LeavesTheLastTerrainUsable()
    {
        var engine = new TinEngine();
        Build(engine, Survey(0));
        var settled = Survey(1.3);
        TinResult last = Build(engine, settled);

        // Cancel at a spread of points through the rebuild, which asks about 20 times at this size.
        foreach (int after in new[] { 0, 1, 2, 9, 18 })
        {
            int polls = 0;
            Assert.Throws<OperationCanceledException>(
                () => Build(engine, Survey(2.6), () => ++polls > after));
        }

        var mask = new bool[last.VertexCount];
        Array.Fill(mask, true);
        int edges = 0;
        Assert.True(engine.VisitConstraintEdges(last, mask, (_, _) => edges++));
        Assert.True(edges >= settled.Segments.Length / 2);

        // One point more, which edits the kept mesh: it has to still be the settled one.
        double[] xy = settled.Xy.Concat(new[] { 3.4, 5.6 }).ToArray();
        double[] z = settled.Z.Append(42.0).ToArray();
        TinResult edited = Build(engine, (xy, z, settled.Segments));
        Assert.Equal(last.VertexCount + 1, edited.VertexCount);
        Assert.Equal(last.FaceCount + 2, edited.FaceCount);
        AssertSame(Build(new TinEngine(), Survey(2.6)), Build(engine, Survey(2.6)));
    }
}
