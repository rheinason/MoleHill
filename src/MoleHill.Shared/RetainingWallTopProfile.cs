using Rhino.Geometry;

namespace MoleHill.Shared;

/// <summary>
/// The tops of freestanding walls, drawn as 3D curves over the walls: a curve's height is the wall top's
/// elevation wherever it lies over a wall in plan. Read in plan only, so a top may be drawn along either face
/// or the middle of a wall. Pure managed math over tessellated polylines.
/// </summary>
internal sealed class RetainingWallTopProfile
{
    private readonly IReadOnlyList<Point3d[]> _polylines;

    public RetainingWallTopProfile(IReadOnlyList<Point3d[]> polylines)
    {
        _polylines = polylines.Where(p => p is { Length: >= 2 }).ToArray();
    }

    public bool IsEmpty => _polylines.Count == 0;

    /// <summary>The slack past an open top curve's end within which it still covers a station.</summary>
    public static double EndTolerance(double tolerance) => 2.0 * Math.Max(tolerance, 1e-6);

    /// <summary>
    /// The top elevation over plan point (<paramref name="x"/>, <paramref name="y"/>): the height of the
    /// closest point in plan of any top curve, interpolated along its segment, when it is within
    /// <paramref name="reach"/> to the side. A top covers the wall only as far as it is drawn: a point lying more
    /// than <paramref name="endTolerance"/> beyond an open curve's end is not under it. False where no top
    /// curve covers the point.
    /// </summary>
    public bool TryGetTopZ(double x, double y, double reach, out double z, double endTolerance = 0.0)
    {
        z = 0.0;
        double best = reach * reach;
        bool found = false;
        foreach (Point3d[] polyline in _polylines)
        {
            bool closed = PlanLength(polyline[0], polyline[^1]) <= 1e-9;
            for (int i = 0; i + 1 < polyline.Length; i++)
            {
                Point3d a = polyline[i];
                Point3d b = polyline[i + 1];
                if (!closed && PastOpenEnd(a, b, x, y, i == 0, i + 2 == polyline.Length, endTolerance))
                    continue;
                double t = ClosestParameter(a, b, x, y);
                double px = a.X + (b.X - a.X) * t;
                double py = a.Y + (b.Y - a.Y) * t;
                double d2 = (px - x) * (px - x) + (py - y) * (py - y);
                if (d2 <= best)
                {
                    best = d2;
                    z = a.Z + (b.Z - a.Z) * t;
                    found = true;
                }
            }
        }

        return found;
    }

    // Whether (x, y) lies beyond the start of a first segment or the end of a last one by more than the slack.
    private static bool PastOpenEnd(Point3d a, Point3d b, double x, double y, bool first, bool last, double slack)
    {
        double dx = b.X - a.X;
        double dy = b.Y - a.Y;
        double length = Math.Sqrt(dx * dx + dy * dy);
        if (length <= 0.0)
            return false;
        double along = ((x - a.X) * dx + (y - a.Y) * dy) / length;
        return (first && along < -slack) || (last && along > length + slack);
    }

    /// <summary>Whether any top curve comes within <paramref name="reach"/> of <paramref name="rail"/> in plan.</summary>
    public bool IsNear(Point3d[] rail, double reach)
    {
        foreach (Point3d point in rail)
        {
            if (TryGetTopZ(point.X, point.Y, reach, out _))
                return true;
        }

        double reach2 = reach * reach;
        foreach (Point3d[] polyline in _polylines)
        {
            foreach (Point3d vertex in polyline)
            {
                for (int i = 0; i + 1 < rail.Length; i++)
                {
                    double t = ClosestParameter(rail[i], rail[i + 1], vertex.X, vertex.Y);
                    double px = rail[i].X + (rail[i + 1].X - rail[i].X) * t;
                    double py = rail[i].Y + (rail[i + 1].Y - rail[i].Y) * t;
                    if ((px - vertex.X) * (px - vertex.X) + (py - vertex.Y) * (py - vertex.Y) <= reach2)
                        return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// <paramref name="rail"/> with a vertex added at the plan projection of every top-curve vertex lying within
    /// <paramref name="reach"/> of it, so the wall is stationed wherever its top changes slope: a straight wall
    /// drawn with two points still takes a stepped or arched top. Projections onto a rail's ends, or within
    /// <paramref name="tolerance"/> of a rail vertex, add nothing. Heights of added vertices are interpolated
    /// along the rail, so the rail itself keeps its shape.
    /// </summary>
    public Point3d[] StationRail(Point3d[] rail, double reach, double tolerance)
    {
        if (rail.Length < 2 || IsEmpty)
            return rail;

        var inserts = new List<(int Segment, double T)>();
        double reach2 = reach * reach;
        foreach (Point3d[] polyline in _polylines)
        {
            foreach (Point3d vertex in polyline)
            {
                int bestSegment = -1;
                double bestT = 0.0;
                double best = reach2;
                for (int i = 0; i + 1 < rail.Length; i++)
                {
                    double t = ClosestParameter(rail[i], rail[i + 1], vertex.X, vertex.Y);
                    double px = rail[i].X + (rail[i + 1].X - rail[i].X) * t;
                    double py = rail[i].Y + (rail[i + 1].Y - rail[i].Y) * t;
                    double d2 = (px - vertex.X) * (px - vertex.X) + (py - vertex.Y) * (py - vertex.Y);
                    if (d2 <= best)
                    {
                        best = d2;
                        bestSegment = i;
                        bestT = t;
                    }
                }

                if (bestSegment < 0)
                    continue;
                double length = PlanLength(rail[bestSegment], rail[bestSegment + 1]);
                if (bestT * length <= tolerance || (1.0 - bestT) * length <= tolerance)
                    continue;
                inserts.Add((bestSegment, bestT));
            }
        }

        if (inserts.Count == 0)
            return rail;

        inserts.Sort((p, q) => p.Segment != q.Segment ? p.Segment.CompareTo(q.Segment) : p.T.CompareTo(q.T));
        var result = new List<Point3d>(rail.Length + inserts.Count);
        int next = 0;
        for (int i = 0; i < rail.Length; i++)
        {
            result.Add(rail[i]);
            double lastT = 0.0;
            double length = i + 1 < rail.Length ? PlanLength(rail[i], rail[i + 1]) : 0.0;
            while (next < inserts.Count && inserts[next].Segment == i)
            {
                double t = inserts[next++].T;
                if ((t - lastT) * length <= tolerance)
                    continue;
                result.Add(rail[i] + (rail[i + 1] - rail[i]) * t);
                lastT = t;
            }
        }

        return result.ToArray();
    }

    /// <summary>
    /// The wall cut square across at every open top curve's end lying over it, so a wall under part of a top
    /// changes height exactly there, in a vertical joint between two solids, or ends there. Stationing pairs the
    /// rails by fraction along each run, so across an L-shaped wall, whose two rails differ in length, the
    /// stations lean by up to the wall's width; a change of top between two stations was a ramp along that lean.
    /// Each cut is the end's plan projection onto the toe rail and the point of the other rail closest to it.
    /// Returns null where no top ends over the wall (or the cuts do not run in the same order on both rails),
    /// else the pieces in order, all open, each saying whether its start and end are such cuts.
    /// </summary>
    public List<(Point3d[] Toe, Point3d[] Top, bool CutStart, bool CutEnd)>? SplitAtTopEnds(
        Point3d[] toe, Point3d[] top, bool isClosed, double reach, double tolerance)
    {
        if (IsEmpty || toe.Length < 2 || top.Length < 2)
            return null;

        var cuts = new List<Point3d>();
        foreach (Point3d[] polyline in _polylines)
        {
            if (PlanLength(polyline[0], polyline[^1]) <= 1e-9)
                continue;
            foreach (Point3d end in new[] { polyline[0], polyline[^1] })
            {
                if (!ClosestOnRail(toe, isClosed, end.X, end.Y, out Point3d onRail, out double d2) || d2 > reach * reach)
                    continue;
                if (!isClosed && (PlanLength(onRail, toe[0]) <= tolerance || PlanLength(onRail, toe[^1]) <= tolerance))
                    continue;
                if (cuts.Any(c => PlanLength(c, onRail) <= tolerance))
                    continue;
                cuts.Add(onRail);
            }
        }

        if (cuts.Count == 0)
            return null;

        if (isClosed)
        {
            // A ring opens at its first cut and is cut again at the rest.
            Point3d first = cuts[0];
            ClosestOnRail(top, true, first.X, first.Y, out Point3d topFirst, out _);
            toe = OpenRingAt(toe, first, tolerance);
            top = OpenRingAt(top, topFirst, tolerance);
            cuts.RemoveAt(0);
        }

        var toeCuts = cuts.Select(c => (Point: c, Along: AlongRail(toe, c))).OrderBy(c => c.Along).ToList();
        var topCuts = new List<(Point3d Point, double Along)>(toeCuts.Count);
        foreach (var cut in toeCuts)
        {
            ClosestOnRail(top, false, cut.Point.X, cut.Point.Y, out Point3d foot, out _);
            topCuts.Add((foot, AlongRail(top, foot)));
        }

        for (int i = 1; i < topCuts.Count; i++)
        {
            if (topCuts[i].Along <= topCuts[i - 1].Along + tolerance)
                return null;
        }

        List<Point3d[]> toePieces = SplitOpen(toe, toeCuts, tolerance);
        List<Point3d[]> topPieces = SplitOpen(top, topCuts, tolerance);
        if (toePieces.Count != topPieces.Count)
            return null;

        var pieces = new List<(Point3d[] Toe, Point3d[] Top, bool CutStart, bool CutEnd)>(toePieces.Count);
        for (int i = 0; i < toePieces.Count; i++)
            pieces.Add((toePieces[i], topPieces[i], isClosed || i > 0, isClosed || i + 1 < toePieces.Count));
        return pieces;
    }

    // The closest point in plan on a rail (its Z interpolated along the rail), and its squared plan distance.
    private static bool ClosestOnRail(Point3d[] rail, bool closed, double x, double y, out Point3d point, out double distance2)
    {
        point = Point3d.Unset;
        distance2 = double.MaxValue;
        int count = closed ? rail.Length : rail.Length - 1;
        for (int i = 0; i < count; i++)
        {
            Point3d a = rail[i];
            Point3d b = rail[(i + 1) % rail.Length];
            double t = ClosestParameter(a, b, x, y);
            var p = new Point3d(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
            double d2 = (p.X - x) * (p.X - x) + (p.Y - y) * (p.Y - y);
            if (d2 < distance2)
            {
                distance2 = d2;
                point = p;
            }
        }

        return distance2 < double.MaxValue;
    }

    // Plan distance along an open rail to its closest point to p.
    private static double AlongRail(Point3d[] rail, Point3d p)
    {
        double best = double.MaxValue;
        double bestAlong = 0.0;
        double walked = 0.0;
        for (int i = 0; i + 1 < rail.Length; i++)
        {
            double t = ClosestParameter(rail[i], rail[i + 1], p.X, p.Y);
            double length = PlanLength(rail[i], rail[i + 1]);
            double px = rail[i].X + (rail[i + 1].X - rail[i].X) * t;
            double py = rail[i].Y + (rail[i + 1].Y - rail[i].Y) * t;
            double d2 = (px - p.X) * (px - p.X) + (py - p.Y) * (py - p.Y);
            if (d2 < best)
            {
                best = d2;
                bestAlong = walked + t * length;
            }
            walked += length;
        }

        return bestAlong;
    }

    // Cuts an open rail at points already on it, sorted by their distance along it.
    private static List<Point3d[]> SplitOpen(Point3d[] rail, List<(Point3d Point, double Along)> cuts, double tolerance)
    {
        var pieces = new List<Point3d[]>();
        var current = new List<Point3d> { rail[0] };
        int next = 0;
        double walked = 0.0;
        for (int i = 1; i < rail.Length; i++)
        {
            double segmentEnd = walked + PlanLength(rail[i - 1], rail[i]);
            while (next < cuts.Count && cuts[next].Along <= segmentEnd + 1e-12)
            {
                Point3d cut = cuts[next++].Point;
                if (PlanLength(current[^1], cut) > tolerance)
                    current.Add(cut);
                else
                    current[^1] = cut;
                pieces.Add(current.ToArray());
                current = new List<Point3d> { cut };
            }

            if (PlanLength(current[^1], rail[i]) > tolerance)
                current.Add(rail[i]);
            walked = segmentEnd;
        }

        if (current.Count == 1)
            current.Add(rail[^1]);
        pieces.Add(current.ToArray());
        return pieces;
    }

    // A ring (no repeated end point) as an open rail starting and ending at a point on it.
    private static Point3d[] OpenRingAt(Point3d[] ring, Point3d point, double tolerance)
    {
        int segment = 0;
        double best = double.MaxValue;
        for (int i = 0; i < ring.Length; i++)
        {
            Point3d a = ring[i];
            Point3d b = ring[(i + 1) % ring.Length];
            double t = ClosestParameter(a, b, point.X, point.Y);
            double px = a.X + (b.X - a.X) * t;
            double py = a.Y + (b.Y - a.Y) * t;
            double d2 = (px - point.X) * (px - point.X) + (py - point.Y) * (py - point.Y);
            if (d2 < best)
            {
                best = d2;
                segment = i;
            }
        }

        var result = new List<Point3d> { point };
        for (int k = 1; k <= ring.Length; k++)
        {
            Point3d vertex = ring[(segment + k) % ring.Length];
            if (PlanLength(vertex, point) > tolerance)
                result.Add(vertex);
        }

        result.Add(point);
        return result.ToArray();
    }

    private static double ClosestParameter(Point3d a, Point3d b, double x, double y)
    {
        double dx = b.X - a.X;
        double dy = b.Y - a.Y;
        double length2 = dx * dx + dy * dy;
        if (length2 <= 0.0)
            return 0.0;
        return Math.Clamp(((x - a.X) * dx + (y - a.Y) * dy) / length2, 0.0, 1.0);
    }

    private static double PlanLength(Point3d a, Point3d b) =>
        Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));
}
