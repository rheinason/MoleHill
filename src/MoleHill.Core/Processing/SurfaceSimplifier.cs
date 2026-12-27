using System.Diagnostics;
using MoleHill.Core.Engine;
using MoleHill.Core.Geometry;
using TriangleNet.Geometry;
using TriangleNet.Meshing;

namespace MoleHill.Core.Processing;

/// <summary>Deterministic tolerance- or vertex-count reduction of a constrained 2.5D terrain mesh.</summary>
public static class SurfaceSimplifier
{
    public enum SimplificationMode
    {
        MaximumDeviation,
        TargetVertexCount
    }

    public enum Phase
    {
        ConstraintPreparation,
        Triangulation,
        Verification,
        Refinement
    }

    public enum TerminationReason
    {
        ToleranceSatisfied,
        TargetCountSatisfied,
        MandatorySetExceedsTarget,
        NoReductionAchieved,
        UnsupportedInput,
        TriangulationFailed,
        VerificationFailed,
        NoProgress,
        ResourceLimit
    }

    public sealed class Options
    {
        public SimplificationMode Mode { get; init; } = SimplificationMode.MaximumDeviation;

        public double MaximumDeviation { get; init; }

        public int TargetVertexCount { get; init; }

        public double NumericalTolerance { get; init; } = 1e-8;

        /// <summary>
        /// How far a kept breakline may leave its original line, in 3D, when points along its straight stretches
        /// are dropped. Null uses <see cref="NumericalTolerance"/>; zero keeps every point.
        /// </summary>
        public double? LineTolerance { get; init; }

        public int MaximumRounds { get; init; } = 64;

        public Func<bool>? ShouldCancel { get; init; }

        /// <summary>Optional per-operation timing observer used by reproducible benchmarks.</summary>
        public Action<Phase, TimeSpan>? RecordPhase { get; init; }
    }

    public sealed class Result
    {
        public required double[] Vertices { get; init; }

        public required int[] Faces { get; init; }

        public required int InputVertexCount { get; init; }

        public required int InputFaceCount { get; init; }

        public int OutputVertexCount => Vertices.Length / 3;

        public int OutputFaceCount => Faces.Length / 3;

        public required int ProtectedVertexCount { get; init; }

        public required double MaximumDeviation { get; init; }

        public required bool HasEqualDomain { get; init; }

        public required int Rounds { get; init; }

        public required TerminationReason Termination { get; init; }

        public required string Diagnostic { get; init; }

        public bool Reduced => OutputVertexCount < InputVertexCount;
    }

    /// <summary>
    /// Count mode corrects only triangles this close to the worst error each round, so the budget goes where the
    /// surface is furthest off instead of being spread evenly.
    /// </summary>
    private const double CountModeErrorShare = 0.5;

    private readonly record struct CellKey(long X, long Y);

    private sealed class SelectedPoints
    {
        private readonly double[] _sourceVertices;
        private readonly double _tolerance;
        private readonly double _inverseTolerance;
        private readonly Dictionary<CellKey, List<int>> _cells = new();

        public SelectedPoints(double[] sourceVertices, double tolerance)
        {
            _sourceVertices = sourceVertices;
            _tolerance = Math.Max(tolerance, 1e-12);
            _inverseTolerance = 1.0 / _tolerance;
        }

        public List<double> Vertices { get; } = new();

        public int Count => Vertices.Count / 3;

        public bool TryAddSource(int sourceIndex, out int selectedIndex) => TryAdd(
            _sourceVertices[sourceIndex * 3],
            _sourceVertices[sourceIndex * 3 + 1],
            _sourceVertices[sourceIndex * 3 + 2],
            out selectedIndex);

        public bool TryAdd(double x, double y, double z, out int selectedIndex)
        {
            CellKey cell = ToCell(x, y);
            for (long cy = cell.Y - 1; cy <= cell.Y + 1; cy++)
            {
                for (long cx = cell.X - 1; cx <= cell.X + 1; cx++)
                {
                    if (!_cells.TryGetValue(new CellKey(cx, cy), out List<int>? candidates))
                        continue;
                    foreach (int candidate in candidates)
                    {
                        if (Math.Abs(Vertices[candidate * 3] - x) <= _tolerance &&
                            Math.Abs(Vertices[candidate * 3 + 1] - y) <= _tolerance)
                        {
                            selectedIndex = candidate;
                            return false;
                        }
                    }
                }
            }

            selectedIndex = Count;
            Vertices.Add(x);
            Vertices.Add(y);
            Vertices.Add(z);
            if (!_cells.TryGetValue(cell, out List<int>? list))
            {
                list = new List<int>(1);
                _cells[cell] = list;
            }
            list.Add(selectedIndex);
            return true;
        }

        private CellKey ToCell(double x, double y) => new(
            (long)Math.Floor(x * _inverseTolerance),
            (long)Math.Floor(y * _inverseTolerance));
    }

    public static Result Simplify(
        double[] vertices,
        int[] faces,
        int[] requiredSegments,
        Options options)
    {
        ArgumentNullException.ThrowIfNull(vertices);
        ArgumentNullException.ThrowIfNull(faces);
        ArgumentNullException.ThrowIfNull(requiredSegments);
        ArgumentNullException.ThrowIfNull(options);
        Result result = Simplify(vertices, faces, requiredSegments, options, thinLines: true);
        // Dropping points along the lines moves them by up to a tolerance, which can make close lines touch.
        return result.Termination is TerminationReason.TriangulationFailed or TerminationReason.VerificationFailed
            or TerminationReason.NoProgress or TerminationReason.ResourceLimit
            ? Simplify(vertices, faces, requiredSegments, options, thinLines: false)
            : result;
    }

    private static Result Simplify(
        double[] vertices,
        int[] faces,
        int[] requiredSegments,
        Options options,
        bool thinLines)
    {
        var cancellation = new CancellationProbe(options.ShouldCancel);
        cancellation.ThrowIfCancelled();

        if (!Enum.IsDefined(options.Mode) ||
            (options.Mode == SimplificationMode.MaximumDeviation &&
             (!double.IsFinite(options.MaximumDeviation) || options.MaximumDeviation < 0.0)) ||
            (options.Mode == SimplificationMode.TargetVertexCount && options.TargetVertexCount < 3) ||
            !double.IsFinite(options.NumericalTolerance) || options.NumericalTolerance < 0.0 ||
            (options.LineTolerance is { } lineTolerance && !(lineTolerance >= 0.0 && double.IsFinite(lineTolerance))) ||
            options.MaximumRounds < 1)
        {
            return Fallback(vertices, faces, 0, 0, TerminationReason.UnsupportedInput,
                "Simplification options must select a known mode, use finite nonnegative tolerances, " +
                "a target of at least three vertices in count mode, and at least one round.");
        }

        var evaluatorOptions = new SurfaceDeviationEvaluator.Options
        {
            NumericalTolerance = options.NumericalTolerance,
            ShouldCancel = options.ShouldCancel
        };
        long phaseStarted = Stopwatch.GetTimestamp();
        SurfaceDeviationEvaluator.Result self = SurfaceDeviationEvaluator.Evaluate(
            vertices, faces, vertices, faces, evaluatorOptions);
        options.RecordPhase?.Invoke(Phase.Verification, Stopwatch.GetElapsedTime(phaseStarted));
        if (!self.IsValid || !self.HasEqualDomain)
        {
            return Fallback(vertices, faces, 0, 0, TerminationReason.UnsupportedInput,
                self.FailureReason ?? "The input is not a valid single-valued 2.5D terrain domain.");
        }

        int inputVertexCount = vertices.Length / 3;
        int inputFaceCount = faces.Length / 3;
        double numericalVerticalTolerance = Math.Max(
            options.NumericalTolerance,
            VerticalScale(vertices) * 1e-12);
        if (requiredSegments.Length % 2 != 0)
        {
            return Fallback(vertices, faces, 0, 0, TerminationReason.UnsupportedInput,
                "Required segments must contain vertex-index pairs.");
        }

        phaseStarted = Stopwatch.GetTimestamp();
        bool protectedGeometryValid = TryBuildProtectedGeometry(
            faces, inputFaceCount, inputVertexCount, requiredSegments,
            out bool[] used, out List<(int A, int B)> protectedEdges,
            out HashSet<long> inputBoundaryEdges, out HashSet<long> breaklineEdges,
            out string? topologyFailure);
        options.RecordPhase?.Invoke(Phase.ConstraintPreparation, Stopwatch.GetElapsedTime(phaseStarted));
        if (!protectedGeometryValid)
        {
            return Fallback(vertices, faces, 0, 0, TerminationReason.UnsupportedInput, topologyFailure!);
        }

        var lines = new ProtectedLineChains(inputVertexCount, protectedEdges, inputBoundaryEdges, breaklineEdges);
        bool[] protectedVertices = lines.SelectShapeVertices(
            vertices,
            thinLines ? options.LineTolerance ?? options.NumericalTolerance : 0.0,
            thinLines ? BorderTolerance(vertices, inputFaceCount, inputBoundaryEdges, self.ReferenceArea, options) : 0.0);
        int usedVertexCount = used.Count(value => value);
        int protectedVertexCount = protectedVertices.Count(value => value);
        bool countMode = options.Mode == SimplificationMode.TargetVertexCount;
        if (countMode && options.TargetVertexCount >= usedVertexCount)
        {
            return AcceptedInputForCount(vertices, faces, usedVertexCount, inputFaceCount, protectedVertexCount,
                options.TargetVertexCount);
        }
        if (countMode && protectedVertexCount > options.TargetVertexCount)
        {
            return Fallback(vertices, faces, protectedVertexCount, 0, TerminationReason.MandatorySetExceedsTarget,
                $"The {protectedVertexCount:N0}-vertex mandatory boundary/constraint set exceeds the " +
                $"{options.TargetVertexCount:N0}-vertex target.");
        }
        var selected = new SelectedPoints(vertices, options.NumericalTolerance);
        var sourceToSelected = new int[inputVertexCount];
        Array.Fill(sourceToSelected, -1);
        for (int source = 0; source < inputVertexCount; source++)
        {
            if (!protectedVertices[source])
                continue;
            selected.TryAddSource(source, out int selectedIndex);
            sourceToSelected[source] = selectedIndex;
        }

        var lockedEdges = new HashSet<long>(IndexedMeshTools.EdgeKeyComparer.Instance);
        var lockedSegments = new List<int>(); // incoming edges the refinement locks
        var selectedBoundary = new HashSet<long>(IndexedMeshTools.EdgeKeyComparer.Instance);
        var segments = new List<int>();
        Result? bestCountCandidate = null;
        Result StopCountOrFallback(int rounds, TerminationReason failureReason, string diagnostic) =>
            bestCountCandidate != null
                ? FinalizeCountResult(bestCountCandidate, rounds, diagnostic)
                : Fallback(vertices, faces, protectedVertexCount, rounds, failureReason, diagnostic);
        for (int round = 1; round <= options.MaximumRounds; round++)
        {
            cancellation.ThrowIfCancelled();
            phaseStarted = Stopwatch.GetTimestamp();
            segments.Clear();
            selectedBoundary.Clear();
            lines.AppendSegments(sourceToSelected, segments, selectedBoundary);
            int[] lineSegments = segments.ToArray();
            for (int i = 0; i < lineSegments.Length; i += 2)
                lockedEdges.Add(IndexedMeshTools.GetEdgeKey(lineSegments[i], lineSegments[i + 1]));
            segments.AddRange(lockedSegments);
            bool candidateBuilt = TryBuildCandidate(
                selected, segments, lineSegments, selectedBoundary, cancellation,
                out double[] candidateVertices, out int[] candidateFaces, out string? buildFailure);
            options.RecordPhase?.Invoke(Phase.Triangulation, Stopwatch.GetElapsedTime(phaseStarted));
            if (!candidateBuilt)
            {
                return StopCountOrFallback(round, TerminationReason.TriangulationFailed, buildFailure!);
            }

            phaseStarted = Stopwatch.GetTimestamp();
            MeshTopologyValidator.BoundaryGraphAnalysis candidateTopology =
                MeshTopologyValidator.AnalyzeBoundaryGraph(candidateFaces, candidateFaces.Length / 3);
            if (candidateTopology.NonManifoldEdgeCount != 0 ||
                candidateTopology.HasOpenBoundaryChains ||
                candidateTopology.BoundaryEdgeCount != selectedBoundary.Count)
            {
                options.RecordPhase?.Invoke(Phase.Verification, Stopwatch.GetElapsedTime(phaseStarted));
                return StopCountOrFallback(round, TerminationReason.VerificationFailed,
                    $"The candidate topology changed the terrain boundary or introduced a crack " +
                    $"(boundary edges {selectedBoundary.Count:N0} -> {candidateTopology.BoundaryEdgeCount:N0}, " +
                    $"open chains {candidateTopology.HasOpenBoundaryChains}, " +
                    $"non-manifold edges {candidateTopology.NonManifoldEdgeCount:N0}).");
            }

            var witnesses = new SurfaceDeviationEvaluator.FaceWitness[candidateFaces.Length / 3];
            SurfaceDeviationEvaluator.Result measured = SurfaceDeviationEvaluator.Evaluate(
                vertices, faces, candidateVertices, candidateFaces, evaluatorOptions, witnesses);
            options.RecordPhase?.Invoke(Phase.Verification, Stopwatch.GetElapsedTime(phaseStarted));
            if (!measured.IsValid || !measured.HasEqualDomain)
            {
                return StopCountOrFallback(round, TerminationReason.VerificationFailed,
                    measured.FailureReason ?? "Candidate surface verification failed.");
            }

            int candidateVertexCount = candidateVertices.Length / 3;
            if (countMode)
            {
                if (candidateVertexCount > options.TargetVertexCount)
                {
                    return StopCountOrFallback(
                        round, TerminationReason.VerificationFailed,
                        $"The triangulator produced {candidateVertexCount:N0} vertices, exceeding the " +
                        $"{options.TargetVertexCount:N0}-vertex target after mandatory geometry was inserted.");
                }

                if (candidateVertexCount < usedVertexCount &&
                    (bestCountCandidate == null || measured.MaximumDeviation < bestCountCandidate.MaximumDeviation))
                {
                    bestCountCandidate = new Result
                    {
                        Vertices = candidateVertices,
                        Faces = candidateFaces,
                        InputVertexCount = usedVertexCount,
                        InputFaceCount = inputFaceCount,
                        ProtectedVertexCount = protectedVertexCount,
                        MaximumDeviation = measured.MaximumDeviation,
                        HasEqualDomain = true,
                        Rounds = round,
                        Termination = TerminationReason.TargetCountSatisfied,
                        Diagnostic = $"Reduced {usedVertexCount:N0} to {candidateVertexCount:N0} vertices at or below " +
                            $"the {options.TargetVertexCount:N0}-vertex target; measured maximum deviation " +
                            $"{measured.MaximumDeviation:G6}."
                    };
                }

                phaseStarted = Stopwatch.GetTimestamp();
                bool countRefined = Refine(
                    vertices, faces, witnesses,
                    Math.Max(numericalVerticalTolerance, measured.MaximumDeviation * CountModeErrorShare), sourceToSelected, selected, lockedSegments, lockedEdges,
                    maxAdditions: Math.Min(options.TargetVertexCount - selected.Count, Math.Max(32, selected.Count / 2)));
                options.RecordPhase?.Invoke(Phase.Refinement, Stopwatch.GetElapsedTime(phaseStarted));
                if (!countRefined)
                    return StopCountOrFallback(round, TerminationReason.NoProgress,
                        "No further refinement fits the target.");
                continue;
            }

            if (measured.MaximumDeviation <= options.MaximumDeviation + numericalVerticalTolerance)
            {
                if (candidateVertices.Length / 3 >= usedVertexCount)
                {
                    return Fallback(vertices, faces, protectedVertexCount, round, TerminationReason.NoReductionAchieved,
                        "A verified candidate met the deviation bound but did not reduce the used vertex count.");
                }

                return new Result
                {
                    Vertices = candidateVertices,
                    Faces = candidateFaces,
                    InputVertexCount = usedVertexCount,
                    InputFaceCount = inputFaceCount,
                    ProtectedVertexCount = protectedVertexCount,
                    MaximumDeviation = measured.MaximumDeviation,
                    HasEqualDomain = true,
                    Rounds = round,
                    Termination = TerminationReason.ToleranceSatisfied,
                    Diagnostic = $"Reduced {usedVertexCount:N0} to {candidateVertices.Length / 3:N0} vertices within a measured maximum deviation of {measured.MaximumDeviation:G6} (design bound {options.MaximumDeviation:G6}, numerical tolerance {numericalVerticalTolerance:G6})."
                };
            }

            phaseStarted = Stopwatch.GetTimestamp();
            bool refined = Refine(
                vertices, faces, witnesses, options.MaximumDeviation + numericalVerticalTolerance,
                sourceToSelected, selected, lockedSegments, lockedEdges, int.MaxValue);
            options.RecordPhase?.Invoke(Phase.Refinement, Stopwatch.GetElapsedTime(phaseStarted));
            if (!refined)
            {
                return Fallback(vertices, faces, protectedVertexCount, round, TerminationReason.NoProgress,
                    $"Refinement stalled at a measured maximum deviation of {measured.MaximumDeviation:G6}.");
            }

            if (selected.Count >= usedVertexCount)
            {
                return Fallback(vertices, faces, protectedVertexCount, round, TerminationReason.NoReductionAchieved,
                    "Meeting the requested deviation required all incoming used vertices.");
            }
        }

        return StopCountOrFallback(options.MaximumRounds, TerminationReason.ResourceLimit,
            $"The simplifier reached its {options.MaximumRounds}-round resource limit before satisfying the active mode.");
    }

    /// <summary>
    /// How far a thinned border may leave the drawn one in plan. Border points off by this much all the way round
    /// change the covered area by about half of what <see cref="SurfaceDeviationEvaluator"/> takes as equal.
    /// </summary>
    private static double BorderTolerance(
        double[] vertices, int faceCount, HashSet<long> boundaryEdges, double area, Options options)
    {
        double length = 0.0;
        foreach (long key in boundaryEdges.OrderBy(static key => key))
        {
            int a = (int)(key >> 32), b = (int)(key & 0xffffffffL);
            length += Math.Sqrt(Geometry2D.DistanceSquared(
                vertices[a * 3], vertices[(a * 3) + 1], vertices[b * 3], vertices[(b * 3) + 1]));
        }
        double allowedArea = Math.Max(options.NumericalTolerance * options.NumericalTolerance * faceCount, area * 1e-10);
        return length > 0.0 ? Math.Min(options.LineTolerance ?? options.NumericalTolerance, allowedArea * 0.5 / length) : 0.0;
    }

    private static bool TryBuildProtectedGeometry(
        int[] faces,
        int faceCount,
        int vertexCount,
        int[] requiredSegments,
        out bool[] used,
        out List<(int A, int B)> protectedEdges,
        out HashSet<long> boundaryEdges,
        out HashSet<long> breaklineEdges,
        out string? failure)
    {
        used = new bool[vertexCount];
        protectedEdges = new List<(int A, int B)>();
        boundaryEdges = new HashSet<long>(IndexedMeshTools.EdgeKeyComparer.Instance);
        breaklineEdges = new HashSet<long>(IndexedMeshTools.EdgeKeyComparer.Instance);
        failure = null;
        var incidence = new Dictionary<long, int>(Math.Max(8, faceCount * 2), IndexedMeshTools.EdgeKeyComparer.Instance);
        for (int face = 0; face < faceCount; face++)
        {
            int a = faces[face * 3], b = faces[face * 3 + 1], c = faces[face * 3 + 2];
            used[a] = used[b] = used[c] = true;
            AddEdge(incidence, a, b); AddEdge(incidence, b, c); AddEdge(incidence, c, a);
        }

        var protectedKeys = new HashSet<long>(IndexedMeshTools.EdgeKeyComparer.Instance);
        foreach ((long key, int count) in incidence)
        {
            if (count > 2)
            {
                failure = "The incoming mesh contains a non-manifold edge.";
                return false;
            }
            if (count == 1)
            {
                protectedKeys.Add(key);
                boundaryEdges.Add(key);
            }
        }

        MeshTopologyValidator.BoundaryGraphAnalysis inputTopology =
            MeshTopologyValidator.AnalyzeBoundaryGraph(faces, faceCount);
        if (inputTopology.HasOpenBoundaryChains)
        {
            failure = "The incoming mesh boundary contains open chains or internal cracks.";
            return false;
        }

        for (int segment = 0; segment < requiredSegments.Length / 2; segment++)
        {
            int a = requiredSegments[segment * 2], b = requiredSegments[segment * 2 + 1];
            if ((uint)a >= (uint)vertexCount || (uint)b >= (uint)vertexCount || a == b)
            {
                failure = $"Required segment {segment} has invalid endpoint indices.";
                return false;
            }
            long key = IndexedMeshTools.GetEdgeKey(a, b);
            if (!incidence.ContainsKey(key))
            {
                failure = $"Required segment {segment} is not an edge of the incoming mesh.";
                return false;
            }
            protectedKeys.Add(key);
            breaklineEdges.Add(key);
        }

        foreach (long key in protectedKeys.OrderBy(value => value))
        {
            int a = (int)(key >> 32), b = (int)(key & 0xffffffffL);
            protectedEdges.Add((a, b));
        }
        return true;
    }

    private static void AddEdge(Dictionary<long, int> incidence, int a, int b)
    {
        long key = IndexedMeshTools.GetEdgeKey(a, b);
        incidence.TryGetValue(key, out int count);
        incidence[key] = count + 1;
    }

    private static double VerticalScale(double[] vertices)
    {
        double minZ = double.MaxValue, maxZ = double.MinValue;
        for (int i = 0; i < vertices.Length / 3; i++)
        {
            double z = vertices[i * 3 + 2];
            minZ = Math.Min(minZ, z);
            maxZ = Math.Max(maxZ, z);
        }
        return Math.Max(1.0, maxZ - minZ);
    }

    /// <summary>
    /// Triangulates the selected points under their own indices and keeps the part inside the terrain. It goes to
    /// the triangulator directly: TinEngine prepares raw survey input, and its fallback drops segments and points.
    /// </summary>
    private static bool TryBuildCandidate(
        SelectedPoints selected,
        List<int> segments,
        int[] requiredSegments,
        HashSet<long> boundaryEdges,
        CancellationProbe cancellation,
        out double[] vertices,
        out int[] faces,
        out string? failure)
    {
        vertices = Array.Empty<double>();
        faces = Array.Empty<int>();
        var polygon = new Polygon(selected.Count);
        var points = new Vertex[selected.Count];
        for (int i = 0; i < points.Length; i++)
        {
            points[i] = new Vertex(selected.Vertices[i * 3], selected.Vertices[(i * 3) + 1]) { ID = i };
            polygon.Add(points[i]);
        }
        for (int i = 0; i < segments.Count; i += 2)
        {
            if (segments[i] != segments[i + 1])
                polygon.Add(new Segment(points[segments[i]], points[segments[i + 1]], 1), false);
        }

        TriangleNetExtractor.Result mesh;
        try
        {
            mesh = TriangleNetExtractor.Extract(
                TriangulationHelper.TriangulatePolygon(polygon, new ConstraintOptions { Convex = true }));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            failure = $"The reduced points could not be triangulated: {exception.Message}";
            return false;
        }
        cancellation.ThrowIfCancelled();

        var hullFaces = new int[mesh.Faces.Length];
        var edges = new HashSet<long>(hullFaces.Length, IndexedMeshTools.EdgeKeyComparer.Instance);
        for (int i = 0; i < hullFaces.Length; i++)
        {
            hullFaces[i] = mesh.SourceIds[mesh.Faces[i]];
            if ((uint)hullFaces[i] >= (uint)selected.Count)
            {
                failure = "The triangulator added a point where required edges cross.";
                return false;
            }
        }
        for (int i = 0; i < hullFaces.Length; i++)
            edges.Add(IndexedMeshTools.GetEdgeKey(hullFaces[i], hullFaces[i - (i % 3) + ((i + 1) % 3)]));
        for (int i = 0; i < requiredSegments.Length; i += 2)
        {
            if (!edges.Contains(IndexedMeshTools.GetEdgeKey(requiredSegments[i], requiredSegments[i + 1])))
            {
                failure = "The candidate triangulation did not preserve every required segment.";
                return false;
            }
        }

        bool[]? inside = ClassifyByBoundary(hullFaces, hullFaces.Length / 3, boundaryEdges);
        if (inside == null)
        {
            failure = "The terrain border does not separate inside from outside.";
            return false;
        }

        var keptFaces = new List<int>(hullFaces.Length);
        for (int i = 0; i < hullFaces.Length; i++)
        {
            if (inside[i / 3])
                keptFaces.Add(hullFaces[i]);
        }
        if (keptFaces.Count == 0)
        {
            failure = "Triangulation produced no faces inside the incoming terrain domain.";
            return false;
        }
        Compact(selected.Vertices, keptFaces, out vertices, out faces);
        failure = null;
        return true;
    }

    /// <summary>
    /// Which faces of a hull triangulation lie inside the terrain, from its boundary edges alone: crossing one
    /// changes side, crossing any other edge does not, and beyond the hull is outside. A border that is straight
    /// but for rounding leaves hull slivers just outside it, far thinner than any tolerance, which measuring
    /// covered area cannot tell from inside. Null when the edges do not give one consistent answer.
    /// </summary>
    private static bool[]? ClassifyByBoundary(int[] faces, int faceCount, HashSet<long> boundaryEdges)
    {
        var edgeFaces = new Dictionary<long, (int First, int Second)>(faceCount * 2, IndexedMeshTools.EdgeKeyComparer.Instance);
        for (int face = 0; face < faceCount; face++)
        {
            for (int corner = 0; corner < 3; corner++)
            {
                long key = EdgeKey(faces, face, corner);
                if (!edgeFaces.TryGetValue(key, out (int First, int Second) pair))
                    edgeFaces[key] = (face, -1);
                else if (pair.Second < 0)
                    edgeFaces[key] = (pair.First, face);
                else
                    return null;
            }
        }

        var inside = new bool[faceCount];
        var known = new bool[faceCount];
        var pending = new Queue<int>();
        foreach ((long key, (int first, int second)) in edgeFaces)
        {
            if (second < 0 && !Assign(first, boundaryEdges.Contains(key)))
                return null;
        }

        int reached = 0;
        while (pending.TryDequeue(out int face))
        {
            reached++;
            for (int corner = 0; corner < 3; corner++)
            {
                long key = EdgeKey(faces, face, corner);
                (int first, int second) = edgeFaces[key];
                int neighbour = first == face ? second : first;
                if (neighbour >= 0 && !Assign(neighbour, inside[face] ^ boundaryEdges.Contains(key)))
                    return null;
            }
        }
        return reached == faceCount ? inside : null;

        bool Assign(int face, bool value)
        {
            if (known[face])
                return inside[face] == value;
            known[face] = true;
            inside[face] = value;
            pending.Enqueue(face);
            return true;
        }

        static long EdgeKey(int[] faces, int face, int corner) =>
            IndexedMeshTools.GetEdgeKey(faces[(face * 3) + corner], faces[(face * 3) + ((corner + 1) % 3)]);
    }

    private static void Compact(List<double> inputVertices, List<int> inputFaces, out double[] vertices, out int[] faces)
    {
        var oldToNew = new int[inputVertices.Count / 3];
        Array.Fill(oldToNew, -1);
        int count = 0;
        foreach (int old in inputFaces)
            if (oldToNew[old] < 0) oldToNew[old] = count++;
        vertices = new double[count * 3];
        for (int old = 0; old < oldToNew.Length; old++)
            if (oldToNew[old] >= 0) inputVertices.CopyTo(old * 3, vertices, oldToNew[old] * 3, 3);
        faces = new int[inputFaces.Count];
        for (int i = 0; i < faces.Length; i++) faces[i] = oldToNew[inputFaces[i]];
    }

    /// <summary>
    /// Corrects each output triangle once, where it is furthest from the incoming mesh: one vertex per triangle,
    /// so samples do not pile up beside each other. Adds the nearest unused corner of the incoming face there.
    /// When all three are in use the error is a crease running between them, so the nearest edge not
    /// locked yet is locked instead; with all three locked the incoming face itself is back.
    /// Incoming edges never cross, so this always works towards the incoming mesh. Returns false when nothing
    /// could be added.
    /// </summary>
    private static bool Refine(
        double[] vertices,
        int[] faces,
        SurfaceDeviationEvaluator.FaceWitness[] witnesses,
        double allowedDeviation,
        int[] sourceToSelected,
        SelectedPoints selected,
        List<int> segments,
        HashSet<long> lockedEdges,
        int maxAdditions)
    {
        int[] ranked = Enumerable.Range(0, witnesses.Length)
            .Where(face => witnesses[face].Deviation > allowedDeviation)
            .OrderByDescending(face => witnesses[face].Deviation).ThenBy(face => face)
            .ToArray();
        int additions = 0;
        bool changed = false;
        var lockedNow = new HashSet<long>(IndexedMeshTools.EdgeKeyComparer.Instance);
        foreach (int face in ranked)
        {
            SurfaceDeviationEvaluator.FaceWitness witness = witnesses[face];
            int nearest = -1;
            double nearestDistance = double.MaxValue;
            int edgeA = -1, edgeB = -1;
            double edgeDistance = double.MaxValue;
            bool awaitsLock = false;
            for (int corner = 0; corner < 3; corner++)
            {
                int a = faces[(witness.ReferenceFace * 3) + corner];
                int b = faces[(witness.ReferenceFace * 3) + ((corner + 1) % 3)];
                double dx = vertices[a * 3] - witness.X, dy = vertices[(a * 3) + 1] - witness.Y;
                double distance = Math.Sqrt((dx * dx) + (dy * dy));
                if (sourceToSelected[a] < 0 && distance < nearestDistance)
                {
                    nearest = a;
                    nearestDistance = distance;
                }
                int edgeStart = sourceToSelected[a], edgeEnd = sourceToSelected[b];
                if (edgeStart < 0 || edgeEnd < 0 || edgeStart == edgeEnd)
                    continue;
                long edge = IndexedMeshTools.GetEdgeKey(edgeStart, edgeEnd);
                awaitsLock |= lockedNow.Contains(edge);
                if (lockedEdges.Contains(edge))
                    continue;
                distance = Geometry2D.DistanceToSegment(
                    witness.X, witness.Y, vertices[a * 3], vertices[(a * 3) + 1], vertices[b * 3], vertices[(b * 3) + 1]);
                if (distance < edgeDistance)
                {
                    (edgeA, edgeB) = (a, b);
                    edgeDistance = distance;
                }
            }

            if (nearest >= 0)
            {
                if (additions >= maxAdditions)
                    continue;
                if (selected.TryAddSource(nearest, out int selectedIndex))
                    additions++;
                sourceToSelected[nearest] = selectedIndex;
                changed = true;
                continue;
            }

            if (edgeA >= 0)
            {
                int selectedA = sourceToSelected[edgeA], selectedB = sourceToSelected[edgeB];
                long edge = IndexedMeshTools.GetEdgeKey(selectedA, selectedB);
                lockedEdges.Add(edge);
                lockedNow.Add(edge);
                segments.Add(selectedA);
                segments.Add(selectedB);
                changed = true;
            }
            else if (!awaitsLock && additions < maxAdditions && selected.TryAdd(witness.X, witness.Y, witness.ReferenceZ, out _))
            {
                // The locks were in place and did not help. Before that, a point here would sit a rounding error
                // off an edge locked this round, and leave a triangle with no area against it.
                additions++;
                changed = true;
            }
        }
        return changed;
    }

    private static Result AcceptedInputForCount(
        double[] vertices,
        int[] faces,
        int usedVertexCount,
        int faceCount,
        int protectedVertexCount,
        int targetVertexCount) => new()
    {
        Vertices = vertices,
        Faces = faces,
        InputVertexCount = usedVertexCount,
        InputFaceCount = faceCount,
        ProtectedVertexCount = protectedVertexCount,
        MaximumDeviation = 0.0,
        HasEqualDomain = true,
        Rounds = 0,
        Termination = TerminationReason.TargetCountSatisfied,
        Diagnostic = $"The incoming {usedVertexCount:N0}-vertex mesh already satisfies the " +
            $"{targetVertexCount:N0}-vertex target and was kept unchanged."
    };

    private static Result FinalizeCountResult(Result best, int rounds, string stoppingDiagnostic) => new()
    {
        Vertices = best.Vertices,
        Faces = best.Faces,
        InputVertexCount = best.InputVertexCount,
        InputFaceCount = best.InputFaceCount,
        ProtectedVertexCount = best.ProtectedVertexCount,
        MaximumDeviation = best.MaximumDeviation,
        HasEqualDomain = best.HasEqualDomain,
        Rounds = rounds,
        Termination = TerminationReason.TargetCountSatisfied,
        Diagnostic = $"{best.Diagnostic} Search stopped after {rounds:N0} rounds: {stoppingDiagnostic}"
    };

    private static Result Fallback(
        double[] vertices,
        int[] faces,
        int protectedVertexCount,
        int rounds,
        TerminationReason termination,
        string diagnostic) => new()
    {
        Vertices = vertices,
        Faces = faces,
        InputVertexCount = vertices.Length / 3,
        InputFaceCount = faces.Length / 3,
        ProtectedVertexCount = protectedVertexCount,
        MaximumDeviation = 0.0,
        HasEqualDomain = true,
        Rounds = rounds,
        Termination = termination,
        Diagnostic = diagnostic
    };
}
