using MoleHill.Core.Geometry;

namespace MoleHill.Core.Interop;

/// <summary>
/// The closed outlines of a surface's visible triangles. A producer's own boundaries are often unusable as a
/// terrain outline - Civil 3D writes a corridor's "outer" boundaries as open lines along one edge - while the
/// border of the faces it kept visible is exactly the surface's extent. Outer loops run counter-clockwise and
/// holes clockwise in plan; <see cref="TinSurfaceBorderLoop.Depth"/> says how many other loops enclose each one,
/// so an island of surface inside a hole can be told from the outline.
/// </summary>
public static class TinSurfaceBorder
{
    public static IReadOnlyList<TinSurfaceBorderLoop> Loops(TinSurfaceData surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        var points = new Dictionary<int, TinSurfacePoint>(surface.Points.Count);
        foreach (TinSurfacePoint point in surface.Points)
            points[point.Id] = point;

        // A border edge belongs to one face only. Counting edges undirected keeps that true whatever winding the
        // file uses face by face, even for a zero-area face whose own winding cannot be told.
        var faceCount = new Dictionary<(int, int), int>();
        foreach (TinSurfaceTriangle face in surface.Triangles)
            foreach ((int u, int v) in Sides(face))
            {
                var key = Key(u, v);
                faceCount[key] = faceCount.GetValueOrDefault(key) + 1;
            }

        // next[v] lists border edges leaving v, each directed with its face counter-clockwise in plan (the surface on
        // the left); a vertex where two loops touch has two.
        var next = new Dictionary<int, List<int>>();
        foreach (TinSurfaceTriangle face in surface.Triangles)
        {
            bool clockwise = SignedArea2(points[face.A], points[face.B], points[face.C]) < 0;
            foreach ((int u, int v) in Sides(face))
            {
                if (faceCount[Key(u, v)] != 1)
                    continue;
                (int from, int to) = clockwise ? (v, u) : (u, v);
                (next.TryGetValue(from, out List<int>? list) ? list : next[from] = new List<int>(1)).Add(to);
            }
        }

        var rings = new List<List<TinSurfaceVertex>>();
        var used = new HashSet<(int, int)>();
        foreach (int start in next.Keys.OrderBy(id => id))
            foreach (int first in next[start])
            {
                if (used.Contains((start, first)))
                    continue;
                var ids = new List<int> { start };
                int previous = start, current = first;
                used.Add((start, first));
                while (current != start)
                {
                    ids.Add(current);
                    if (!next.TryGetValue(current, out List<int>? onward))
                        break;
                    int chosen = Choose(onward, previous, current, points, used);
                    if (chosen < 0)
                        break;
                    used.Add((current, chosen));
                    (previous, current) = (current, chosen);
                }
                if (current != start || ids.Count < 3)
                    continue;

                foreach (List<int> simple in SplitAtRepeats(ids))
                {
                    var vertices = DropStraightRuns(
                        simple.Select(id => new TinSurfaceVertex(points[id].X, points[id].Y, points[id].Z)).ToList());
                    if (vertices.Count < 3)
                        continue;
                    vertices.Add(vertices[0]);
                    rings.Add(vertices);
                }
            }

        // Depth: how many other loops enclose a loop. Loops of one surface do not cross, so a loop is inside another
        // exactly when a point of it is - taken at the midpoint of its first edge, which a touching vertex cannot be.
        var xy = rings.Select(ring =>
        {
            var flat = new double[(ring.Count - 1) * 2];
            for (int i = 0; i + 1 < ring.Count; i++)
            {
                flat[i * 2] = ring[i].X;
                flat[i * 2 + 1] = ring[i].Y;
            }
            return flat;
        }).ToList();
        var loops = new List<TinSurfaceBorderLoop>(rings.Count);
        for (int r = 0; r < rings.Count; r++)
        {
            double area = 0;
            for (int i = 0; i + 1 < rings[r].Count; i++)
                area += rings[r][i].X * rings[r][i + 1].Y - rings[r][i + 1].X * rings[r][i].Y;
            double px = (rings[r][0].X + rings[r][1].X) / 2, py = (rings[r][0].Y + rings[r][1].Y) / 2;
            int depth = 0;
            for (int o = 0; o < rings.Count; o++)
                if (o != r && Geometry2D.PointInPolygon(px, py, xy[o], xy[o].Length / 2))
                    depth++;
            loops.Add(new TinSurfaceBorderLoop(rings[r], IsHole: area < 0, depth));
        }
        return loops;
    }

    /// <summary>
    /// A closed walk that passes a vertex twice is split there into loops that each pass it once. Where the border
    /// pinches, no single choice of turn keeps every loop simple: two patches touching at a corner need the walk to
    /// stay with its face fan, a hole touching the outline needs it to cross over. Splitting afterwards serves both.
    /// </summary>
    private static IEnumerable<List<int>> SplitAtRepeats(List<int> ids)
    {
        var path = new List<int>(ids.Count + 1);
        var position = new Dictionary<int, int>(ids.Count);
        foreach (int id in ids.Append(ids[0]))
        {
            if (position.TryGetValue(id, out int at))
            {
                var loop = path.GetRange(at, path.Count - at);
                for (int i = at + 1; i < path.Count; i++)
                    position.Remove(path[i]);
                path.RemoveRange(at + 1, path.Count - at - 1);
                if (loop.Count >= 3)
                    yield return loop;
                continue;
            }
            position[id] = path.Count;
            path.Add(id);
        }
    }

    /// <summary>
    /// At a vertex where the border pinches, the walk takes the first border edge clockwise from the edge it arrived
    /// along (with the surface on the left, the edge bounding the same face fan); <see cref="SplitAtRepeats"/> then
    /// separates any loop that visits the vertex twice.
    /// </summary>
    private static int Choose(List<int> onward, int previous, int current, Dictionary<int, TinSurfacePoint> points,
        HashSet<(int, int)> used)
    {
        int best = -1;
        double bestAngle = double.MinValue;
        TinSurfacePoint c = points[current], p = points[previous];
        double inAngle = Math.Atan2(p.Y - c.Y, p.X - c.X);
        foreach (int candidate in onward)
        {
            if (used.Contains((current, candidate)))
                continue;
            TinSurfacePoint n = points[candidate];
            // Counter-clockwise angle from the way back to the candidate, in (0, 2 pi]: the largest is the first
            // edge clockwise from the way back.
            double turn = Math.Atan2(n.Y - c.Y, n.X - c.X) - inAngle;
            while (turn <= 0) turn += 2 * Math.PI;
            while (turn > 2 * Math.PI) turn -= 2 * Math.PI;
            if (turn > bestAngle)
            {
                bestAngle = turn;
                best = candidate;
            }
        }
        return best;
    }

    /// <summary>
    /// Leaves out a vertex that lies on the straight line through its neighbours, in 3D. A surface's outline often has
    /// thousands of such vertices (a corridor edge sampled every metre), and a boundary curve is checked against
    /// itself on every rebuild; the vertex still reaches the terrain as a spot height, so no height is lost.
    /// </summary>
    private static List<TinSurfaceVertex> DropStraightRuns(List<TinSurfaceVertex> ring)
    {
        const double relativeTolerance = 1e-9;
        bool changed = true;
        while (changed && ring.Count > 3)
        {
            changed = false;
            var kept = new List<TinSurfaceVertex>(ring.Count);
            for (int i = 0; i < ring.Count; i++)
            {
                TinSurfaceVertex a = kept.Count > 0 ? kept[^1] : ring[^1];
                TinSurfaceVertex b = ring[i];
                TinSurfaceVertex c = ring[(i + 1) % ring.Count];
                if (ring.Count - (i + 1 - kept.Count) > 3 && IsInsideStraightRun(a, b, c, relativeTolerance))
                {
                    changed = true;
                    continue;
                }
                kept.Add(b);
            }
            ring = kept;
        }
        return ring;
    }

    private static bool IsInsideStraightRun(TinSurfaceVertex a, TinSurfaceVertex b, TinSurfaceVertex c, double relativeTolerance)
    {
        double ux = c.X - a.X, uy = c.Y - a.Y, uz = c.Z - a.Z;
        double vx = b.X - a.X, vy = b.Y - a.Y, vz = b.Z - a.Z;
        double lengthSquared = ux * ux + uy * uy + uz * uz;
        if (lengthSquared == 0)
            return false;
        double t = (ux * vx + uy * vy + uz * vz) / lengthSquared;
        if (t <= 0 || t >= 1)
            return false;
        double cx = uy * vz - uz * vy, cy = uz * vx - ux * vz, cz = ux * vy - uy * vx;
        return cx * cx + cy * cy + cz * cz <= relativeTolerance * relativeTolerance * lengthSquared * lengthSquared;
    }

    private static IEnumerable<(int, int)> Sides(TinSurfaceTriangle face)
    {
        yield return (face.A, face.B);
        yield return (face.B, face.C);
        yield return (face.C, face.A);
    }

    private static (int, int) Key(int a, int b) => a < b ? (a, b) : (b, a);

    private static double SignedArea2(TinSurfacePoint a, TinSurfacePoint b, TinSurfacePoint c) =>
        Geometry2D.Orient(a.X, a.Y, b.X, b.Y, c.X, c.Y);
}
