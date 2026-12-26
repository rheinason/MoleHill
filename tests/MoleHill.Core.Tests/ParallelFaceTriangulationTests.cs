using MoleHill.Core.Engine;
using MoleHill.Core.Grading;
using Xunit;

namespace MoleHill.Core.Tests;

/// <summary>
/// The splitter re-triangulates its cut faces on several threads, each with a mesher of its own. That is only
/// sound if such a mesher gives what the shared, locked one gives - also when it is reused, and beside others -
/// and if the pieces the graders moved to parallel loops still give what a plain loop gives.
/// </summary>
public class ParallelFaceTriangulationTests
{
    private static (List<double> Xy, List<(int a, int b)> Segments) CutTriangle(int seed)
    {
        var random = new Random(seed);
        var xy = new List<double> { 0, 0, 10, 0, 0, 10 };
        var segments = new List<(int a, int b)>();
        int cuts = 1 + (seed % 4);
        for (int i = 0; i < cuts; i++)
        {
            // From the bottom edge to the left edge, nested, so no two cuts cross.
            double at = 1.0 + (8.0 * (i + random.NextDouble() * 0.8) / cuts);
            int first = xy.Count / 2;
            xy.AddRange(new[] { at, 0.0, 0.0, at });
            segments.Add((first, first + 1));
        }

        return (xy, segments);
    }

    private static string Describe(TriangulationOutcome outcome)
    {
        TriangleNetExtractor.Result mesh = TriangleNetExtractor.Extract(outcome.Mesh!);
        return $"{outcome.Flags}|{string.Join(",", mesh.Xy.Select(static v => v.ToString("R")))}|" +
               $"{string.Join(",", mesh.SourceIds)}|{string.Join(",", mesh.Faces)}";
    }

    [Fact]
    public void Triangulate_ReusedOwnMeshersInParallel_MatchTheSharedMesher()
    {
        const int cases = 2000;
        var expected = new string[cases];
        for (int i = 0; i < cases; i++)
        {
            (List<double> xy, List<(int a, int b)> segments) = CutTriangle(i);
            expected[i] = Describe(TriangulationHelper.Triangulate(xy, xy.Count / 2, segments, 0, 0));
        }

        var actual = new string[cases];
        Parallel.For(0, cases, TriangulationHelper.CreateOwnMesher, (i, _, mesher) =>
        {
            (List<double> xy, List<(int a, int b)> segments) = CutTriangle(i);
            actual[i] = Describe(TriangulationHelper.Triangulate(xy, xy.Count / 2, segments, 0, 0, true, 0, mesher));
            return mesher;
        }, static _ => { });

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void Split_MoreTouchedFacesThanOneBatch_IsWatertightAndRepeatable()
    {
        const int side = 160;
        int row = side + 1;
        var vertices = new double[row * row * 3];
        for (int i = 0; i < row * row; i++)
        {
            vertices[i * 3] = i % row;
            vertices[(i * 3) + 1] = i / row;
            vertices[(i * 3) + 2] = Math.Sin(i % row * 0.1);
        }

        int[] faces = TestMeshes.GridFaces(row, row);
        var areas = new List<MeshAreaSplitter.AreaBoundary>();
        for (int i = 0; i < 16; i++)
        {
            double low = 1.37 + (i * 4.6), high = side - low;
            areas.Add(new MeshAreaSplitter.AreaBoundary(new[] { low, low, high, low, high, high, low, high }, 4));
        }

        var timings = new MeshAreaTopologySplitter.PerformanceTimings();
        MeshAreaSplitter.SplitResult first = MeshAreaTopologySplitter.Split(
            IndexedTriMesh.FromArrays(vertices, faces), areas.ToArray(), 0.01, out _, timings)!;
        MeshAreaSplitter.SplitResult second = MeshAreaTopologySplitter.Split(
            IndexedTriMesh.FromArrays(vertices, faces), areas.ToArray(), 0.01, out _)!;

        Assert.True(timings.TouchedFaceCount > 4096, $"only {timings.TouchedFaceCount} faces were cut");
        Assert.Equal(first.Vertices, second.Vertices);
        Assert.Equal(first.Faces, second.Faces);

        MeshTopologyValidator.BoundaryGraphAnalysis border = MeshTopologyValidator.AnalyzeBoundaryGraph(first.Faces, first.FaceCount);
        Assert.Equal(0, border.NonManifoldEdgeCount);
        Assert.True(border.HasSingleClosedBoundaryLoop);
    }

    [Fact]
    public void DrapeVertices_PointsOnAndOffTheTerrain_MatchesInterpolatingOneByOne()
    {
        int[] faces = TestMeshes.GridFaces(41, 41);
        var vertices = new double[41 * 41 * 3];
        for (int i = 0; i < 41 * 41; i++)
        {
            vertices[i * 3] = i % 41;
            vertices[(i * 3) + 1] = i / 41;
            vertices[(i * 3) + 2] = Math.Cos(i * 0.3);
        }

        var grid = new TerrainFaceGrid(vertices, 41 * 41, faces, faces.Length / 3);
        var random = new Random(4);
        var points = new double[9000 * 3];
        for (int i = 0; i < points.Length; i++)
            points[i] = (random.NextDouble() * 44.0) - 2.0;

        double[] draped = grid.DrapeVertices(points, 9000);

        for (int i = 0; i < 9000; i++)
        {
            Assert.Equal(points[i * 3], draped[i * 3]);
            Assert.Equal(points[(i * 3) + 1], draped[(i * 3) + 1]);
            Assert.Equal(grid.InterpolateZ(points[i * 3], points[(i * 3) + 1]), draped[(i * 3) + 2]);
        }
    }

    [Fact]
    public void GlobalPointLookup_VerticesAddedBeforeTheFirstLookup_AreFoundExceptPrivateOnes()
    {
        var vertices = new List<double> { 0, 0, 1, 5, 5, 2 };
        var lookup = new GlobalPointLookup(vertices, 0.01);

        int appended = lookup.Append(2, 2, 3);
        int hidden = lookup.AppendPrivate(3, 3, 4);

        Assert.Equal(1, lookup.Resolve(new Point2D(5.001, 5), 9));
        Assert.Equal(appended, lookup.Resolve(new Point2D(2, 2.001), 9));
        int created = lookup.Resolve(new Point2D(3, 3), 9);
        Assert.NotEqual(hidden, created);
        Assert.Equal(created, lookup.Resolve(new Point2D(3, 3.001), 9));
    }
}
