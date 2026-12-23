using MoleHill.Core.Engine;

namespace MoleHill.Core.Analysis;

/// <summary>
/// Elevation contours kept per face, so a mesh whose Z changes locally can be re-contoured locally.
/// <see cref="ContourGenerator"/> traces the whole mesh and stitches polylines, which is right for a build
/// and wrong for a sculpt brush: on a 540k-face terrain the full pass is ~29 ms, while the faces a dab
/// touches re-trace in a millisecond or two. Segments are left unstitched — a viewport draws line
/// segments just as well — and each triangle is traced with the generator's own crossing rule, so the
/// live lines coincide with the built ones.
/// </summary>
public sealed class IncrementalContourTracer
{
    private readonly double[] _levels;
    private readonly int[] _faces;
    private readonly ContourSegment[]?[] _byFace;
    private readonly int[]? _groupOfFace;
    private readonly HashSet<int>[] _facesWithSegments;
    private readonly int[] _groupVersions;
    private readonly List<ContourSegment> _scratch = new();

    /// <param name="groupOfFace">Optional face groups (0 to <paramref name="groupCount"/> - 1), so a
    /// consumer can keep one draw buffer per group and rebuild only those an update reached.</param>
    public IncrementalContourTracer(
        double[] vertices, int[] faces, int faceCount, IReadOnlyList<double> levels,
        int[]? groupOfFace = null, int groupCount = 1)
    {
        _groupOfFace = groupOfFace;
        _groupVersions = new int[groupCount];
        _facesWithSegments = new HashSet<int>[groupCount];
        for (int g = 0; g < groupCount; g++)
            _facesWithSegments[g] = new HashSet<int>();
        _levels = levels.Distinct().OrderBy(level => level).ToArray();
        _faces = faces;
        _byFace = new ContourSegment[]?[faceCount];
        for (int f = 0; f < faceCount; f++)
            Trace(vertices, f);
        Version = 1;
    }

    /// <summary>The sorted levels; <see cref="ContourSegment.Level"/> indexes this list.</summary>
    public IReadOnlyList<double> Levels => _levels;

    /// <summary>Bumped by every change, so a consumer can rebuild its draw buffers only when needed.</summary>
    public int Version { get; private set; }

    public int GroupCount => _groupVersions.Length;

    /// <summary>Changes whenever a face of the group was re-traced.</summary>
    public int GroupVersion(int group) => _groupVersions[group];

    /// <summary>Re-traces the given faces against the current <paramref name="vertices"/>.</summary>
    public void Update(double[] vertices, IEnumerable<int> faces)
    {
        foreach (int f in faces)
            Trace(vertices, f);
        Version++;
    }

    /// <summary>Every current segment, in no particular order.</summary>
    public IEnumerable<ContourSegment> Segments()
    {
        for (int g = 0; g < _facesWithSegments.Length; g++)
        {
            foreach (ContourSegment segment in Segments(g))
                yield return segment;
        }
    }

    /// <summary>The current segments of one face group, in no particular order.</summary>
    public IEnumerable<ContourSegment> Segments(int group)
    {
        foreach (int f in _facesWithSegments[group])
        {
            foreach (ContourSegment segment in _byFace[f]!)
                yield return segment;
        }
    }

    /// <summary>Every segment of a whole mesh, traced in parallel and kept nowhere: for a mesh that is drawn
    /// once and thrown away. <paramref name="levels"/> must be sorted and distinct.</summary>
    public static List<ContourSegment> TraceAll(IndexedTriMesh mesh, double[] levels)
    {
        const int block = 8192;
        var parts = new List<ContourSegment>[(mesh.FaceCount + block - 1) / block];
        Parallel.For(0, parts.Length, p =>
        {
            var found = new List<ContourSegment>();
            for (int f = p * block; f < Math.Min(mesh.FaceCount, (p + 1) * block); f++)
                TraceFace(mesh.Vertices, mesh.Faces, f, levels, found);
            parts[p] = found;
        });

        var all = new List<ContourSegment>(parts.Sum(part => part.Count));
        foreach (List<ContourSegment> part in parts)
            all.AddRange(part);
        return all;
    }

    private static void TraceFace(double[] v, int[] faces, int f, double[] levels, List<ContourSegment> into)
    {
        int ia = faces[f * 3] * 3, ib = faces[f * 3 + 1] * 3, ic = faces[f * 3 + 2] * 3;
        double ax = v[ia], ay = v[ia + 1], az = v[ia + 2];
        double bx = v[ib], by = v[ib + 1], bz = v[ib + 2];
        double cx = v[ic], cy = v[ic + 1], cz = v[ic + 2];
        double vmin = Math.Min(az, Math.Min(bz, cz));
        double vmax = Math.Max(az, Math.Max(bz, cz));

        if (vmax - vmin > 0.0)
        {
            Span<double> pts = stackalloc double[6];
            for (int li = ContourGenerator.UpperBound(levels, vmin); li < levels.Length && levels[li] <= vmax; li++)
            {
                double level = levels[li];
                int found = 0;
                ContourGenerator.AddCrossing(ax, ay, az, az, bx, by, bz, bz, level, pts, ref found);
                ContourGenerator.AddCrossing(bx, by, bz, bz, cx, cy, cz, cz, level, pts, ref found);
                if (found < 2)
                    ContourGenerator.AddCrossing(cx, cy, cz, cz, ax, ay, az, az, level, pts, ref found);
                if (found == 2)
                    into.Add(new ContourSegment(li, pts[0], pts[1], pts[2], pts[3], pts[4], pts[5]));
            }
        }
    }

    private void Trace(double[] v, int f)
    {
        _scratch.Clear();
        TraceFace(v, _faces, f, _levels, _scratch);
        int group = _groupOfFace?[f] ?? 0;
        if (_scratch.Count == 0)
        {
            if (_byFace[f] == null)
                return;

            _groupVersions[group]++;
            _byFace[f] = null;
            _facesWithSegments[group].Remove(f);
            return;
        }

        _groupVersions[group]++;
        _byFace[f] = _scratch.ToArray();
        _facesWithSegments[group].Add(f);
    }
}
