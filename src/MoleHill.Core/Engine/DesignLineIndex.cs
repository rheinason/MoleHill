using MoleHill.Core.Geometry;

namespace MoleHill.Core.Engine;

/// <summary>Answers whether a mesh edge runs along a designed line (breakline, graded edge or wall line) in plan.</summary>
/// <remarks>
/// Heights are ignored: a line a later card has moved up or down is still where the design creases. Both ends
/// and the midpoint are tested, each against any segment, so an edge spanning several stations of a straight
/// line counts and one cutting across a bend does not. Not thread-safe.
/// </remarks>
public sealed class DesignLineIndex
{
    private readonly List<(double Ax, double Ay, double Bx, double By)> _segments = new();
    private readonly SpatialHashGrid2D _grid;
    private readonly SpatialHashGrid2D.QueryScratch _scratch;
    private readonly List<int> _candidates = new();
    private readonly double _tolerance;

    private DesignLineIndex(IReadOnlyList<ConstraintPolyline> lines, double tolerance)
    {
        _tolerance = tolerance;
        var bounds = new List<Bounds2D>();
        foreach (ConstraintPolyline line in lines)
        {
            int count = Math.Min(line.PointCount, line.Points.Length / 3);
            for (int i = 1; i < count; i++)
                Add(line.Points, i - 1, i);
            if (line.IsClosed && count > 2)
                Add(line.Points, count - 1, 0);
        }
        _grid = SpatialHashGrid2D.Build(bounds.ToArray());
        _scratch = new SpatialHashGrid2D.QueryScratch(_segments.Count);

        void Add(double[] points, int a, int b)
        {
            double ax = points[a * 3], ay = points[(a * 3) + 1], bx = points[b * 3], by = points[(b * 3) + 1];
            if (ax == bx && ay == by)
                return;
            _segments.Add((ax, ay, bx, by));
            bounds.Add(new Bounds2D(
                Math.Min(ax, bx) - tolerance, Math.Max(ax, bx) + tolerance,
                Math.Min(ay, by) - tolerance, Math.Max(ay, by) + tolerance));
        }
    }

    /// <summary>Null when there is no line to index.</summary>
    public static DesignLineIndex? Create(IReadOnlyList<ConstraintPolyline>? lines, double tolerance)
    {
        if (lines == null || lines.Count == 0)
            return null;
        var index = new DesignLineIndex(lines, Math.Max(tolerance, 1e-9));
        return index._segments.Count == 0 ? null : index;
    }

    public bool Contains(double ax, double ay, double bx, double by) =>
        IsOnLine(ax, ay) && IsOnLine(bx, by) && IsOnLine((ax + bx) * 0.5, (ay + by) * 0.5);

    private bool IsOnLine(double x, double y)
    {
        _grid.GatherCandidates(new Bounds2D(x, x, y, y), _candidates, _scratch);
        foreach (int candidate in _candidates)
        {
            (double ax, double ay, double bx, double by) = _segments[candidate];
            if (Geometry2D.DistanceToSegment(x, y, ax, ay, bx, by) <= _tolerance)
                return true;
        }
        return false;
    }
}
