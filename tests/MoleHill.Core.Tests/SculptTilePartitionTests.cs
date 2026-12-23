using MoleHill.Core.Sculpting;
using Xunit;
using static MoleHill.Core.Tests.SculptFaceIndexTests;

namespace MoleHill.Core.Tests;

public class SculptTilePartitionTests
{
    [Fact]
    public void Constructor_UnevenTerrain_TilesHoldEveryFaceOnceInEvenShares()
    {
        (double[] vertices, int[] faces) = UnevenGrid(40);
        var partition = new SculptTilePartition(vertices, vertices.Length / 3, faces, faces.Length / 3, facesPerTile: 500);

        Assert.Equal(7, partition.Tiles.Length);
        Assert.All(partition.Tiles, tile => Assert.InRange(tile.Faces.Length / 3, 450, 500));

        static (int, int, int) Key(int a, int b, int c) => (a, b, c);
        var expected = Enumerable.Range(0, faces.Length / 3)
            .Select(f => (partition.TileOfFace[f], Key(faces[f * 3], faces[f * 3 + 1], faces[f * 3 + 2]))).ToHashSet();
        var actual = partition.Tiles.SelectMany((tile, t) => Enumerable.Range(0, tile.Faces.Length / 3)
            .Select(f => (t, Key(
                tile.SourceVertices[tile.Faces[f * 3]],
                tile.SourceVertices[tile.Faces[f * 3 + 1]],
                tile.SourceVertices[tile.Faces[f * 3 + 2]])))).ToList();
        Assert.Equal(faces.Length / 3, actual.Count);
        Assert.True(expected.SetEquals(actual));
    }

    [Fact]
    public void CopiesOf_EveryVertex_ListsExactlyTheTilesThatUseIt()
    {
        (double[] vertices, int[] faces) = UnevenGrid(30);
        int vertexCount = vertices.Length / 3;
        var partition = new SculptTilePartition(vertices, vertexCount, faces, faces.Length / 3, facesPerTile: 300);

        int copies = 0, seamVertices = 0;
        for (int v = 0; v < vertexCount; v++)
        {
            foreach ((int tile, int local) in partition.CopiesOf(v))
                Assert.Equal(v, partition.Tiles[tile].SourceVertices[local]);
            copies += partition.CopiesOf(v).Length;
            if (partition.CopiesOf(v).Length > 1)
                seamVertices++;
        }

        Assert.Equal(partition.Tiles.Sum(tile => tile.SourceVertices.Length), copies);
        Assert.True(seamVertices > 0);
    }

    [Fact]
    public void Constructor_SmallOrEmptyMesh_MakesOneOrNoTile()
    {
        (double[] vertices, int[] faces) = UnevenGrid(4);
        Assert.Single(new SculptTilePartition(vertices, vertices.Length / 3, faces, faces.Length / 3).Tiles);
        Assert.Empty(new SculptTilePartition(Array.Empty<double>(), 0, Array.Empty<int>(), 0).Tiles);
    }
}
