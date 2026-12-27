using MoleHill.Core.Engine;
using MoleHill.Core.Processing;
using Xunit;

namespace MoleHill.Core.Tests;

public sealed class SurfaceConstraintEdgeResolverTests
{
    /// <summary>The mesh's one long edge runs along a line drawn with more points, straight or bent off it.</summary>
    [Theory]
    [InlineData(0.0, true)]
    [InlineData(0.1, false)]
    public void ResolveEach_EdgeSpanningSeveralSegments_MatchesOnlyAStraightLine(double bend, bool expected)
    {
        double[] vertices = { 0, 0, 0, 10, 0, 0, 5, 5, 0, 5, -5, 0 };
        int[] faces = { 0, 1, 2, 1, 0, 3 };
        ConstraintPolyline[] line =
            [new ConstraintPolyline([10, 0, 0, 7, 0, 0, 4, bend, 0, 0, 0, 0], 4, IsClosed: false, PreserveInputElevation: true)];

        int[] required = SurfaceConstraintEdgeResolver.ResolveEach(vertices, faces, line, 0.001, out bool[] resolved);

        Assert.Equal(expected, resolved[0]);
        Assert.Equal(expected ? 2 : 0, required.Length);
    }

    [Fact]
    public void TryResolve_LongConstraint_MapsEveryCoincidentMeshEdge()
    {
        Grid(out double[] vertices, out int[] faces);
        var constraint = new ConstraintPolyline(
            new[] { 0.0, 1.0, 1.0, 2.0, 1.0, 3.0 }, 2, IsClosed: false, PreserveInputElevation: true);

        bool success = SurfaceConstraintEdgeResolver.TryResolve(
            vertices, faces, [constraint], 1e-8, out int[] segments, out string? failure);

        Assert.True(success, failure);
        Assert.Equal(
            new[] { IndexedMeshTools.GetEdgeKey(3, 4), IndexedMeshTools.GetEdgeKey(4, 5) }.OrderBy(key => key),
            Enumerable.Range(0, segments.Length / 2)
                .Select(i => IndexedMeshTools.GetEdgeKey(segments[i * 2], segments[i * 2 + 1]))
                .OrderBy(key => key));
    }

    [Fact]
    public void TryResolve_ConflictingElevation_ReturnsFailure()
    {
        Grid(out double[] vertices, out int[] faces);
        var constraint = new ConstraintPolyline(
            new[] { 0.0, 1.0, 8.0, 2.0, 1.0, 8.0 }, 2, IsClosed: false, PreserveInputElevation: true);

        bool success = SurfaceConstraintEdgeResolver.TryResolve(
            vertices, faces, [constraint], 1e-8, out _, out string? failure);

        Assert.False(success);
        Assert.Contains("conflicts", failure, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TryResolve_ConstraintMissingFromMesh_ReturnsFailure()
    {
        Grid(out double[] vertices, out int[] faces);
        var constraint = new ConstraintPolyline(
            new[] { 0.25, 0.25, 0.5, 1.75, 0.25, 2.0 }, 2, IsClosed: false);

        bool success = SurfaceConstraintEdgeResolver.TryResolve(
            vertices, faces, [constraint], 1e-8, out _, out string? failure);

        Assert.False(success);
        Assert.Contains("not represented", failure, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ResolveEach_OneConstraintMissingFromMesh_KeepsTheRepresentedOne()
    {
        Grid(out double[] vertices, out int[] faces);
        var onMesh = new ConstraintPolyline(
            new[] { 0.0, 1.0, 1.0, 2.0, 1.0, 3.0 }, 2, IsClosed: false, PreserveInputElevation: true);
        var offMesh = new ConstraintPolyline(
            new[] { 0.25, 0.25, 0.5, 1.75, 0.25, 2.0 }, 2, IsClosed: false);

        int[] segments = SurfaceConstraintEdgeResolver.ResolveEach(
            vertices, faces, [offMesh, onMesh], 1e-8, out bool[] resolved);

        Assert.Equal(new[] { false, true }, resolved);
        Assert.Equal(4, segments.Length);
    }

    [Fact]
    public void ResolveEach_ConstraintPartlyOffMesh_KeepsTheStretchStillOnIt()
    {
        Grid(out double[] vertices, out int[] faces);
        var halfOnMesh = new ConstraintPolyline(
            new[] { 0.0, 1.0, 1.0, 1.0, 1.0, 2.0, 1.75, 0.25, 2.0 }, 3, IsClosed: false);

        int[] segments = SurfaceConstraintEdgeResolver.ResolveEach(
            vertices, faces, [halfOnMesh], 1e-8, out bool[] resolved);

        Assert.Equal(new[] { false }, resolved);
        Assert.Equal(IndexedMeshTools.GetEdgeKey(3, 4), IndexedMeshTools.GetEdgeKey(segments[0], segments[1]));
        Assert.Equal(2, segments.Length);
    }

    [Fact]
    public void ResolveEach_ConstraintAtAnotherHeight_IsNotKept()
    {
        Grid(out double[] vertices, out int[] faces);
        var regraded = new ConstraintPolyline(
            new[] { 0.0, 1.0, 8.0, 2.0, 1.0, 8.0 }, 2, IsClosed: false, PreserveInputElevation: true);

        int[] segments = SurfaceConstraintEdgeResolver.ResolveEach(
            vertices, faces, [regraded], 1e-8, out bool[] resolved);

        Assert.Equal(new[] { false }, resolved);
        Assert.Empty(segments);
    }

    [Fact]
    public void TryResolve_ConstraintsSharingAnEdge_ResolvesBoth()
    {
        Grid(out double[] vertices, out int[] faces);
        var whole = new ConstraintPolyline(new[] { 0.0, 1.0, 1.0, 2.0, 1.0, 3.0 }, 2, IsClosed: false);
        var part = new ConstraintPolyline(new[] { 0.0, 1.0, 1.0, 1.0, 1.0, 2.0 }, 2, IsClosed: false);

        Assert.True(SurfaceConstraintEdgeResolver.TryResolve(
            vertices, faces, [whole, part], 1e-8, out int[] segments, out string? failure), failure);
        Assert.Equal(4, segments.Length);
    }

    private static void Grid(out double[] vertices, out int[] faces)
    {
        vertices =
        [
            0, 0, 0, 1, 0, 1, 2, 0, 2,
            0, 1, 1, 1, 1, 2, 2, 1, 3,
            0, 2, 2, 1, 2, 3, 2, 2, 4
        ];
        faces =
        [
            0, 1, 4, 0, 4, 3,
            1, 2, 5, 1, 5, 4,
            3, 4, 7, 3, 7, 6,
            4, 5, 8, 4, 8, 7
        ];
    }
}
