using Rhino.Geometry;

namespace MoleHill.Shared;

/// <summary>
/// The one place either host orients an output mesh: consistent face winding, then vertex normals.
/// </summary>
/// <remarks>
/// Only orientation lives here. The Rhino host's <c>RhinoGeometryConversions.NormalizeMeshInPlace</c>
/// also welds, culls and caches, which would renumber the vertices of a mesh that carries per-vertex
/// colours, so a coloured analysis mesh calls this rather than that.
/// </remarks>
internal static class MeshNormalOrientation
{
    /// <summary>
    /// Unifies face winding, then computes vertex normals, so the normals always describe the final
    /// winding. Safe for any mesh, welded or not.
    /// </summary>
    public static void UnifyAndComputeNormals(Mesh mesh)
    {
        mesh.UnifyNormals();
        mesh.Normals.ComputeNormals();
    }

    /// <summary>
    /// <see cref="UnifyAndComputeNormals"/> for a mesh whose coincident vertices are already shared -
    /// just welded, or a TIN Core built - skipping <c>UnifyNormals</c> when no directed edge repeats.
    /// </summary>
    /// <remarks>
    /// Only valid on a welded mesh. <c>UnifyNormals</c> works on mesh topology, which treats vertices at
    /// the same position as one, but <see cref="HasConsistentWinding"/> reads raw vertex indices. On an
    /// unwelded mesh no directed edge can repeat, so the check always passes and a face wound the wrong
    /// way across a seam of duplicate vertices would never be flipped.
    /// </remarks>
    public static void UnifyAndComputeNormalsWelded(Mesh mesh)
    {
        if (!HasConsistentWinding(mesh))
            mesh.UnifyNormals();
        mesh.Normals.ComputeNormals();
    }

    /// <summary>
    /// Computes vertex normals for a mesh whose winding the caller has already proven consistent on its welded
    /// arrays (<c>MeshArrayNormalizer.TryNormalize</c> returned true), so <c>UnifyNormals</c> has nothing to do.
    /// </summary>
    public static void ComputeNormalsConsistentlyWound(Mesh mesh) => mesh.Normals.ComputeNormals();

    /// <summary>
    /// True when no directed edge occurs twice, which on a welded mesh is exactly the condition under
    /// which <c>UnifyNormals</c> has nothing to flip: two faces that share an edge are consistently wound
    /// when they traverse it in opposite directions, and an inconsistent pair (or a non-manifold edge,
    /// which always has two uses in one direction) repeats a directed edge. A mesh holding any quad
    /// reports false, so <c>UnifyNormals</c> still decides for it.
    /// </summary>
    /// <remarks>
    /// <c>UnifyNormals</c> was ~40 ms of every normalization on a 111k-face terrain, and every mesh-producing
    /// stage normalizes its output, which the grading stages have already oriented upward. This check groups
    /// the edges by the vertex they leave, a fraction of that.
    /// </remarks>
    public static bool HasConsistentWinding(Mesh mesh)
    {
        int faceCount = mesh.Faces.Count;
        if (faceCount == 0)
            return true;

        // Rented, not allocated: at 111k faces the edge buffers are ~2.7 MB, large-object-heap allocations
        // per normalization, and the full collections those provoked landed inside whatever stage ran
        // next (measured as +40 ms on the cold build's Ponding analysis, which had not changed).
        int vertexCount = mesh.Vertices.Count;
        int edgeCount = faceCount * 3;
        System.Buffers.ArrayPool<int> pool = System.Buffers.ArrayPool<int>.Shared;
        int[] lastFrom = pool.Rent(vertexCount);
        int[] target = pool.Rent(edgeCount);
        int[] previous = pool.Rent(edgeCount);
        try
        {
            // The edges leaving each vertex form a chain, a handful long, which every new one is held against.
            Array.Fill(lastFrom, -1, 0, vertexCount);
            for (int face = 0; face < faceCount; face++)
            {
                MeshFace meshFace = mesh.Faces[face];
                if (meshFace.IsQuad ||
                    !TryAdd(face * 3, meshFace.A, meshFace.B) ||
                    !TryAdd((face * 3) + 1, meshFace.B, meshFace.C) ||
                    !TryAdd((face * 3) + 2, meshFace.C, meshFace.A))
                {
                    return false;
                }
            }

            return true;
        }
        finally
        {
            pool.Return(lastFrom);
            pool.Return(target);
            pool.Return(previous);
        }

        bool TryAdd(int edge, int from, int to)
        {
            int first = lastFrom[from];
            for (int other = first; other >= 0; other = previous[other])
            {
                if (target[other] == to)
                    return false;
            }

            target[edge] = to;
            previous[edge] = first;
            lastFrom[from] = edge;
            return true;
        }
    }
}
