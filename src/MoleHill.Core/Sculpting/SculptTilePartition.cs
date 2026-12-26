namespace MoleHill.Core.Sculpting;

/// <summary>
/// Splits a mesh's faces into spatially compact tiles of about equal size, each with its own local vertex
/// numbering, so a sculpt session can draw the terrain as many small meshes. A viewport re-uploads a whole
/// mesh when one of its vertices moves; with tiles a dab re-uploads only the ground under the brush.
///
/// Sculpting moves Z only, so the partition is made once per session. Vertices on a tile seam are repeated
/// in every tile that uses them; <see cref="CopiesOf"/> lists the copies, which a caller must keep equal.
/// </summary>
public sealed class SculptTilePartition
{
    private const int CellsPerAxis = 512; // Morton keys need a power of two
    public const int DefaultFacesPerTile = 32768;

    /// <summary>One tile: the terrain vertices it uses, and its faces in local vertex numbers.</summary>
    public sealed record Tile(int[] SourceVertices, int[] Faces);

    private readonly int[] _copyOffsets;
    private readonly (int Tile, int LocalVertex)[] _copies;

    public SculptTilePartition(
        double[] vertices, int vertexCount, int[] faces, int faceCount, int facesPerTile = DefaultFacesPerTile)
    {
        TileOfFace = new int[faceCount];
        int[] order = OrderFacesByCell(vertices, vertexCount, faces, faceCount);
        int tileCount = (int)(((long)faceCount + facesPerTile - 1) / facesPerTile);
        Tiles = new Tile[tileCount];

        var localOf = new int[vertexCount];
        Array.Fill(localOf, -1);
        var copyCounts = new int[vertexCount + 1];
        var source = new List<int>();
        for (int t = 0; t < tileCount; t++)
        {
            // Even shares: a fixed size would leave a sliver of a last tile.
            int start = (int)((long)faceCount * t / tileCount);
            int end = (int)((long)faceCount * (t + 1) / tileCount);
            source.Clear();
            var local = new int[(end - start) * 3];
            for (int k = start; k < end; k++)
            {
                int f = order[k];
                TileOfFace[f] = t;
                for (int corner = 0; corner < 3; corner++)
                {
                    int v = faces[f * 3 + corner];
                    if (localOf[v] < 0)
                    {
                        localOf[v] = source.Count;
                        source.Add(v);
                        copyCounts[v + 1]++;
                    }

                    local[(k - start) * 3 + corner] = localOf[v];
                }
            }

            foreach (int v in source)
                localOf[v] = -1;
            Tiles[t] = new Tile(source.ToArray(), local);
        }

        for (int v = 0; v < vertexCount; v++)
            copyCounts[v + 1] += copyCounts[v];
        _copyOffsets = copyCounts;
        _copies = new (int, int)[copyCounts[vertexCount]];
        var cursors = (int[])copyCounts.Clone();
        for (int t = 0; t < tileCount; t++)
        {
            int[] vertexOfLocal = Tiles[t].SourceVertices;
            for (int i = 0; i < vertexOfLocal.Length; i++)
                _copies[cursors[vertexOfLocal[i]]++] = (t, i);
        }
    }

    public Tile[] Tiles { get; }

    /// <summary>The tile holding each face.</summary>
    public int[] TileOfFace { get; }

    /// <summary>Every tile-local copy of a terrain vertex (more than one on a seam).</summary>
    public ReadOnlySpan<(int Tile, int LocalVertex)> CopiesOf(int vertex) =>
        _copies.AsSpan(_copyOffsets[vertex], _copyOffsets[vertex + 1] - _copyOffsets[vertex]);

    /// <summary>Faces sorted along a Morton curve over a uniform grid (counting sort, stable), so any run of
    /// consecutive faces covers a compact patch however unevenly the terrain is triangulated.</summary>
    private static int[] OrderFacesByCell(double[] vertices, int vertexCount, int[] faces, int faceCount)
    {
        double minX = double.MaxValue, minY = double.MaxValue, maxX = double.MinValue, maxY = double.MinValue;
        for (int i = 0; i < vertexCount; i++)
        {
            minX = Math.Min(minX, vertices[i * 3]);
            maxX = Math.Max(maxX, vertices[i * 3]);
            minY = Math.Min(minY, vertices[i * 3 + 1]);
            maxY = Math.Max(maxY, vertices[i * 3 + 1]);
        }

        double span = Math.Max(maxX - minX, maxY - minY);
        double scale = span > 0.0 ? CellsPerAxis / span : 0.0;
        var keys = new int[faceCount];
        var starts = new int[CellsPerAxis * CellsPerAxis + 1];
        for (int f = 0; f < faceCount; f++)
        {
            int a = faces[f * 3] * 3, b = faces[f * 3 + 1] * 3, c = faces[f * 3 + 2] * 3;
            double x = (vertices[a] + vertices[b] + vertices[c]) / 3.0;
            double y = (vertices[a + 1] + vertices[b + 1] + vertices[c + 1]) / 3.0;
            int column = Math.Clamp((int)((x - minX) * scale), 0, CellsPerAxis - 1);
            int row = Math.Clamp((int)((y - minY) * scale), 0, CellsPerAxis - 1);
            keys[f] = SpreadBits(column) | (SpreadBits(row) << 1);
            starts[keys[f] + 1]++;
        }

        for (int k = 1; k < starts.Length; k++)
            starts[k] += starts[k - 1];
        var order = new int[faceCount];
        for (int f = 0; f < faceCount; f++)
            order[starts[keys[f]]++] = f;
        return order;
    }

    private static int SpreadBits(int value)
    {
        value = (value | (value << 8)) & 0x00FF00FF;
        value = (value | (value << 4)) & 0x0F0F0F0F;
        value = (value | (value << 2)) & 0x33333333;
        return (value | (value << 1)) & 0x55555555;
    }
}
