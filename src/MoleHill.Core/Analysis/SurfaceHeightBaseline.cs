using MoleHill.Core.Engine;

namespace MoleHill.Core.Analysis;

/// <summary>
/// A terrain indexed once so that many others can be compared with it (<see cref="SurfaceHeightChange"/>):
/// while an object is dragged, every frame is measured against the same settled ground. Safe to read from
/// several threads. The mesh must not change afterwards.
/// </summary>
public sealed class SurfaceHeightBaseline
{
    private readonly ulong[] _keys;
    private readonly Lazy<Dictionary<ulong, int>> _faceOfKey;

    public SurfaceHeightBaseline(IndexedTriMesh mesh)
    {
        Mesh = mesh;
        _keys = FaceKeys(mesh);
        _faceOfKey = new Lazy<Dictionary<ulong, int>>(() =>
        {
            var faces = new Dictionary<ulong, int>(_keys.Length, IndexedMeshTools.PackedKeyComparer.Instance);
            for (int t = 0; t < _keys.Length; t++)
                faces[_keys[t]] = t;
            return faces;
        });
    }

    public IndexedTriMesh Mesh { get; }

    /// <summary>The faces only this mesh has, and those only <paramref name="other"/> has.</summary>
    internal (List<int> Here, List<int> There) Differences(IndexedTriMesh other)
    {
        ulong[] otherKeys = FaceKeys(other);
        var matched = new bool[_keys.Length];
        var there = new List<int>();
        for (int t = 0; t < otherKeys.Length; t++)
        {
            // Most faces keep their place in the list, so the index is needed only for the few that do not.
            if (t < _keys.Length && _keys[t] == otherKeys[t])
                matched[t] = true;
            else if (_faceOfKey.Value.TryGetValue(otherKeys[t], out int here))
                matched[here] = true;
            else
                there.Add(t);
        }

        var onlyHere = new List<int>();
        for (int t = 0; t < matched.Length; t++)
        {
            if (!matched[t])
                onlyHere.Add(t);
        }

        return (onlyHere, there);
    }

    /// <summary>One key per face from its corner positions, the same whichever corner comes first.</summary>
    private static ulong[] FaceKeys(IndexedTriMesh mesh)
    {
        var corners = new ulong[mesh.VertexCount];
        double[] v = mesh.Vertices;
        Parallel.For(0, mesh.VertexCount, i =>
            corners[i] = Mix(Mix(Mix(0x9E3779B97F4A7C15UL, v[i * 3]), v[(i * 3) + 1]), v[(i * 3) + 2]));

        var keys = new ulong[mesh.FaceCount];
        int[] f = mesh.Faces;
        for (int t = 0; t < keys.Length; t++)
            keys[t] = corners[f[t * 3]] + corners[f[(t * 3) + 1]] + corners[f[(t * 3) + 2]];
        return keys;
    }

    private static ulong Mix(ulong hash, double value)
    {
        // Adding zero turns -0.0 into 0.0, which are the same height.
        hash ^= BitConverter.DoubleToUInt64Bits(value + 0.0);
        hash = (hash ^ (hash >> 30)) * 0xBF58476D1CE4E5B9UL;
        hash = (hash ^ (hash >> 27)) * 0x94D049BB133111EBUL;
        return hash ^ (hash >> 31);
    }
}
