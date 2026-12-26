using MoleHill.Core.Engine;

namespace MoleHill.Core.Analysis;

/// <summary>
/// How a terrain's height changed between two triangulations of the same site, held only where the faces
/// differ. It lets a mesh made from the first one (remeshed, smoothed, sculpted, a zone's copy of the ground)
/// follow the second without being made again: each vertex moves by the change under it.
///
/// Exact outside the changed faces, where nothing moves at all. Inside them it is an approximation: the
/// carried mesh keeps its own vertices, so a fold or wall that moved is sampled at that mesh's density. That
/// suits a frame shown while an object is dragged and nothing else.
/// </summary>
public sealed class SurfaceHeightChange
{
    private readonly MeshHeightProjector _before;
    private readonly MeshHeightProjector _after;
    private readonly double _tolerance;

    /// <summary>A millionth of the tolerance: interpolating between equal heights is off by the last digit.</summary>
    private readonly int _digits;
    private readonly double _minX, _minY, _maxX, _maxY;

    private SurfaceHeightChange(Patch before, Patch after, double tolerance)
    {
        _before = new MeshHeightProjector(before.Vertices, before.Vertices.Length / 3, before.Faces, before.Faces.Length / 3);
        _after = new MeshHeightProjector(after.Vertices, after.Vertices.Length / 3, after.Faces, after.Faces.Length / 3);
        _tolerance = tolerance;
        _digits = Math.Clamp((int)Math.Ceiling(-Math.Log10(tolerance)) + 6, 0, 15);
        ChangedFaceCount = after.Faces.Length / 3;
        _minX = _minY = double.PositiveInfinity;
        _maxX = _maxY = double.NegativeInfinity;
        for (int i = 0; i < before.Vertices.Length; i += 3)
        {
            _minX = Math.Min(_minX, before.Vertices[i]);
            _maxX = Math.Max(_maxX, before.Vertices[i]);
            _minY = Math.Min(_minY, before.Vertices[i + 1]);
            _maxY = Math.Max(_maxY, before.Vertices[i + 1]);
        }
    }

    /// <summary>Faces of the second mesh that the first does not have.</summary>
    public int ChangedFaceCount { get; }

    /// <summary>The change from <paramref name="before"/> to <paramref name="after"/>.</summary>
    public static SurfaceHeightChange Between(IndexedTriMesh before, IndexedTriMesh after, double tolerance) =>
        Between(new SurfaceHeightBaseline(before), after, tolerance);

    /// <summary>The same, against ground that many meshes are compared with.</summary>
    public static SurfaceHeightChange Between(SurfaceHeightBaseline before, IndexedTriMesh after, double tolerance)
    {
        (List<int> gone, List<int> added) = before.Differences(after);
        return new SurfaceHeightChange(Patch.Of(before.Mesh, gone), Patch.Of(after, added), tolerance);
    }

    /// <summary>
    /// How far the ground moved under a point. <paramref name="z"/> picks the place on a wall, where one plan
    /// position has a foot and a top: a vertex halfway up stays halfway up.
    /// </summary>
    public double At(double x, double y, double z) => Follow(x, y, z) - z;

    /// <summary>
    /// The new height of a point. One lying on the old ground, within tolerance, gets the new ground's height
    /// itself, so a pad comes out exactly flat: the hair a remeshed vertex sits off its surface would otherwise
    /// scribble a contour at the pad's own height all over it. One that was off the ground (smoothed, sculpted)
    /// keeps its distance.
    /// </summary>
    private double Follow(double x, double y, double z)
    {
        if (x < _minX - _tolerance || x > _maxX + _tolerance || y < _minY - _tolerance || y > _maxY + _tolerance)
            return z;
        if (!_before.TryGetHeightExtremes(x, y, _tolerance, out double low, out double high) ||
            !_after.TryGetHeightExtremes(x, y, _tolerance, out double newLow, out double newHigh))
            return z;

        double share = high - low > _tolerance ? Math.Clamp((z - low) / (high - low), 0.0, 1.0) : 0.5;
        double ground = low + (share * (high - low));
        double newGround = newLow + (share * (newHigh - newLow));
        return Math.Round(Math.Abs(z - ground) <= _tolerance ? newGround : z + newGround - ground, _digits);
    }

    /// <summary>A copy of <paramref name="vertices"/> (flat XYZ) with every height moved by the change under it.</summary>
    public double[] Carry(double[] vertices, int vertexCount)
    {
        var moved = new double[vertexCount * 3];
        Array.Copy(vertices, moved, moved.Length);
        Parallel.For(0, vertexCount, i =>
            moved[(i * 3) + 2] = Follow(vertices[i * 3], vertices[(i * 3) + 1], vertices[(i * 3) + 2]));
        return moved;
    }

    /// <summary>The faces of one mesh the other lacks, with only their own vertices, so the lookup grid fits them.</summary>
    private readonly record struct Patch(double[] Vertices, int[] Faces)
    {
        public static Patch Of(IndexedTriMesh mesh, List<int> which)
        {
            var vertices = new List<double>();
            var faces = new List<int>();
            var indexOf = new Dictionary<int, int>();
            foreach (int t in which)
            {
                for (int k = 0; k < 3; k++)
                {
                    int source = mesh.Faces[(t * 3) + k];
                    if (!indexOf.TryGetValue(source, out int index))
                    {
                        index = indexOf.Count;
                        indexOf.Add(source, index);
                        vertices.Add(mesh.Vertices[source * 3]);
                        vertices.Add(mesh.Vertices[(source * 3) + 1]);
                        vertices.Add(mesh.Vertices[(source * 3) + 2]);
                    }

                    faces.Add(index);
                }
            }

            return new Patch(vertices.ToArray(), faces.ToArray());
        }
    }
}
