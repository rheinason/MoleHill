using MoleHill.Core.Engine;

namespace MoleHill.Core.Processing;

/// <summary>Maps persistent 3D constraint polylines to coincident edges of an existing 2.5D mesh.</summary>
public static class SurfaceConstraintEdgeResolver
{
    private readonly record struct IndexedSegment(
        int Constraint,
        double Ax, double Ay, double Az,
        double Bx, double By, double Bz,
        bool CheckElevation);

    private sealed class Match(double tolerance)
    {
        public readonly double Tolerance = tolerance;
        public readonly List<IndexedSegment> Segments = new();
        /// <summary>The segment each one runs on into, or -1 at the end of its line.</summary>
        public readonly List<int> Next = new();
        public readonly List<int> Required = new();
        public double[] CoveredLength = Array.Empty<double>();
        public bool HasHeightConflict;

        /// <summary>Whether mesh edges run along the whole segment, give or take the tolerance at each end.</summary>
        public bool IsCovered(int segment)
        {
            IndexedSegment s = Segments[segment];
            double length = Math.Sqrt(((s.Bx - s.Ax) * (s.Bx - s.Ax)) + ((s.By - s.Ay) * (s.By - s.Ay)));
            return CoveredLength[segment] >= length - (2.0 * Tolerance);
        }
    }

    /// <summary>
    /// Resolves whatever part of each constraint still lies on mesh edges, so one that a later stage moved
    /// through or regraded does not sink the rest, and keeps the stretches it still has.
    /// <paramref name="resolved"/> says which constraints are represented along their whole length.
    /// </summary>
    public static int[] ResolveEach(
        double[] vertices,
        int[] faces,
        IReadOnlyList<ConstraintPolyline> constraints,
        double tolerance,
        out bool[] resolved)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(faces);
        ArgumentNullException.ThrowIfNull(constraints);
        resolved = new bool[constraints.Count];
        if (!TryMatch(vertices, faces, constraints, tolerance, out Match match, out _))
            return Array.Empty<int>();

        Array.Fill(resolved, true);
        for (int i = 0; i < match.Segments.Count; i++)
            resolved[match.Segments[i].Constraint] &= match.IsCovered(i);
        return match.Required.ToArray();
    }

    /// <summary>All or nothing: fails when any constraint has left the mesh or no longer matches its height.</summary>
    public static bool TryResolve(
        double[] vertices,
        int[] faces,
        IReadOnlyList<ConstraintPolyline> constraints,
        double tolerance,
        out int[] requiredSegments,
        out string? failure)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(faces);
        ArgumentNullException.ThrowIfNull(constraints);
        requiredSegments = Array.Empty<int>();
        if (!TryMatch(vertices, faces, constraints, tolerance, out Match match, out failure))
            return false;
        if (match.HasHeightConflict)
        {
            failure = "A persistent elevation constraint conflicts with the incoming surface.";
            return false;
        }
        for (int i = 0; i < match.Segments.Count; i++)
        {
            if (!match.IsCovered(i))
            {
                failure = "A persistent constraint is not represented by connected edges on the incoming mesh.";
                return false;
            }
        }
        requiredSegments = match.Required.ToArray();
        return true;
    }

    private static bool TryMatch(
        double[] vertices,
        int[] faces,
        IReadOnlyList<ConstraintPolyline> constraints,
        double tolerance,
        out Match match,
        out string? failure)
    {
        match = new Match(Math.Max(Math.Abs(tolerance), 1e-10));
        failure = null;
        if (vertices.Length % 3 != 0 || faces.Length % 3 != 0)
        {
            failure = "Mesh arrays must contain XYZ vertices and triangle indices.";
            return false;
        }
        if (!double.IsFinite(tolerance))
        {
            failure = "Constraint matching tolerance must be finite.";
            return false;
        }
        if (constraints.Count == 0)
            return true;

        double effectiveTolerance = match.Tolerance;
        List<IndexedSegment> segments = match.Segments;
        var bounds = new List<Bounds2D>();
        for (int constraintIndex = 0; constraintIndex < constraints.Count; constraintIndex++)
        {
            ConstraintPolyline constraint = constraints[constraintIndex];
            int firstSegment = segments.Count;
            int pointCount = Math.Min(constraint.PointCount, constraint.Points.Length / 3);
            for (int point = 1; point < pointCount; point++)
                AddSegment(constraintIndex, constraint, point - 1, point);
            if (constraint.IsClosed && pointCount > 2 &&
                (constraint.Points[0] != constraint.Points[(pointCount - 1) * 3] ||
                 constraint.Points[1] != constraint.Points[(pointCount - 1) * 3 + 1]))
                AddSegment(constraintIndex, constraint, pointCount - 1, 0);
            for (int i = firstSegment; i < segments.Count; i++)
                match.Next.Add(i + 1 < segments.Count ? i + 1 : constraint.IsClosed ? firstSegment : -1);
        }

        if (segments.Count == 0)
            return true;

        SpatialHashGrid2D index = SpatialHashGrid2D.Build(bounds.ToArray());
        double[] covered = match.CoveredLength = new double[segments.Count];
        Match result = match;
        var scratch = new SpatialHashGrid2D.QueryScratch(segments.Count);
        var candidates = new List<int>();
        var meshEdges = new HashSet<long>(IndexedMeshTools.EdgeKeyComparer.Instance);
        List<int> required = match.Required;
        string? localFailure = null;
        for (int face = 0; face < faces.Length / 3; face++)
        {
            int offset = face * 3;
            AddMeshEdge(faces[offset], faces[offset + 1]);
            AddMeshEdge(faces[offset + 1], faces[offset + 2]);
            AddMeshEdge(faces[offset + 2], faces[offset]);
            if (localFailure != null)
            {
                failure = localFailure;
                return false;
            }
        }

        return true;

        void AddSegment(int constraintIndex, ConstraintPolyline constraint, int a, int b)
        {
            double ax = constraint.Points[a * 3], ay = constraint.Points[a * 3 + 1], az = constraint.Points[a * 3 + 2];
            double bx = constraint.Points[b * 3], by = constraint.Points[b * 3 + 1], bz = constraint.Points[b * 3 + 2];
            double dx = bx - ax, dy = by - ay;
            if ((dx * dx) + (dy * dy) <= effectiveTolerance * effectiveTolerance)
                return;
            segments.Add(new IndexedSegment(constraintIndex, ax, ay, az, bx, by, bz, constraint.PreserveInputElevation));
            bounds.Add(new Bounds2D(
                Math.Min(ax, bx) - effectiveTolerance, Math.Max(ax, bx) + effectiveTolerance,
                Math.Min(ay, by) - effectiveTolerance, Math.Max(ay, by) + effectiveTolerance));
        }

        void AddMeshEdge(int a, int b)
        {
            int vertexCount = vertices.Length / 3;
            if ((uint)a >= (uint)vertexCount || (uint)b >= (uint)vertexCount)
            {
                localFailure = "The incoming mesh contains an out-of-range face index.";
                return;
            }
            long key = IndexedMeshTools.GetEdgeKey(a, b);
            if (!meshEdges.Add(key))
                return;
            double ax = vertices[a * 3], ay = vertices[a * 3 + 1];
            double bx = vertices[b * 3], by = vertices[b * 3 + 1];
            var edgeBounds = new Bounds2D(
                Math.Min(ax, bx) - effectiveTolerance, Math.Max(ax, bx) + effectiveTolerance,
                Math.Min(ay, by) - effectiveTolerance, Math.Max(ay, by) + effectiveTolerance);
            index.GatherCandidates(edgeBounds, candidates, scratch);
            bool onConstraint = false;
            foreach (int candidate in candidates)
            {
                IndexedSegment segment = segments[candidate];
                if (!PointOnSegment(ax, ay, segment, effectiveTolerance, out double ta) ||
                    !PointOnSegment(bx, by, segment, effectiveTolerance, out double tb))
                    continue;

                if (segment.CheckElevation)
                {
                    double expectedA = segment.Az + ((segment.Bz - segment.Az) * ta);
                    double expectedB = segment.Az + ((segment.Bz - segment.Az) * tb);
                    if (Math.Abs(vertices[a * 3 + 2] - expectedA) > effectiveTolerance * 4.0 ||
                        Math.Abs(vertices[b * 3 + 2] - expectedB) > effectiveTolerance * 4.0)
                    {
                        result.HasHeightConflict = true;
                        continue;
                    }
                }

                // An edge can lie on more than one constraint, as where two breaklines share a stretch.
                covered[candidate] += Math.Sqrt(((bx - ax) * (bx - ax)) + ((by - ay) * (by - ay)));
                onConstraint = true;
            }

            foreach (int candidate in candidates)
                onConstraint |= CoverAcrossSegments(vertices, result, a, b, candidate) || CoverAcrossSegments(vertices, result, b, a, candidate);

            if (onConstraint)
            {
                required.Add(a);
                required.Add(b);
            }
        }
    }

    /// <summary>
    /// Matches a mesh edge that runs from <paramref name="first"/> on through later segments of the same line, as
    /// Simplify leaves where it dropped the points along a straight stretch.
    /// </summary>
    private static bool CoverAcrossSegments(
        double[] v, Match match, int a, int b, int first)
    {
        List<IndexedSegment> segments = match.Segments;
        double tolerance = match.Tolerance;
        IndexedSegment segment = segments[first];
        if (!PointOnSegment(v[a * 3], v[(a * 3) + 1], segment, tolerance, out double from) ||
            (1.0 - from) * PlanLength(segment) <= tolerance ||
            !HeightFits(segment, a, from))
            return false;

        double dx = v[b * 3] - v[a * 3], dy = v[(b * 3) + 1] - v[(a * 3) + 1], dz = v[(b * 3) + 2] - v[(a * 3) + 2];
        double lengthSquared = (dx * dx) + (dy * dy);
        double reached = 0.0;
        int current = first;
        while (true)
        {
            // The line's next point must lie on the edge, further along it than the last.
            double px = segments[current].Bx - v[a * 3], py = segments[current].By - v[(a * 3) + 1];
            double t = ((px * dx) + (py * dy)) / lengthSquared;
            double ox = px - (dx * t), oy = py - (dy * t);
            if (!(t > reached && t < 1.0) || (ox * ox) + (oy * oy) > tolerance * tolerance)
                return false;
            if (segments[current].CheckElevation &&
                Math.Abs(v[(a * 3) + 2] + (dz * t) - segments[current].Bz) > tolerance * 4.0)
                return false;
            reached = t;
            current = match.Next[current];
            if (current < 0 || current == first)
                return false;
            if (PointOnSegment(v[b * 3], v[(b * 3) + 1], segments[current], tolerance, out double to) &&
                to * PlanLength(segments[current]) > tolerance)
            {
                if (!HeightFits(segments[current], b, to))
                    return false;
                match.CoveredLength[first] += (1.0 - from) * PlanLength(segment);
                for (int i = match.Next[first]; i != current; i = match.Next[i])
                    match.CoveredLength[i] += PlanLength(segments[i]);
                match.CoveredLength[current] += to * PlanLength(segments[current]);
                return true;
            }
        }

        bool HeightFits(IndexedSegment on, int vertex, double at) =>
            !on.CheckElevation || Math.Abs(v[(vertex * 3) + 2] - (on.Az + ((on.Bz - on.Az) * at))) <= tolerance * 4.0;

        static double PlanLength(IndexedSegment s) =>
            Math.Sqrt(((s.Bx - s.Ax) * (s.Bx - s.Ax)) + ((s.By - s.Ay) * (s.By - s.Ay)));
    }

    private static bool PointOnSegment(
        double x,
        double y,
        IndexedSegment segment,
        double tolerance,
        out double parameter)
    {
        double dx = segment.Bx - segment.Ax, dy = segment.By - segment.Ay;
        double lengthSquared = (dx * dx) + (dy * dy);
        parameter = (((x - segment.Ax) * dx) + ((y - segment.Ay) * dy)) / lengthSquared;
        double parameterTolerance = tolerance / Math.Sqrt(lengthSquared);
        if (parameter < -parameterTolerance || parameter > 1.0 + parameterTolerance)
            return false;
        parameter = Math.Clamp(parameter, 0.0, 1.0);
        double px = segment.Ax + (dx * parameter), py = segment.Ay + (dy * parameter);
        double ox = x - px, oy = y - py;
        return (ox * ox) + (oy * oy) <= tolerance * tolerance;
    }
}
