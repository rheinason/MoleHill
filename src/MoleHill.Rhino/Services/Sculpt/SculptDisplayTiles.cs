using MoleHill.Core.Sculpting;
using Rhino.Geometry;
using RhinoMesh = Rhino.Geometry.Mesh;

namespace MoleHill.Rhino.Services;

/// <summary>
/// The sculpt session's working mesh, cut into tiles for drawing. Rhino re-uploads a whole mesh to the GPU
/// after any vertex of it moves, so one working mesh made every dab's frame cost in proportion to the terrain:
/// 9 ms at 524k faces, 35 ms at 2.1M. Drawn as ~32k-face tiles the same edit costs 3-4 ms at either size.
/// Smaller tiles lose it again to draw calls (10 ms at 2.1M with 8k faces each).
///
/// The working mesh stays the session's mesh: normals and colours are computed on it and copied here, so
/// seams shade exactly as the undivided surface, and everything that reads the preview mesh still gets it.
/// </summary>
internal sealed class SculptDisplayTiles : IDisposable
{
    private readonly RhinoMesh[] _meshes;

    public SculptDisplayTiles(RhinoMesh working, double[] vertices, int vertexCount, int[] faces, int faceCount)
    {
        Partition = new SculptTilePartition(vertices, vertexCount, faces, faceCount);
        float[] normals = working.Normals.ToFloatArray();
        System.Drawing.Color[]? colors = HasColors(working) ? working.VertexColors.ToArray() : null;
        _meshes = new RhinoMesh[Partition.Tiles.Length];
        // Each tile is a mesh of its own, built from shared arrays that are only read.
        Parallel.For(0, _meshes.Length, t => _meshes[t] = BuildTile(Partition.Tiles[t], vertices, normals, colors));
    }

    public SculptTilePartition Partition { get; }

    public IReadOnlyList<RhinoMesh> Meshes => _meshes;

    /// <summary>Copies position, normal and colour of the given working-mesh vertices to their tiles.</summary>
    public void Update(RhinoMesh working, double[] vertices, IReadOnlyList<int> changedVertices)
    {
        bool hasColors = HasColors(working);
        foreach (int v in changedVertices)
        {
            Vector3f normal = working.Normals[v];
            System.Drawing.Color color = hasColors ? working.VertexColors[v] : default;
            foreach ((int tile, int local) in Partition.CopiesOf(v))
            {
                RhinoMesh mesh = _meshes[tile];
                mesh.Vertices.SetVertex(local, vertices[v * 3], vertices[v * 3 + 1], vertices[v * 3 + 2]);
                mesh.Normals.SetNormal(local, normal);
                if (hasColors)
                    mesh.VertexColors.SetColor(local, color);
            }
        }
    }

    /// <summary>Copies every colour of the working mesh to the tiles, or clears theirs when it has none.</summary>
    public void UpdateColors(RhinoMesh working)
    {
        System.Drawing.Color[]? colors = HasColors(working) ? working.VertexColors.ToArray() : null;
        Parallel.For(0, _meshes.Length, t =>
        {
            if (colors == null)
                _meshes[t].VertexColors.Clear();
            else
                _meshes[t].VertexColors.SetColors(Array.ConvertAll(Partition.Tiles[t].SourceVertices, v => colors[v]));
        });
    }

    public void Dispose()
    {
        foreach (RhinoMesh mesh in _meshes)
            mesh.Dispose();
    }

    private static bool HasColors(RhinoMesh mesh) =>
        mesh.VertexColors.Count > 0 && mesh.VertexColors.Count == mesh.Vertices.Count;

    private static RhinoMesh BuildTile(
        SculptTilePartition.Tile tile, double[] vertices, float[] normals, System.Drawing.Color[]? colors)
    {
        int[] source = tile.SourceVertices;
        var mesh = new RhinoMesh();
        mesh.Vertices.Capacity = source.Length;
        mesh.Faces.Capacity = tile.Faces.Length / 3;
        foreach (int v in source)
            mesh.Vertices.Add(vertices[v * 3], vertices[v * 3 + 1], vertices[v * 3 + 2]);
        for (int f = 0; f < tile.Faces.Length; f += 3)
            mesh.Faces.AddFace(tile.Faces[f], tile.Faces[f + 1], tile.Faces[f + 2]);

        var tileNormals = new Vector3f[source.Length];
        for (int i = 0; i < source.Length; i++)
            tileNormals[i] = new Vector3f(normals[source[i] * 3], normals[source[i] * 3 + 1], normals[source[i] * 3 + 2]);
        mesh.Normals.SetNormals(tileNormals);
        if (colors != null)
            mesh.VertexColors.SetColors(Array.ConvertAll(source, v => colors[v]));
        return mesh;
    }
}
