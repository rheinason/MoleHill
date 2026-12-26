using MoleHill.Core.Engine;
using Xunit;

namespace MoleHill.Core.Tests;

public sealed class VerticalSlabTests
{
    [Theory]
    [InlineData(1.0)]
    [InlineData(1000.0)] // the same ground drawn in millimetres
    public void Build_SlopingSurface_IsClosedAndHoldsAreaTimesThickness(double unit)
    {
        VerticalSlab piece = Assert.Single(VerticalSlab.FromSurface(Grid(unit, (_, _) => true)));

        IndexedTriMesh solid = piece.Build(0.12 * unit, 0.27 * unit);

        AssertClosedAndConsistentlyWound(solid);
        Assert.Equal(16.0 * 0.15, Volume(solid) / Math.Pow(unit, 3), 9);
        Assert.Equal(-0.27 * unit, Enumerable.Range(0, solid.VertexCount).Min(i => solid.Vertices[i * 3 + 2]), 6);
    }

    [Fact]
    public void Build_SurfaceWithAHole_WallsTheHoleToo()
    {
        VerticalSlab piece = Assert.Single(VerticalSlab.FromSurface(Grid(1.0, (i, j) => i != 1 || j != 1)));

        IndexedTriMesh solid = piece.Build(0.0, 0.5);

        AssertClosedAndConsistentlyWound(solid);
        Assert.Equal(15.0 * 0.5, Volume(solid), 9);
    }

    [Fact]
    public void FromSurface_PiecesTouchingAtAPoint_AreSeparateSolids()
    {
        IReadOnlyList<VerticalSlab> pieces = VerticalSlab.FromSurface(Grid(1.0, (i, j) => i < 2 == j < 2));

        Assert.Equal(2, pieces.Count);
        Assert.All(pieces, piece =>
        {
            IndexedTriMesh solid = piece.Build(0.0, 1.0);
            AssertClosedAndConsistentlyWound(solid);
            Assert.Equal(4.0, Volume(solid), 9);
        });
    }

    [Fact]
    public void Build_WithoutThickness_IsRefused() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => VerticalSlab.FromSurface(Grid(1.0, (_, _) => true))[0].Build(0.2, 0.2));

    /// <summary>A 4 x 4 grid of unit squares rising along X, keeping the squares asked for.</summary>
    private static IndexedTriMesh Grid(double unit, Func<int, int, bool> keep)
    {
        var vertices = new List<double>();
        for (int j = 0; j <= 4; j++)
        {
            for (int i = 0; i <= 4; i++)
                vertices.AddRange(new[] { i * unit, j * unit, i * 0.25 * unit });
        }

        var faces = new List<int>();
        for (int j = 0; j < 4; j++)
        {
            for (int i = 0; i < 4; i++)
            {
                int a = j * 5 + i;
                if (keep(i, j))
                    faces.AddRange(new[] { a, a + 1, a + 6, a, a + 6, a + 5 });
            }
        }

        return IndexedTriMesh.FromArrays(vertices.ToArray(), faces.ToArray());
    }

    private static void AssertClosedAndConsistentlyWound(IndexedTriMesh mesh)
    {
        var directed = new Dictionary<(int, int), int>();
        for (int f = 0; f < mesh.FaceCount; f++)
        {
            for (int k = 0; k < 3; k++)
            {
                var edge = (mesh.Faces[f * 3 + k], mesh.Faces[f * 3 + (k + 1) % 3]);
                directed[edge] = directed.GetValueOrDefault(edge) + 1;
            }
        }

        Assert.All(directed, edge =>
        {
            Assert.Equal(1, edge.Value);
            Assert.True(directed.ContainsKey((edge.Key.Item2, edge.Key.Item1)));
        });
    }

    /// <summary>Signed volume: positive only when the faces point outwards.</summary>
    private static double Volume(IndexedTriMesh mesh)
    {
        double total = 0.0;
        for (int f = 0; f < mesh.FaceCount; f++)
        {
            double[] p = Enumerable.Range(0, 3).SelectMany(k => mesh.Vertices.Skip(mesh.Faces[f * 3 + k] * 3).Take(3)).ToArray();
            total += p[0] * (p[4] * p[8] - p[5] * p[7]) - p[1] * (p[3] * p[8] - p[5] * p[6]) + p[2] * (p[3] * p[7] - p[4] * p[6]);
        }

        return total / 6.0;
    }
}
