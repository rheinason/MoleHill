using MoleHill.Core.Engine;
using MoleHill.Core.Sculpting;
using Xunit;

namespace MoleHill.Core.Tests;

public class SculptFaceIndexTests
{
    /// <summary>n x n cells, spaced so one side is far denser than the other, as graded terrain is.</summary>
    internal static (double[] Vertices, int[] Faces) UnevenGrid(int n)
    {
        int w = n + 1;
        var vertices = new double[w * w * 3];
        var faces = new List<int>();
        for (int j = 0; j < w; j++)
        {
            for (int i = 0; i < w; i++)
            {
                int v = (j * w + i) * 3;
                vertices[v] = 100.0 * Math.Pow(i / (double)n, 3);
                vertices[v + 1] = j;
                vertices[v + 2] = Math.Sin(i * 0.3) + Math.Cos(j * 0.2);
                if (i < n && j < n)
                {
                    int a = j * w + i;
                    faces.AddRange(new[] { a, a + 1, a + w + 1, a, a + w + 1, a + w });
                }
            }
        }

        return (vertices, faces.ToArray());
    }

    [Theory]
    [InlineData(10, 12, 8, 14)]
    [InlineData(-50, 3, -50, 3)]    // over the corner
    [InlineData(-500, 500, -500, 500)]
    [InlineData(200, 300, 0, 10)]   // off the terrain
    public void CollectFaces_Rectangle_HoldsEveryFaceMeetingItInOrder(double minX, double maxX, double minY, double maxY)
    {
        (double[] v, int[] faces) = UnevenGrid(40);
        int faceCount = faces.Length / 3;
        var caster = new SculptRayCaster(v, v.Length / 3, faces, faceCount);

        List<int> found = caster.CollectFaces(minX, maxX, minY, maxY);

        Assert.Equal(found.Distinct().OrderBy(f => f), found);
        var set = found.ToHashSet();
        for (int f = 0; f < faceCount; f++)
        {
            var xs = Enumerable.Range(0, 3).Select(c => v[faces[f * 3 + c] * 3]).ToArray();
            var ys = Enumerable.Range(0, 3).Select(c => v[faces[f * 3 + c] * 3 + 1]).ToArray();
            if (xs.Min() <= maxX && xs.Max() >= minX && ys.Min() <= maxY && ys.Max() >= minY)
                Assert.Contains(f, set);
        }
    }

    [Fact]
    public void Rasterize_WithFaceIndex_WritesTheSameFieldAsAFullScan()
    {
        (double[] v, int[] faces) = UnevenGrid(40);
        int vertexCount = v.Length / 3;
        var caster = new SculptRayCaster(v, vertexCount, faces, faces.Length / 3);
        var baseZ = Enumerable.Range(0, vertexCount).Select(i => v[i * 3 + 2]).ToArray();
        for (int i = 0; i < vertexCount; i++)
            v[i * 3 + 2] += Math.Max(0.0, 3.0 - Math.Abs(v[i * 3] - 20.0)) * Math.Max(0.0, 3.0 - Math.Abs(v[i * 3 + 1] - 20.0));
        var mesh = new IndexedTriMesh(v, vertexCount, faces, faces.Length / 3);

        var scanned = new SculptDisplacementField(0.25);
        var indexed = new SculptDisplacementField(0.25);
        SculptFieldRasterizer.Rasterize(mesh, baseZ, scanned, 17, 23, 17, 23);
        SculptFieldRasterizer.Rasterize(mesh, baseZ, indexed, 17, 23, 17, 23, faceIndex: caster);

        Assert.False(scanned.IsEmpty);
        Assert.Equal(scanned.Tiles.Keys.OrderBy(k => k), indexed.Tiles.Keys.OrderBy(k => k));
        foreach (var (key, samples) in scanned.Tiles)
            Assert.Equal(samples, indexed.Tiles[key]);
    }
}
