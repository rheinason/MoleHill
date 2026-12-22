using MoleHill.Core.Engine;
using MoleHill.Core.Processing;
using Xunit;

namespace MoleHill.Core.Tests;

public class SurfaceSimplifierTests
{
    [Fact]
    public void Simplify_PlanarGrid_ReturnsSmallerCertifiedMesh()
    {
        BuildGrid(12, static (_, _) => 3.0, out double[] vertices, out int[] faces);

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options { MaximumDeviation = 0.0, NumericalTolerance = 1e-8 });

        Assert.Equal(SurfaceSimplifier.TerminationReason.ToleranceSatisfied, result.Termination);
        Assert.True(result.Reduced, result.Diagnostic);
        Assert.InRange(result.MaximumDeviation, 0.0, 1e-8);
        Assert.True(result.HasEqualDomain);
    }

    [Fact]
    public void Simplify_RollingGrid_ReturnsSmallerMeshWithinBound()
    {
        BuildGrid(16, static (x, y) => Math.Sin(x * 0.22) + Math.Cos(y * 0.17), out double[] vertices, out int[] faces);

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options { MaximumDeviation = 0.08, NumericalTolerance = 1e-8 });

        Assert.Equal(SurfaceSimplifier.TerminationReason.ToleranceSatisfied, result.Termination);
        Assert.True(result.Reduced, result.Diagnostic);
        Assert.InRange(result.MaximumDeviation, 0.0, 0.08);
    }

    [Fact]
    public void Simplify_StraightBreakline_KeepsTheLineWithoutItsMiddlePoints()
    {
        const int size = 12;
        BuildGrid(size, static (x, y) => x * 0.1 + y * 0.2, out double[] vertices, out int[] faces);
        int row = size + 1;
        var segments = new int[size * 2];
        for (int x = 0; x < size; x++)
        {
            segments[x * 2] = (size / 2 * row) + x;
            segments[x * 2 + 1] = (size / 2 * row) + x + 1;
        }

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, segments,
            new SurfaceSimplifier.Options { MaximumDeviation = 0.0, NumericalTolerance = 1e-8 });

        Assert.Equal(SurfaceSimplifier.TerminationReason.ToleranceSatisfied, result.Termination);
        Assert.True(result.Reduced, result.Diagnostic);
        Assert.InRange(result.OutputVertexCount, 4, 6);
        AssertLineKept(result, Enumerable.Range(0, row).Select(x => (size / 2 * row) + x), vertices, 1e-6);
    }

    [Fact]
    public void Simplify_FlatGround_KeepsOnlyTheBorderCorners()
    {
        BuildGrid(40, static (x, y) => (0.1 * x) - (0.05 * y), out double[] vertices, out int[] faces);

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options { MaximumDeviation = 0.01, NumericalTolerance = 1e-3 });

        Assert.Equal(SurfaceSimplifier.TerminationReason.ToleranceSatisfied, result.Termination);
        Assert.Equal(4, result.OutputVertexCount);
    }

    /// <summary>A border straight in plan but rolling in height gets back the points its height needs.</summary>
    [Fact]
    public void Simplify_RollingBorder_ThinsItWithinTheDeviation()
    {
        const int size = 80;
        BuildGrid(size, static (x, _) => 3.0 * Math.Sin(x / 10.0), out double[] vertices, out int[] faces);

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options { MaximumDeviation = 0.05, NumericalTolerance = 1e-3 });

        Assert.Equal(SurfaceSimplifier.TerminationReason.ToleranceSatisfied, result.Termination);
        int border = MeshTopologyValidator.AnalyzeBoundaryGraph(result.Faces, result.OutputFaceCount).BoundaryEdgeCount;
        Assert.InRange(border, 20, size * 2);
        SurfaceDeviationEvaluator.Result verification = SurfaceDeviationEvaluator.Evaluate(
            vertices, faces, result.Vertices, result.Faces);
        Assert.True(verification.HasEqualDomain, verification.FailureReason);
        Assert.InRange(verification.MaximumDeviation, 0.0, 0.051);
    }

    /// <summary>
    /// A breakline is held to its drawn height far more tightly than the ground is to the deviation, and keeps
    /// its bends.
    /// </summary>
    [Fact]
    public void Simplify_BentRollingBreakline_StaysOnItsLineInHeightToo()
    {
        const int size = 40, row = size + 1;
        BuildGrid(size, static (x, y) => 0.4 * Math.Sin((x + y) / 6.0), out double[] vertices, out int[] faces);
        int[] line = Enumerable.Range(5, 16).Select(x => (20 * row) + x)
            .Concat(Enumerable.Range(21, 12).Select(y => (y * row) + 20)).ToArray();
        int[] segments = line.Zip(line.Skip(1)).SelectMany(static pair => new[] { pair.First, pair.Second }).ToArray();

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, segments,
            new SurfaceSimplifier.Options { MaximumDeviation = 0.5, NumericalTolerance = 1e-3, LineTolerance = 5e-4 });

        Assert.Equal(SurfaceSimplifier.TerminationReason.ToleranceSatisfied, result.Termination);
        Assert.True(result.OutputVertexCount < 100, result.Diagnostic);
        AssertLineKept(result, line, vertices, 1e-3);
    }

    private static void AssertLineKept(
        SurfaceSimplifier.Result result, IEnumerable<int> line, double[] vertices, double tolerance)
    {
        double[] points = line.SelectMany(i => new[] { vertices[i * 3], vertices[(i * 3) + 1], vertices[(i * 3) + 2] }).ToArray();
        ConstraintPolyline[] constraint =
            [new ConstraintPolyline(points, points.Length / 3, IsClosed: false, PreserveInputElevation: true)];
        Assert.True(SurfaceConstraintEdgeResolver.TryResolve(
            result.Vertices, result.Faces, constraint, tolerance, out _, out string? failure), failure);
    }

    [Fact]
    public void Simplify_ZeroToleranceOnNonPlanarGrid_FallsBackHonestlyWhenNeeded()
    {
        BuildGrid(8, static (x, y) => Math.Sin(x * 0.7) * Math.Cos(y * 0.4), out double[] vertices, out int[] faces);

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options { MaximumDeviation = 0.0, NumericalTolerance = 1e-10, MaximumRounds = 3 });

        if (result.Termination != SurfaceSimplifier.TerminationReason.ToleranceSatisfied)
        {
            Assert.Same(vertices, result.Vertices);
            Assert.Same(faces, result.Faces);
            Assert.Equal(0.0, result.MaximumDeviation);
            Assert.True(result.HasEqualDomain);
        }
        else
        {
            Assert.Equal(0.0, result.MaximumDeviation, 9);
        }
    }

    [Fact]
    public void Simplify_DegenerateProjectedFace_ReturnsUnsupportedFallback()
    {
        double[] vertices = { 0, 0, 0, 0, 0, 1, 1, 0, 0 };
        int[] faces = { 0, 1, 2 };

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(), new SurfaceSimplifier.Options { MaximumDeviation = 1.0 });

        Assert.Equal(SurfaceSimplifier.TerminationReason.UnsupportedInput, result.Termination);
        Assert.False(result.Reduced);
    }

    [Fact]
    public void Simplify_StackedXyFaces_ReturnsUnsupportedFallback()
    {
        double[] vertices =
        {
            0, 0, 0, 1, 0, 0, 0, 1, 0,
            0, 0, 2, 1, 0, 2, 0, 1, 2
        };
        int[] faces = { 0, 1, 2, 3, 4, 5 };

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(), new SurfaceSimplifier.Options { MaximumDeviation = 1.0 });

        Assert.Equal(SurfaceSimplifier.TerminationReason.UnsupportedInput, result.Termination);
        Assert.False(result.Reduced);
        Assert.Same(vertices, result.Vertices);
        Assert.Same(faces, result.Faces);
    }

    [Fact]
    public void Simplify_InputWithDuplicatedInteriorSeam_NeverReturnsCrackedCandidate()
    {
        double[] vertices =
        {
            0, 0, 0, 1, 0, 0, 1, 1, 0,
            0, 0, 0, 1, 1, 0, 0, 1, 0
        };
        int[] faces = { 0, 1, 2, 3, 4, 5 };

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options { MaximumDeviation = 0.0, NumericalTolerance = 1e-8 });

        Assert.False(result.Reduced);
        Assert.NotEqual(SurfaceSimplifier.TerminationReason.ToleranceSatisfied, result.Termination);
        Assert.Same(vertices, result.Vertices);
        Assert.Same(faces, result.Faces);
    }

    [Fact]
    public void Simplify_NearVerticalSingleValuedStrip_RemainsVerifiable()
    {
        const double spacing = 1e-4;
        BuildGrid(6, static (x, y) => (x * 20.0) + (y * 0.01), out double[] vertices, out int[] faces);
        for (int vertex = 0; vertex < vertices.Length / 3; vertex++)
            vertices[vertex * 3] *= spacing;

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options { MaximumDeviation = 1e-6, NumericalTolerance = 1e-10 });

        Assert.Equal(SurfaceSimplifier.TerminationReason.ToleranceSatisfied, result.Termination);
        Assert.True(result.Reduced, result.Diagnostic);
        SurfaceDeviationEvaluator.Result verification = SurfaceDeviationEvaluator.Evaluate(
            vertices, faces, result.Vertices, result.Faces,
            new SurfaceDeviationEvaluator.Options { NumericalTolerance = 1e-10 });
        Assert.True(verification.HasEqualDomain, verification.FailureReason);
        Assert.InRange(verification.MaximumDeviation, 0.0, 1e-6);
    }

    [Fact]
    public void Simplify_GridWithHole_PreservesDomainAndBoundaryTopology()
    {
        BuildGridWithHole(10, 4, 6, out double[] vertices, out int[] faces);

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options { MaximumDeviation = 0.03, NumericalTolerance = 1e-8 });

        Assert.Equal(SurfaceSimplifier.TerminationReason.ToleranceSatisfied, result.Termination);
        Assert.True(result.Reduced, result.Diagnostic);
        SurfaceDeviationEvaluator.Result verification = SurfaceDeviationEvaluator.Evaluate(
            vertices, faces, result.Vertices, result.Faces);
        Assert.True(verification.HasEqualDomain, verification.FailureReason);
        MeshTopologyValidator.BoundaryGraphAnalysis topology =
            MeshTopologyValidator.AnalyzeBoundaryGraph(result.Faces, result.OutputFaceCount);
        Assert.Equal(2, topology.BoundaryComponentCount);
        Assert.False(topology.HasOpenBoundaryChains);
        Assert.Equal(0, topology.NonManifoldEdgeCount);
    }

    [Fact]
    public void Simplify_DisconnectedPlanarIslands_PreservesBothComponents()
    {
        BuildGrid(5, static (_, _) => 1.0, out double[] firstVertices, out int[] firstFaces);
        BuildGrid(5, static (_, _) => 1.0, out double[] secondVertices, out int[] secondFaces);
        for (int vertex = 0; vertex < secondVertices.Length / 3; vertex++)
            secondVertices[vertex * 3] += 10.0;
        double[] vertices = firstVertices.Concat(secondVertices).ToArray();
        int offset = firstVertices.Length / 3;
        int[] faces = firstFaces.Concat(secondFaces.Select(index => index + offset)).ToArray();

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options { MaximumDeviation = 0.0, NumericalTolerance = 1e-8 });

        Assert.Equal(SurfaceSimplifier.TerminationReason.ToleranceSatisfied, result.Termination);
        Assert.True(result.Reduced, result.Diagnostic);
        SurfaceDeviationEvaluator.Result verification = SurfaceDeviationEvaluator.Evaluate(
            vertices, faces, result.Vertices, result.Faces);
        Assert.True(verification.HasEqualDomain, verification.FailureReason);
        Assert.Equal(2, MeshTopologyValidator.AnalyzeBoundaryGraph(result.Faces, result.OutputFaceCount).BoundaryComponentCount);
    }

    [Fact]
    public void Simplify_AllEdgesRequired_ReturnsInputWithNoReductionReason()
    {
        BuildGrid(5, static (x, y) => Math.Sin(x) + Math.Cos(y), out double[] vertices, out int[] faces);
        int[] allEdges = UniqueEdges(faces);

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, allEdges,
            new SurfaceSimplifier.Options { MaximumDeviation = 1.0, NumericalTolerance = 1e-8 });

        Assert.Equal(SurfaceSimplifier.TerminationReason.NoReductionAchieved, result.Termination);
        Assert.False(result.Reduced);
        Assert.Same(vertices, result.Vertices);
        Assert.Same(faces, result.Faces);
    }

    [Fact]
    public void Simplify_DoesNotMutateInputArrays()
    {
        BuildGrid(10, static (x, y) => Math.Sin(x * 0.2) + y * 0.03, out double[] vertices, out int[] faces);
        double[] originalVertices = (double[])vertices.Clone();
        int[] originalFaces = (int[])faces.Clone();

        _ = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options { MaximumDeviation = 0.05, NumericalTolerance = 1e-8 });

        Assert.Equal(originalVertices, vertices);
        Assert.Equal(originalFaces, faces);
    }

    [Fact]
    public void Simplify_CancelledDuringWork_ThrowsWithoutPartialResult()
    {
        BuildGrid(20, static (x, y) => Math.Sin(x * 0.2) + Math.Cos(y * 0.3), out double[] vertices, out int[] faces);
        int observations = 0;

        Assert.Throws<OperationCanceledException>(() => SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options
            {
                MaximumDeviation = 0.01,
                NumericalTolerance = 1e-8,
                ShouldCancel = () => ++observations > 3
            }));
        Assert.True(observations > 3);
    }

    [Fact]
    public void Simplify_TargetVertexCount_ReturnsCertifiedMeshAtOrBelowCap()
    {
        BuildGrid(16, static (x, y) => Math.Sin(x * 0.22) + Math.Cos(y * 0.17), out double[] vertices, out int[] faces);

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options
            {
                Mode = SurfaceSimplifier.SimplificationMode.TargetVertexCount,
                TargetVertexCount = 120,
                NumericalTolerance = 1e-8
            });

        Assert.Equal(SurfaceSimplifier.TerminationReason.TargetCountSatisfied, result.Termination);
        Assert.True(result.Reduced, result.Diagnostic);
        Assert.InRange(result.OutputVertexCount, 3, 120);
        SurfaceDeviationEvaluator.Result independent = SurfaceDeviationEvaluator.Evaluate(
            vertices, faces, result.Vertices, result.Faces);
        Assert.True(independent.HasEqualDomain, independent.FailureReason);
        Assert.Equal(independent.MaximumDeviation, result.MaximumDeviation, 10);
    }

    [Fact]
    public void Simplify_TargetBelowMandatorySet_ReturnsExplicitUnchangedFailure()
    {
        BuildGrid(8, static (x, y) => Math.Sin(x) + y, out double[] vertices, out int[] faces);

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, UniqueEdges(faces),
            new SurfaceSimplifier.Options
            {
                Mode = SurfaceSimplifier.SimplificationMode.TargetVertexCount,
                TargetVertexCount = 20
            });

        Assert.Equal(SurfaceSimplifier.TerminationReason.MandatorySetExceedsTarget, result.Termination);
        Assert.False(result.Reduced);
        Assert.Same(vertices, result.Vertices);
        Assert.Same(faces, result.Faces);
    }

    [Fact]
    public void Simplify_TargetAtInputCount_ReturnsInputUnchanged()
    {
        BuildGrid(6, static (x, y) => x - y, out double[] vertices, out int[] faces);

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options
            {
                Mode = SurfaceSimplifier.SimplificationMode.TargetVertexCount,
                TargetVertexCount = vertices.Length / 3
            });

        Assert.Equal(SurfaceSimplifier.TerminationReason.TargetCountSatisfied, result.Termination);
        Assert.False(result.Reduced);
        Assert.Equal(0, result.Rounds);
        Assert.Same(vertices, result.Vertices);
        Assert.Same(faces, result.Faces);
    }

    [Fact]
    public void Simplify_TargetVertexCount_IsDeterministic()
    {
        BuildGrid(14, static (x, y) => Math.Sin(x * 0.3) - Math.Cos(y * 0.2), out double[] vertices, out int[] faces);
        var options = new SurfaceSimplifier.Options
        {
            Mode = SurfaceSimplifier.SimplificationMode.TargetVertexCount,
            TargetVertexCount = 100,
            NumericalTolerance = 1e-8
        };

        SurfaceSimplifier.Result first = SurfaceSimplifier.Simplify(vertices, faces, Array.Empty<int>(), options);
        SurfaceSimplifier.Result second = SurfaceSimplifier.Simplify(vertices, faces, Array.Empty<int>(), options);

        Assert.Equal(first.Termination, second.Termination);
        Assert.Equal(first.MaximumDeviation, second.MaximumDeviation);
        Assert.Equal(first.Vertices, second.Vertices);
        Assert.Equal(first.Faces, second.Faces);
    }

    [Fact]
    public void Simplify_TargetCountAtRoundLimit_ReportsErrorForReturnedCandidate()
    {
        BuildGrid(16, static (x, y) => Math.Sin(x * 0.22) + Math.Cos(y * 0.17), out double[] vertices, out int[] faces);

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options
            {
                Mode = SurfaceSimplifier.SimplificationMode.TargetVertexCount,
                TargetVertexCount = 140,
                MaximumRounds = 1,
                NumericalTolerance = 1e-8
            });
        SurfaceDeviationEvaluator.Result verification = SurfaceDeviationEvaluator.Evaluate(
            vertices, faces, result.Vertices, result.Faces);

        Assert.Equal(SurfaceSimplifier.TerminationReason.TargetCountSatisfied, result.Termination);
        Assert.Equal(1, result.Rounds);
        Assert.True(verification.HasEqualDomain, verification.FailureReason);
        Assert.Equal(verification.MaximumDeviation, result.MaximumDeviation, 10);
    }

    /// <summary>A pad's edges run between grid vertices, so its error sits along creases, not at vertices.</summary>
    [Fact]
    public void Simplify_PadWithBatters_KeepsFewVerticesWithinBound()
    {
        BuildGrid(100, PadWithBatters, out double[] vertices, out int[] faces);

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options { MaximumDeviation = 0.05, NumericalTolerance = 1e-3 });

        Assert.Equal(SurfaceSimplifier.TerminationReason.ToleranceSatisfied, result.Termination);
        Assert.InRange(result.OutputVertexCount - result.ProtectedVertexCount, 1, 1000);
        SurfaceDeviationEvaluator.Result verification = SurfaceDeviationEvaluator.Evaluate(
            vertices, faces, result.Vertices, result.Faces);
        Assert.True(verification.HasEqualDomain, verification.FailureReason);
        Assert.InRange(verification.MaximumDeviation, 0.0, 0.051);
    }

    [Fact]
    public void Simplify_PadWithBattersToVertexCount_SpendsTheBudgetOnTheWorstErrors()
    {
        BuildGrid(100, PadWithBatters, out double[] vertices, out int[] faces);

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options
            {
                Mode = SurfaceSimplifier.SimplificationMode.TargetVertexCount,
                TargetVertexCount = 1500,
                NumericalTolerance = 1e-3
            });

        Assert.Equal(SurfaceSimplifier.TerminationReason.TargetCountSatisfied, result.Termination);
        Assert.InRange(result.OutputVertexCount, 3, 1500);
        Assert.InRange(result.MaximumDeviation, 0.0, 0.05);
    }

    /// <summary>A 5 mm wide, 3 m high wall face on an axis-aligned grid, its ends on the terrain border.</summary>
    [Fact]
    public void Simplify_AxisAlignedWall_ReducesWithinBound()
    {
        const int size = 100, wall = 50;
        BuildGrid(size, static (x, y) => (0.5 * Math.Sin(x / 20.0)) + (0.01 * y) + (x > wall ? 3.0 : 0.0),
            out double[] vertices, out int[] faces);
        for (int y = 0; y <= size; y++)
            vertices[((y * (size + 1)) + wall + 1) * 3] = wall + 0.005;

        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options { MaximumDeviation = 0.05, NumericalTolerance = 1e-3 });

        Assert.Equal(SurfaceSimplifier.TerminationReason.ToleranceSatisfied, result.Termination);
        Assert.InRange(result.OutputVertexCount, 3, vertices.Length / 9);
    }

    private static double PadWithBatters(double x, double y)
    {
        double ground = (0.03 * x) + (0.4 * Math.Sin(y / 40.0));
        double outside = Math.Max(Math.Abs(x - 50.0) - 20.0, Math.Abs(y - 50.0) - 15.0);
        return outside <= 0.0 ? 4.0 : Math.Max(ground, 4.0 - (outside / 3.0));
    }

    private static void BuildGrid(int size, Func<double, double, double> elevation, out double[] vertices, out int[] faces)
    {
        vertices = TestMeshes.GridVertices(size + 1, size + 1, 1.0, elevation);
        faces = TestMeshes.GridFaces(size + 1, size + 1);
    }

    private static void BuildGridWithHole(int size, int holeMin, int holeMax, out double[] vertices, out int[] faces)
    {
        BuildGrid(size, static (x, y) => (x * 0.01) + (y * 0.02), out vertices, out int[] allFaces);
        var kept = new List<int>(allFaces.Length);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            if (x >= holeMin && x < holeMax && y >= holeMin && y < holeMax)
                continue;
            int offset = (y * size + x) * 6;
            for (int i = 0; i < 6; i++) kept.Add(allFaces[offset + i]);
        }
        faces = kept.ToArray();
    }

    private static int[] UniqueEdges(int[] faces)
    {
        var edges = new HashSet<long>(IndexedMeshTools.EdgeKeyComparer.Instance);
        for (int face = 0; face < faces.Length / 3; face++)
        {
            int a = faces[face * 3], b = faces[face * 3 + 1], c = faces[face * 3 + 2];
            edges.Add(IndexedMeshTools.GetEdgeKey(a, b));
            edges.Add(IndexedMeshTools.GetEdgeKey(b, c));
            edges.Add(IndexedMeshTools.GetEdgeKey(c, a));
        }
        return edges.OrderBy(key => key)
            .SelectMany(key => new[] { (int)(key >> 32), (int)(key & 0xffffffffL) })
            .ToArray();
    }
}
