using TriangleNet.Geometry;
using TriangleNet.Meshing;
using TriangleNet.Topology;

namespace MoleHill.Core.Engine;

/// <summary>
/// Converts Triangle.NET output into stable indexed arrays and optionally retains validated native adjacency.
/// </summary>
public static class TriangleNetExtractor
{
    public sealed class Result
    {
        public double[] Xy { get; }

        public int[] SourceIds { get; }

        public int VertexCount { get; }

        public int[] Faces { get; }

        public int FaceCount { get; }

        internal NativeAdjacency? Adjacency { get; }

        internal Result(
            double[] xy,
            int[] sourceIds,
            int vertexCount,
            int[] faces,
            int faceCount,
            NativeAdjacency? adjacency)
        {
            Xy = xy;
            SourceIds = sourceIds;
            VertexCount = vertexCount;
            Faces = faces;
            FaceCount = faceCount;
            Adjacency = adjacency;
        }
    }

    internal sealed class NativeAdjacency
    {
        private readonly Triangle[] _triangles;
        private readonly int[]? _denseFaceByTriangleId;
        private readonly Dictionary<Triangle, int>? _sparseFaceByTriangle;

        public int FaceCount => _triangles.Length;

        public int BoundaryEdgeCount { get; }

        public bool IsValid { get; }

        private NativeAdjacency(
            Triangle[] triangles,
            int[]? denseFaceByTriangleId,
            Dictionary<Triangle, int>? sparseFaceByTriangle,
            int boundaryEdgeCount,
            bool isValid)
        {
            _triangles = triangles;
            _denseFaceByTriangleId = denseFaceByTriangleId;
            _sparseFaceByTriangle = sparseFaceByTriangle;
            BoundaryEdgeCount = boundaryEdgeCount;
            IsValid = isValid;
        }

        public int GetNeighborFace(int faceIndex, int localEdge)
        {
            Triangle triangle = _triangles[faceIndex];
            ITriangle? neighbor = triangle.GetNeighbor((localEdge + 2) % 3);
            return neighbor is Triangle neighborTriangle
                ? FindFace(neighborTriangle, _triangles, _denseFaceByTriangleId, _sparseFaceByTriangle)
                : -1;
        }

        internal static NativeAdjacency Create(Triangle[] triangles)
        {
            BuildFaceMap(
                triangles,
                out int[]? denseFaceByTriangleId,
                out Dictionary<Triangle, int>? sparseFaceByTriangle);

            int boundaryEdgeCount = 0;
            bool isValid = true;
            void CheckRange(int from, int to)
            {
                int boundary = 0;
                for (int face = from; face < to; face++)
                {
                    if (!Volatile.Read(ref isValid))
                        return;
                    if (!TryCheckFace(face, ref boundary))
                    {
                        Volatile.Write(ref isValid, false);
                        return;
                    }
                }

                Interlocked.Add(ref boundaryEdgeCount, boundary);
            }

            bool TryCheckFace(int face, ref int boundary)
            {
                Triangle triangle = triangles[face];
                if (ReferenceEquals(triangle.GetVertex(0), triangle.GetVertex(1)) ||
                    ReferenceEquals(triangle.GetVertex(1), triangle.GetVertex(2)) ||
                    ReferenceEquals(triangle.GetVertex(2), triangle.GetVertex(0)))
                {
                    return false;
                }

                for (int localEdge = 0; localEdge < 3; localEdge++)
                {
                    ITriangle? neighbor = triangle.GetNeighbor((localEdge + 2) % 3);
                    if (neighbor == null)
                    {
                        boundary++;
                        continue;
                    }

                    if (neighbor is not Triangle neighborTriangle)
                        return false;

                    int neighborFace = FindFace(
                        neighborTriangle,
                        triangles,
                        denseFaceByTriangleId,
                        sparseFaceByTriangle);
                    if (neighborFace < 0 ||
                        neighborFace == face ||
                        !SharesEdge(triangle, localEdge, neighborTriangle) ||
                        !HasReciprocalReference(neighborTriangle, triangle))
                    {
                        return false;
                    }
                }

                return true;
            }

            const int Batch = 8192;
            if (triangles.Length <= Batch)
                CheckRange(0, triangles.Length);
            else
                Parallel.For(0, (triangles.Length + Batch - 1) / Batch, batch =>
                    CheckRange(batch * Batch, Math.Min(triangles.Length, (batch + 1) * Batch)));

            return new NativeAdjacency(
                triangles,
                denseFaceByTriangleId,
                sparseFaceByTriangle,
                boundaryEdgeCount,
                isValid);
        }

        private static void BuildFaceMap(
            Triangle[] triangles,
            out int[]? denseFaceByTriangleId,
            out Dictionary<Triangle, int>? sparseFaceByTriangle)
        {
            int maxTriangleId = -1;
            bool hasNegativeId = false;
            for (int face = 0; face < triangles.Length; face++)
            {
                int triangleId = triangles[face].ID;
                hasNegativeId |= triangleId < 0;
                maxTriangleId = Math.Max(maxTriangleId, triangleId);
            }

            denseFaceByTriangleId = null;
            sparseFaceByTriangle = null;
            if (!hasNegativeId &&
                maxTriangleId >= 0 &&
                (long)maxTriangleId <= Math.Max((long)triangles.Length * 4, 1024))
            {
                denseFaceByTriangleId = new int[maxTriangleId + 1];
                Array.Fill(denseFaceByTriangleId, -1);
                for (int face = 0; face < triangles.Length; face++)
                {
                    int triangleId = triangles[face].ID;
                    if (denseFaceByTriangleId[triangleId] >= 0)
                    {
                        denseFaceByTriangleId = null;
                        break;
                    }

                    denseFaceByTriangleId[triangleId] = face;
                }
            }

            if (denseFaceByTriangleId != null)
                return;

            sparseFaceByTriangle = new Dictionary<Triangle, int>(triangles.Length);
            for (int face = 0; face < triangles.Length; face++)
                sparseFaceByTriangle[triangles[face]] = face;
        }

        private static int FindFace(
            Triangle triangle,
            Triangle[] triangles,
            int[]? denseFaceByTriangleId,
            Dictionary<Triangle, int>? sparseFaceByTriangle)
        {
            if (denseFaceByTriangleId != null)
            {
                int triangleId = triangle.ID;
                if ((uint)triangleId >= (uint)denseFaceByTriangleId.Length)
                    return -1;

                int face = denseFaceByTriangleId[triangleId];
                return face >= 0 && ReferenceEquals(triangles[face], triangle)
                    ? face
                    : -1;
            }

            return sparseFaceByTriangle!.GetValueOrDefault(triangle, -1);
        }

        private static bool SharesEdge(Triangle triangle, int localEdge, Triangle neighbor)
        {
            Vertex a = triangle.GetVertex(localEdge);
            Vertex b = triangle.GetVertex((localEdge + 1) % 3);
            bool hasA = false;
            bool hasB = false;
            for (int corner = 0; corner < 3; corner++)
            {
                Vertex vertex = neighbor.GetVertex(corner);
                hasA |= ReferenceEquals(vertex, a);
                hasB |= ReferenceEquals(vertex, b);
            }

            return hasA && hasB;
        }

        private static bool HasReciprocalReference(Triangle neighbor, Triangle triangle)
        {
            for (int localVertex = 0; localVertex < 3; localVertex++)
            {
                if (ReferenceEquals(neighbor.GetNeighbor(localVertex), triangle))
                    return true;
            }

            return false;
        }
    }

    public static Result Extract(IMesh mesh) => Extract(mesh, includeNativeAdjacency: false);

    internal static Result Extract(IMesh mesh, bool includeNativeAdjacency)
    {
        Triangle[] meshTriangles = mesh.Triangles.ToArray();
        var allVerts = new List<Vertex>(mesh.Vertices.Count);
        foreach (var v in mesh.Vertices)
            allVerts.Add(v);

        // Corner vertices are looked up by reference. A vertex's ID nearly always finds it directly; the
        // dictionary is only for the rest (IDs that repeat, or are -1 after an incremental edit).
        var indexById = new int[allVerts.Count];
        Array.Fill(indexById, -1);
        Dictionary<Vertex, int>? vertRefToIdx = null;
        for (int i = 0; i < allVerts.Count; i++)
        {
            int id = allVerts[i].ID;
            if ((uint)id < (uint)indexById.Length && indexById[id] < 0)
                indexById[id] = i;
            else
                (vertRefToIdx ??= new Dictionary<Vertex, int>(ReferenceEqualityComparer.Instance))[allVerts[i]] = i;
        }

        int faceCount = meshTriangles.Length;
        var faces = new int[faceCount * 3];
        for (int i = 0; i < faceCount; i++)
        {
            for (int k = 0; k < 3; k++)
            {
                Vertex v = meshTriangles[i].GetVertex(k);
                int index = (uint)v.ID < (uint)indexById.Length ? indexById[v.ID] : -1;
                if (index < 0 || !ReferenceEquals(allVerts[index], v))
                {
                    vertRefToIdx ??= new Dictionary<Vertex, int>(ReferenceEqualityComparer.Instance);
                    if (!vertRefToIdx.TryGetValue(v, out index))
                    {
                        index = allVerts.Count;
                        vertRefToIdx[v] = index;
                        allVerts.Add(v);
                    }
                }

                faces[i * 3 + k] = index;
            }
        }

        int vertexCount = allVerts.Count;
        var xy = new double[vertexCount * 2];
        var sourceIds = new int[vertexCount];
        for (int i = 0; i < vertexCount; i++)
        {
            var vertex = allVerts[i];
            xy[i * 2] = vertex.X;
            xy[i * 2 + 1] = vertex.Y;
            sourceIds[i] = vertex.ID;
        }

        NativeAdjacency? adjacency = includeNativeAdjacency
            ? NativeAdjacency.Create(meshTriangles)
            : null;
        return new Result(xy, sourceIds, vertexCount, faces, faceCount, adjacency);
    }
}
