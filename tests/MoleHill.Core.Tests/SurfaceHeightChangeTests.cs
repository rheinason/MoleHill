using MoleHill.Core.Analysis;
using MoleHill.Core.Engine;
using Xunit;

namespace MoleHill.Core.Tests;

public class SurfaceHeightChangeTests
{
    /// <summary>An n by n grid of unit cells whose heights come from <paramref name="height"/>.</summary>
    private static IndexedTriMesh Grid(int n, double step, Func<double, double, double> height, bool rotateCorners = false)
    {
        var vertices = new List<double>();
        for (int y = 0; y <= n; y++)
        for (int x = 0; x <= n; x++)
            vertices.AddRange(new[] { x * step, y * step, height(x * step, y * step) });

        var faces = new List<int>();
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            int a = (y * (n + 1)) + x, b = a + 1, c = a + n + 2, d = a + n + 1;
            faces.AddRange(rotateCorners ? new[] { b, c, a, d, a, c } : new[] { a, b, c, a, c, d });
        }

        return new IndexedTriMesh(vertices.ToArray(), vertices.Count / 3, faces.ToArray(), faces.Count / 3);
    }

    [Fact]
    public void Between_SameFacesInAnotherCornerOrder_FindsNoChange()
    {
        IndexedTriMesh before = Grid(6, 1.0, (x, y) => x * 0.3 + y * y);

        var change = SurfaceHeightChange.Between(before, Grid(6, 1.0, (x, y) => x * 0.3 + y * y, rotateCorners: true), 1e-6);

        Assert.Equal(0, change.ChangedFaceCount);
        Assert.Equal(before.Vertices, change.Carry(before.Vertices, before.VertexCount));
    }

    [Fact]
    public void Carry_OneRaisedVertex_MovesOnlyWhatStandsOnItsFaces()
    {
        IndexedTriMesh before = Grid(8, 1.0, (_, _) => 2.0);
        IndexedTriMesh after = Grid(8, 1.0, (x, y) => x == 4 && y == 4 ? 5.0 : 2.0);
        IndexedTriMesh fine = Grid(32, 0.25, (_, _) => 2.0);

        double[] moved = SurfaceHeightChange.Between(before, after, 1e-6).Carry(fine.Vertices, fine.VertexCount);

        for (int i = 0; i < fine.VertexCount; i++)
        {
            double x = moved[i * 3], y = moved[i * 3 + 1], z = moved[i * 3 + 2];
            if (Math.Abs(x - 4) >= 1 || Math.Abs(y - 4) >= 1)
                Assert.Equal(2.0, z);
            if (x == 4 && y == 4)
                Assert.Equal(5.0, z, 9);
            if (x == 4.5 && y == 4)
                Assert.Equal(3.5, z, 9);
        }
    }

    [Fact]
    public void Carry_MeshStandingOffTheSurface_KeepsItsOffset()
    {
        IndexedTriMesh before = Grid(4, 1.0, (x, _) => x);

        var change = SurfaceHeightChange.Between(before, Grid(4, 1.0, (x, _) => x + 3.0), 1e-6);

        Assert.Equal(3.0, change.At(1.5, 1.5, 1.5 + 0.02), 9);
    }

    [Fact]
    public void At_OutsideTheTerrain_IsZero()
    {
        var change = SurfaceHeightChange.Between(Grid(4, 1.0, (_, _) => 0), Grid(4, 1.0, (_, _) => 1), 1e-6);

        Assert.Equal(0.0, change.At(50, 50, 0));
    }

    [Fact]
    public void Carry_VertexAHairOffTheOldGround_LandsOnTheNewOne_AndASmoothedOneKeepsItsDistance()
    {
        SurfaceHeightChange change = SurfaceHeightChange.Between(Grid(4, 1.0, (_, _) => 3.0), Grid(4, 1.0, (_, _) => 4.0), 0.001);

        double[] moved = change.Carry(new[] { 1.3, 1.6, 3.0 - 9e-7, 2.2, 2.7, 3.25 }, 2);

        Assert.Equal(4.0, moved[2], 12);
        Assert.Equal(4.25, moved[5], 9);
    }

    /// <summary>Exactly, not nearly: a contour at the pad's own height is drawn wherever two corners differ at all.</summary>
    [Fact]
    public void Carry_OntoALevelPad_GivesEveryVertexTheSameHeight()
    {
        SurfaceHeightChange change = SurfaceHeightChange.Between(
            Grid(7, 1.37, (x, y) => 0.3 * x + Math.Sin(y)), Grid(7, 1.37, (_, _) => 5.0), 0.001);
        IndexedTriMesh fine = Grid(60, 0.1531, (x, y) => 0.3 * x + Math.Sin(y));

        double[] moved = change.Carry(fine.Vertices, fine.VertexCount);

        // Vertices more than the tolerance off the coarse old ground keep that distance; the flat claim is for the rest.
        double[] onGround = change.Carry(
            Enumerable.Range(0, fine.VertexCount).SelectMany(i => new[] { fine.Vertices[i * 3], fine.Vertices[i * 3 + 1],
                fine.Vertices[i * 3 + 2] - (moved[i * 3 + 2] - 5.0) }).ToArray(), fine.VertexCount);
        Assert.All(Enumerable.Range(0, fine.VertexCount), i => Assert.True(onGround[i * 3 + 2] == 5.0, $"{onGround[i * 3 + 2]:R}"));
    }

    [Fact]
    public void Carry_WhereTheOldAndNewPadOverlap_IsAsFlatAsTheRest()
    {
        // The same level ground in other triangles: nothing moved, but the vertex was a hair off it.
        SurfaceHeightChange change = SurfaceHeightChange.Between(Grid(4, 1.0, (_, _) => 5.0), Grid(5, 0.8, (_, _) => 5.0), 0.001);

        Assert.True(change.Carry(new[] { 1.3, 1.6, 5.0 + 9e-7 }, 1)[2] == 5.0);
    }

    [Fact]
    public void Between_SharedBaselineAndFacesInAnotherOrder_FindsTheSameChange()
    {
        IndexedTriMesh before = Grid(8, 1.0, (_, _) => 2.0);
        IndexedTriMesh after = Grid(8, 1.0, (x, y) => x == 4 && y == 4 ? 5.0 : 2.0);
        int[] reversed = Enumerable.Range(0, after.FaceCount).Reverse()
            .SelectMany(t => new[] { after.Faces[t * 3], after.Faces[t * 3 + 1], after.Faces[t * 3 + 2] }).ToArray();
        var baseline = new SurfaceHeightBaseline(before);

        SurfaceHeightChange inPlace = SurfaceHeightChange.Between(baseline, after, 1e-6);
        SurfaceHeightChange reordered = SurfaceHeightChange.Between(
            baseline, new IndexedTriMesh(after.Vertices, after.VertexCount, reversed, after.FaceCount), 1e-6);

        Assert.Equal(6, inPlace.ChangedFaceCount);
        Assert.Equal(6, reordered.ChangedFaceCount);
        Assert.Equal(inPlace.Carry(before.Vertices, before.VertexCount), reordered.Carry(before.Vertices, before.VertexCount));
        Assert.Equal(0, SurfaceHeightChange.Between(baseline, before, 1e-6).ChangedFaceCount);
    }

    [Fact]
    public void TraceAll_AcrossSeveralBlocks_FindsTheSegmentsTheTracerKeeps()
    {
        IndexedTriMesh mesh = Grid(100, 1.0, (x, y) => Math.Sin(x / 9) * 4 + y * 0.05);
        double[] levels = { -3, -1.5, 0, 1.5, 3 };

        var kept = new IncrementalContourTracer(mesh.Vertices, mesh.Faces, mesh.FaceCount, levels);
        List<ContourSegment> all = IncrementalContourTracer.TraceAll(mesh, levels);

        Assert.NotEmpty(all);
        Assert.Equal(kept.Segments().ToHashSet(), all.ToHashSet());
        Assert.Equal(kept.Segments().Count(), all.Count);
    }
}
