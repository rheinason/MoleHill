using System.Diagnostics;
using TriangleNet;
using TriangleNet.Geometry;
using TriangleNet.Meshing;

namespace MoleHill.Core.Engine;

public enum TinEngineBuildPhase
{
    WaitingForGate,
    GateAcquired,
    FullRebuildStarting
}

public readonly record struct TinEngineBuildProgress(TinEngineBuildPhase Phase, TimeSpan GateWait);

/// <summary>
/// Main TIN triangulation orchestrator with XY-hash caching.
/// Persists between GH solves as a field on the component.
/// </summary>
public class TinEngine
{
    // Incremental add/remove needs three coordinate dictionaries. Above this size their build cost and
    // retained memory outweigh the shortcut; exact cache hits and Z-only updates remain available.
    private const int IncrementalTopologyVertexLimit = 250_000;
    private const int MinSteinerPointCap = 25_000;
    private const int MaxSteinerPointCap = 250_000;
    private const int SteinerPointCapMultiplier = 12;
    private const int PlainFallbackVertexLimit = 100_000;
    private const int PlainFallbackSegmentLimit = 150_000;

    private InputSnapshot? _cachedSnapshot;
    private TinResult? _cachedResult;
    private Mesh? _cachedMesh;
    // True when the cached mesh came from the plain-Delaunay fallback, which drops every input segment:
    // its subsegments are then only the hull, not the constraints.
    private bool _cachedMeshDroppedSegments;
    private IncrementalTopologyState? _topologyState;
    // The last full rebuild, for making _topologyState from when a single-point edit first needs it.
    private RebuildInput? _rebuildInput;
    // The triangles _cachedMesh is made of, which the next rebuild makes its mesh of; see TakeTrianglePool.
    private TriangleNet.TrianglePool? _trianglePool;
    private readonly object _gate = new();

    private sealed record RebuildInput(
        double[] XyCoords, int[] Segments, QualitySettings Quality, bool UseConvexHull, bool IncludeEdgeTopology);

    private readonly record struct XyKey(long XBits, long YBits)
    {
        public static XyKey FromValues(double x, double y) =>
            new(BitConverter.DoubleToInt64Bits(x), BitConverter.DoubleToInt64Bits(y));
    }

    private sealed class IncrementalTopologyState
    {
        public int[] Segments { get; }
        public Dictionary<XyKey, int> VertexIdByKey { get; }
        public HashSet<XyKey> ProtectedKeys { get; }
        public bool QualityConstrained { get; }
        public bool UseConvexHull { get; }
        public bool IncludeEdgeTopology { get; }

        public IncrementalTopologyState(
            int[] segments,
            Dictionary<XyKey, int> vertexIdByKey,
            HashSet<XyKey> protectedKeys,
            bool qualityConstrained,
            bool useConvexHull,
            bool includeEdgeTopology)
        {
            Segments = segments;
            VertexIdByKey = vertexIdByKey;
            ProtectedKeys = protectedKeys;
            QualityConstrained = qualityConstrained;
            UseConvexHull = useConvexHull;
            IncludeEdgeTopology = includeEdgeTopology;
        }
    }

    private readonly struct SegmentInfo
    {
        public readonly int A;
        public readonly int B;
        public readonly double X0;
        public readonly double Y0;
        public readonly double Dx;
        public readonly double Dy;
        public readonly double LengthSquared;
        public readonly double ToleranceSquared;
        public readonly Bounds2D Bounds;

        public SegmentInfo(
            int a,
            int b,
            double x0,
            double y0,
            double dx,
            double dy,
            double lengthSquared,
            double toleranceSquared,
            Bounds2D bounds)
        {
            A = a;
            B = b;
            X0 = x0;
            Y0 = y0;
            Dx = dx;
            Dy = dy;
            LengthSquared = lengthSquared;
            ToleranceSquared = toleranceSquared;
            Bounds = bounds;
        }
    }

    private readonly struct FaceInfo
    {
        public readonly int I0;
        public readonly int I1;
        public readonly int I2;
        public readonly double X0;
        public readonly double Y0;
        public readonly double X1;
        public readonly double Y1;
        public readonly double X2;
        public readonly double Y2;
        public readonly double Denominator;
        public readonly Bounds2D Bounds;

        public FaceInfo(
            int i0,
            int i1,
            int i2,
            double x0,
            double y0,
            double x1,
            double y1,
            double x2,
            double y2,
            double denominator,
            Bounds2D bounds)
        {
            I0 = i0;
            I1 = i1;
            I2 = i2;
            X0 = x0;
            Y0 = y0;
            X1 = x1;
            Y1 = y1;
            X2 = x2;
            Y2 = y2;
            Denominator = denominator;
            Bounds = bounds;
        }
    }

    public TinResult? Build(double[] xyCoords, double[] zValues,
                            int[] segments, QualitySettings quality,
                            out string? errorMessage,
                             bool useConvexHull = true,
                             double maxBoundaryEdgeLength = 0,
                             BoundaryTrianglePeelSettings? boundaryPeelSettings = null,
                             Func<bool>? shouldCancel = null,
                             Action<TinEngineBuildProgress>? reportProgress = null,
                             bool includeEdgeTopology = true)
    {
        var gateTimer = Stopwatch.StartNew();
        reportProgress?.Invoke(new TinEngineBuildProgress(TinEngineBuildPhase.WaitingForGate, TimeSpan.Zero));
        lock (_gate)
        {
            gateTimer.Stop();
            reportProgress?.Invoke(new TinEngineBuildProgress(TinEngineBuildPhase.GateAcquired, gateTimer.Elapsed));
            errorMessage = null;
            BoundaryTrianglePeelSettings peelSettings = boundaryPeelSettings
                ?? BoundaryTrianglePeelSettings.FromLegacyMaxBoundaryEdgeLength(maxBoundaryEdgeLength);
            int vertexCount = xyCoords.Length / 2;
            if (vertexCount < 3)
            {
                errorMessage = $"Only {vertexCount} vertices provided (need at least 3).";
                return null;
            }

            if (ArePointsCollinear(xyCoords, vertexCount))
            {
                errorMessage = "All points are collinear (lie on a single line). A TIN requires non-collinear points.";
                return null;
            }

            ThrowIfCancellationRequested(shouldCancel);

            ulong xyHash = InputSnapshot.ComputeXyHash(
                xyCoords,
                segments,
                quality,
                useConvexHull,
                maxBoundaryEdgeLength,
                peelSettings,
                includeEdgeTopology);

            if (_cachedSnapshot != null && _cachedResult != null &&
                xyHash == _cachedSnapshot.XyHash)
            {
                ulong zHash = InputSnapshot.ComputeZHash(zValues);
                if (zHash == _cachedSnapshot.ZHash)
                {
                    return _cachedResult;
                }

                // WithUpdatedZ only rewrites vertices that map to an input index. A Steiner point —
                // where a breakline crosses a contour or another breakline — takes its Z from the
                // constraints through it, so a Z-only edit must re-interpolate it or the crossing
                // keeps the old elevation and the edited breakline stops controlling the terrain.
                bool needsInterpolation = HasInterpolatedVertices(_cachedResult, vertexCount);
                if ((peelSettings.UsesSlopeCriterion || needsInterpolation) && _cachedMesh != null)
                {
                    _cachedSnapshot = new InputSnapshot(xyHash, zHash);
                    _cachedResult = BuildResult(
                        _cachedMesh,
                        xyCoords,
                        zValues,
                        segments,
                        peelSettings,
                        includeEdgeTopology);
                    return _cachedResult;
                }

                if (!needsInterpolation)
                {
                    _cachedSnapshot = new InputSnapshot(xyHash, zHash);
                    _cachedResult = _cachedResult.WithUpdatedZ(zValues);
                    return _cachedResult;
                }

                // Steiner points but no retained mesh to re-interpolate them on: rebuild below.
            }

            if (TryApplyIncrementalEdit(
                xyCoords,
                zValues,
                segments,
                quality,
                useConvexHull,
                peelSettings,
                includeEdgeTopology,
                out var incrementalResult))
            {
                ulong zHash = InputSnapshot.ComputeZHash(zValues);
                _cachedSnapshot = new InputSnapshot(xyHash, zHash);
                _cachedResult = incrementalResult;
                errorMessage = null;
                return incrementalResult;
            }

            ThrowIfCancellationRequested(shouldCancel);
            reportProgress?.Invoke(new TinEngineBuildProgress(TinEngineBuildPhase.FullRebuildStarting, gateTimer.Elapsed));
            var result = FullRebuild(
                xyCoords, zValues, segments, quality, () => TakeTrianglePool(vertexCount),
                out errorMessage, out IMesh? builtMesh, out bool droppedSegments, useConvexHull, peelSettings, includeEdgeTopology, shouldCancel);
            if (result != null)
            {
                _cachedSnapshot = new InputSnapshot(xyHash, InputSnapshot.ComputeZHash(zValues));
                _cachedResult = result;
                _cachedMesh = builtMesh as Mesh;
                _cachedMeshDroppedSegments = droppedSegments;
                _topologyState = null;
                _rebuildInput = _cachedMesh != null && vertexCount <= IncrementalTopologyVertexLimit
                    ? new RebuildInput(
                        (double[])xyCoords.Clone(), (int[])segments.Clone(), quality, useConvexHull, includeEdgeTopology)
                    : null;
            }
            return result;
        }
    }

    /// <summary>
    /// Visits the constraint (contour, breakline, boundary) edges of <paramref name="result"/> among the
    /// vertices <paramref name="vertexMask"/> marks, as vertex pairs in the result's numbering. Read off
    /// Triangle.NET's subsegments, so a segment split at a T-junction or a Steiner point is reported as its
    /// pieces. Returns false (visiting nothing) when <paramref name="result"/> is not the engine's current
    /// result, no constrained mesh is retained, or the mesh came from the plain-Delaunay fallback (which
    /// keeps no input segment).
    /// </summary>
    public bool VisitConstraintEdges(TinResult result, bool[] vertexMask, Action<int, int> visit)
    {
        lock (_gate)
        {
            if (_cachedMesh == null || _cachedMeshDroppedSegments || !ReferenceEquals(result, _cachedResult))
                return false;

            // Segment endpoints carry Vertex.ID, which the result exposes as SourceIds: map ids to output
            // indices through an array. Ids are unique (input indices, then Steiner points numbered past
            // them); a vertex re-keyed to -1 by an incremental edit falls back to an exact XY lookup.
            int[] sourceIds = result.SourceIds;
            double[] xyz = result.Vertices;
            int limit = Math.Min(result.VertexCount, vertexMask.Length);
            int maxId = -1;
            for (int i = 0; i < limit; i++)
            {
                if (vertexMask[i] && sourceIds[i] > maxId)
                    maxId = sourceIds[i];
            }

            var outputById = new int[maxId + 1];
            Array.Fill(outputById, -1);
            Dictionary<XyKey, int>? unkeyed = null;
            for (int i = 0; i < limit; i++)
            {
                if (!vertexMask[i])
                    continue;
                int id = sourceIds[i];
                if (id >= 0)
                {
                    outputById[id] = i;
                }
                else
                {
                    unkeyed ??= new Dictionary<XyKey, int>();
                    unkeyed[XyKey.FromValues(xyz[i * 3], xyz[i * 3 + 1])] = i;
                }
            }

            int Lookup(Vertex v)
            {
                int id = v.ID;
                if (id >= 0)
                    return id < outputById.Length ? outputById[id] : -1;
                return unkeyed != null && unkeyed.TryGetValue(XyKey.FromValues(v.X, v.Y), out int index) ? index : -1;
            }

            foreach (var segment in _cachedMesh.Segments)
            {
                int a = Lookup(segment.GetVertex(0));
                if (a < 0)
                    continue;
                int b = Lookup(segment.GetVertex(1));
                if (b >= 0)
                    visit(a, b);
            }

            return true;
        }
    }

    public void InvalidateCache()
    {
        lock (_gate)
        {
            _cachedSnapshot = null;
            _cachedResult = null;
            _cachedMesh = null;
            _topologyState = null;
            _rebuildInput = null;
            _trianglePool = null;
        }
    }

    /// <summary>
    /// The triangles of the cached mesh, to build the next one from. That ends the cached mesh, so everything
    /// cached goes with it: were the rebuild to fail, the next build starts cold. Called at the last moment,
    /// when triangulation starts, because until then a rebuild can be cancelled and the cache has to survive that.
    /// </summary>
    private TriangleNet.TrianglePool TakeTrianglePool(int vertexCount)
    {
        _cachedSnapshot = null;
        _cachedResult = null;
        _cachedMesh = null;
        _topologyState = null;
        _rebuildInput = null;

        // A mesh has about two triangles per vertex. Do not hold on to those of a terrain that was far larger.
        if (_trianglePool != null && _trianglePool.Capacity > Math.Max(8L * vertexCount, 100_000))
            _trianglePool = null;

        return _trianglePool ??= new TriangleNet.TrianglePool();
    }

    private static Dictionary<XyKey, int> BuildInputIndexByKey(double[] xyCoords)
    {
        int count = xyCoords.Length / 2;
        var map = new Dictionary<XyKey, int>(count);
        for (int i = 0; i < count; i++)
        {
            var key = XyKey.FromValues(xyCoords[i * 2], xyCoords[i * 2 + 1]);
            map[key] = i;
        }
        return map;
    }

    private static bool HasInterpolatedVertices(TinResult result, int inputVertexCount)
    {
        int[] sourceIds = result.SourceIds;
        for (int i = 0; i < result.VertexCount; i++)
        {
            int srcId = sourceIds[i];
            if (srcId < 0 || srcId >= inputVertexCount)
                return true;
        }

        return false;
    }

    private static bool AreSegmentsEqual(int[] a, int[] b)
    {
        if (ReferenceEquals(a, b)) return true;
        if (a.Length != b.Length) return false;
        for (int i = 0; i < a.Length; i++)
        {
            if (a[i] != b[i]) return false;
        }
        return true;
    }

    private static IncrementalTopologyState? CreateTopologyState(
        Mesh mesh,
        double[] xyCoords,
        int[] segments,
        QualitySettings quality,
        bool useConvexHull,
        bool includeEdgeTopology)
    {
        var inputIndexByKey = BuildInputIndexByKey(xyCoords);
        if (inputIndexByKey.Count != xyCoords.Length / 2)
        {
            return null;
        }

        var meshIdByKey = new Dictionary<XyKey, int>(mesh.Vertices.Count);
        foreach (var v in mesh.Vertices)
        {
            meshIdByKey[XyKey.FromValues(v.X, v.Y)] = v.ID;
        }

        var vertexIdByKey = new Dictionary<XyKey, int>(inputIndexByKey.Count);
        foreach (var key in inputIndexByKey.Keys)
        {
            if (!meshIdByKey.TryGetValue(key, out int id))
            {
                return null;
            }
            vertexIdByKey[key] = id;
        }

        var protectedKeys = new HashSet<XyKey>();
        int inputVertexCount = xyCoords.Length / 2;
        int segCount = segments.Length / 2;
        for (int i = 0; i < segCount; i++)
        {
            int a = segments[i * 2];
            int b = segments[i * 2 + 1];
            if (a < 0 || b < 0 || a >= inputVertexCount || b >= inputVertexCount)
            {
                continue;
            }

            protectedKeys.Add(XyKey.FromValues(xyCoords[a * 2], xyCoords[a * 2 + 1]));
            protectedKeys.Add(XyKey.FromValues(xyCoords[b * 2], xyCoords[b * 2 + 1]));
        }

        return new IncrementalTopologyState(
            (int[])segments.Clone(),
            vertexIdByKey,
            protectedKeys,
            quality.HasConstraints,
            useConvexHull,
            includeEdgeTopology);
    }

    private bool TryApplyIncrementalEdit(
        double[] xyCoords, double[] zValues, int[] segments, QualitySettings quality, bool useConvexHull,
        BoundaryTrianglePeelSettings boundaryPeelSettings,
        bool includeEdgeTopology,
        out TinResult? result)
    {
        result = null;

        if (_cachedMesh == null)
        {
            return false;
        }

        if (_topologyState == null)
        {
            // Its lookups cost a good part of a rebuild, and most rebuilds (each frame of a dragged breakline)
            // are followed by another, so they are made only for an edit that can be one point more or less.
            if (_rebuildInput is not { } last ||
                Math.Abs(xyCoords.Length - last.XyCoords.Length) != 2 ||
                !AreSegmentsEqual(last.Segments, segments))
            {
                return false;
            }

            _topologyState = CreateTopologyState(
                _cachedMesh, last.XyCoords, last.Segments, last.Quality, last.UseConvexHull, last.IncludeEdgeTopology);
            _rebuildInput = null;
            if (_topologyState == null)
            {
                return false;
            }
        }

        if (quality.HasConstraints || _topologyState.QualityConstrained)
        {
            return false;
        }

        if (_topologyState.UseConvexHull != useConvexHull)
        {
            return false;
        }

        if (_topologyState.IncludeEdgeTopology != includeEdgeTopology)
        {
            return false;
        }

        if (!AreSegmentsEqual(_topologyState.Segments, segments))
        {
            return false;
        }

        var currentIndexByKey = BuildInputIndexByKey(xyCoords);
        var previousMap = _topologyState.VertexIdByKey;

        var removed = new List<XyKey>(1);
        foreach (var key in previousMap.Keys)
        {
            if (!currentIndexByKey.ContainsKey(key))
            {
                removed.Add(key);
                if (removed.Count > 1) return false;
            }
        }

        var added = new List<XyKey>(1);
        foreach (var key in currentIndexByKey.Keys)
        {
            if (!previousMap.ContainsKey(key))
            {
                added.Add(key);
                if (added.Count > 1) return false;
            }
        }

        if (added.Count == 0 && removed.Count == 0)
        {
            return false;
        }

        // Keep this path robust: only a single add or a single remove per solve.
        if (added.Count > 0 && removed.Count > 0)
        {
            return false;
        }

        if (removed.Count == 1)
        {
            var key = removed[0];
            if (_topologyState.ProtectedKeys.Contains(key))
            {
                return false;
            }

            if (!previousMap.TryGetValue(key, out int vertexId))
            {
                return false;
            }

            if (!_cachedMesh.CanDeletePoint(vertexId))
            {
                return false;
            }

            if (!_cachedMesh.TryDeletePoint(vertexId))
            {
                return false;
            }
        }
        else if (added.Count == 1)
        {
            var key = added[0];
            double x = BitConverter.Int64BitsToDouble(key.XBits);
            double y = BitConverter.Int64BitsToDouble(key.YBits);

            if (!_cachedMesh.TryInsertPoint(x, y, out _))
            {
                return false;
            }
        }

        // The insert/delete shifted the input array, so every surviving mesh vertex's Vertex.ID
        // (assigned at full-rebuild time as its input index) is now stale. Re-key every vertex to
        // its CURRENT input index so BuildResult's zValues[srcId] lookup stays valid; anything not
        // found (Steiner points) gets -1, which BuildResult already treats as "needs interpolation".
        foreach (var v in _cachedMesh.Vertices)
        {
            v.ID = currentIndexByKey.TryGetValue(XyKey.FromValues(v.X, v.Y), out int inputIndex)
                ? inputIndex
                : -1;
        }

        previousMap.Clear();
        foreach (var kv in currentIndexByKey)
        {
            previousMap[kv.Key] = kv.Value;
        }

        result = BuildResult(
            _cachedMesh,
            xyCoords,
            zValues,
            segments,
            boundaryPeelSettings,
            includeEdgeTopology);
        return true;
    }

    private static bool ArePointsCollinear(double[] xyCoords, int vertexCount)
    {
        if (vertexCount < 3) return true;

        double x0 = xyCoords[0], y0 = xyCoords[1];

        int secondIdx = -1;
        for (int i = 1; i < vertexCount; i++)
        {
            double dx = xyCoords[i * 2] - x0;
            double dy = xyCoords[i * 2 + 1] - y0;
            if (dx * dx + dy * dy > 1e-20)
            {
                secondIdx = i;
                break;
            }
        }
        if (secondIdx < 0) return true;

        double x1 = xyCoords[secondIdx * 2], y1 = xyCoords[secondIdx * 2 + 1];
        double baseLen = Math.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0));

        for (int i = 1; i < vertexCount; i++)
        {
            if (i == secondIdx) continue;
            double xi = xyCoords[i * 2], yi = xyCoords[i * 2 + 1];
            double cross = Math.Abs((x1 - x0) * (yi - y0) - (y1 - y0) * (xi - x0));
            if (cross / baseLen > 1e-10) return false;
        }
        return true;
    }

    private static double TJunctionTolerance(double[] xyCoords)
    {
        double magnitude = 1.0;
        foreach (double value in xyCoords)
            magnitude = Math.Max(magnitude, Math.Abs(value));
        return magnitude * 1e-9;
    }

    private static TinResult? FullRebuild(double[] xyCoords, double[] zValues,
                                           int[] segments, QualitySettings quality,
                                           Func<TriangleNet.TrianglePool> takePool,
                                           out string? errorMessage, out IMesh? builtMesh,
                                           out bool droppedSegments,
                                           bool useConvexHull,
                                           BoundaryTrianglePeelSettings boundaryPeelSettings,
                                           bool includeEdgeTopology,
                                           Func<bool>? shouldCancel = null)
    {
        builtMesh = null;
        droppedSegments = false;
        errorMessage = null;
        int vertexCount = xyCoords.Length / 2;
        if (vertexCount < 3)
        {
            errorMessage = $"Only {vertexCount} vertices provided.";
            return null;
        }

        // A breakline ending on another leaves a vertex on its segment, which Triangle cannot insert; see
        // BreaklineTJunctions. The tolerance is floating-point noise at the coordinates' magnitude, not a
        // drawing tolerance: anything coarser is a real gap that the CDT handles on its own.
        segments = BreaklineTJunctions.SplitAtVertices(xyCoords, segments, TJunctionTolerance(xyCoords), out _);

        var polygon = new Polygon(vertexCount);
        var vertices = new Vertex[vertexCount];

        for (int i = 0; i < vertexCount; i++)
        {
            if ((i & 255) == 0)
                ThrowIfCancellationRequested(shouldCancel);

            var v = new Vertex(xyCoords[i * 2], xyCoords[i * 2 + 1]);
            v.ID = i;
            vertices[i] = v;
            polygon.Add(v);
        }

        int segCount = segments.Length / 2;
        for (int i = 0; i < segCount; i++)
        {
            if ((i & 255) == 0)
                ThrowIfCancellationRequested(shouldCancel);

            int a = segments[i * 2];
            int b = segments[i * 2 + 1];
            if (a >= 0 && a < vertexCount && b >= 0 && b < vertexCount && a != b)
            {
                polygon.Add(new Segment(vertices[a], vertices[b], 1), false);
            }
        }

        // Attempt 1: Conforming CDT with quality
        ThrowIfCancellationRequested(shouldCancel);
        var result = TryTriangulate(polygon, vertexCount, segCount, quality, conforming: true, out errorMessage, useConvexHull, takePool, shouldCancel);
        if (result != null)
        {
            builtMesh = result;
            return BuildResult(result, xyCoords, zValues, segments, boundaryPeelSettings, includeEdgeTopology);
        }

        // Attempt 2: Non-conforming CDT with quality
        if (segCount > 0)
        {
            ThrowIfCancellationRequested(shouldCancel);
            var ncResult = TryTriangulate(polygon, vertexCount, segCount, quality, conforming: false, out _, useConvexHull, takePool, shouldCancel);
            if (ncResult != null)
            {
                builtMesh = ncResult;
                errorMessage = "Using non-conforming CDT for tightly spaced breaklines. Edges follow breaklines but mesh is not strictly Delaunay.";
                return BuildResult(ncResult, xyCoords, zValues, segments, boundaryPeelSettings, includeEdgeTopology);
            }
        }

        // Attempt 3: Conforming CDT without quality
        if (quality.HasConstraints)
        {
            ThrowIfCancellationRequested(shouldCancel);
            var fallback = TryTriangulate(polygon, vertexCount, segCount, QualitySettings.None, conforming: true, out _, useConvexHull, takePool, shouldCancel);
            if (fallback != null)
            {
                builtMesh = fallback;
                errorMessage = "Quality constraints (max area / min angle) could not be applied. Using CDT without refinement.";
                return BuildResult(fallback, xyCoords, zValues, segments, boundaryPeelSettings, includeEdgeTopology);
            }
        }

        // Attempt 4: Non-conforming CDT without quality
        if (segCount > 0 && quality.HasConstraints)
        {
            ThrowIfCancellationRequested(shouldCancel);
            var ncFallback = TryTriangulate(polygon, vertexCount, segCount, QualitySettings.None, conforming: false, out _, useConvexHull, takePool, shouldCancel);
            if (ncFallback != null)
            {
                builtMesh = ncFallback;
                errorMessage = "Using non-conforming CDT without quality constraints. Breakline edges preserved but no refinement.";
                return BuildResult(ncFallback, xyCoords, zValues, segments, boundaryPeelSettings, includeEdgeTopology);
            }
        }

        // Attempt 5: Plain Delaunay (drops segments)
        if (segCount > 0)
        {
            ThrowIfCancellationRequested(shouldCancel);
            if (vertexCount > PlainFallbackVertexLimit || segCount > PlainFallbackSegmentLimit)
            {
                errorMessage = AppendBuildMessage(
                    errorMessage,
                    $"Skipped plain Delaunay fallback for large constrained input ({vertexCount:N0} verts, {segCount:N0} segments) to keep rebuilds responsive.");
                return null;
            }

            var plainOpts = new ConstraintOptions { ConformingDelaunay = false, Convex = false };
            try
            {
                var plainPoly = new Polygon(vertexCount);
                for (int i = 0; i < vertexCount; i++)
                {
                    if ((i & 255) == 0)
                        ThrowIfCancellationRequested(shouldCancel);

                    plainPoly.Add(new Vertex(xyCoords[i * 2], xyCoords[i * 2 + 1]) { ID = i });
                }

                var mesh = TriangulationHelper.TriangulatePolygon(plainPoly, plainOpts, null, takePool());
                if (mesh.Triangles.Count > 0)
                {
                    builtMesh = mesh;
                    droppedSegments = true;
                    errorMessage = segCount > 0
                        ? $"Breakline constraints could not be enforced ({errorMessage?.TrimEnd('.') ?? "unknown reason"}). Falling back to plain Delaunay."
                        : null;
                    return BuildResult(mesh, xyCoords, zValues, Array.Empty<int>(), boundaryPeelSettings, includeEdgeTopology);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                errorMessage = AppendBuildMessage(errorMessage, $"Plain Delaunay fallback failed: {ex.Message}");
            }
        }

        double minX = double.MaxValue, maxX = double.MinValue;
        double minY = double.MaxValue, maxY = double.MinValue;
        for (int i = 0; i < vertexCount; i++)
        {
            double x = xyCoords[i * 2], y = xyCoords[i * 2 + 1];
            if (x < minX) minX = x; if (x > maxX) maxX = x;
            if (y < minY) minY = y; if (y > maxY) maxY = y;
        }
        double spanX = maxX - minX, spanY = maxY - minY;

        errorMessage = $"Triangulation failed with {vertexCount} vertices. "
            + $"XY extent: {spanX:G4} x {spanY:G4}. "
            + (spanX < 1e-6 || spanY < 1e-6
                ? "Points appear nearly collinear or coincident."
                : "Try increasing the deduplication tolerance.");
        return null;
    }

    private static IMesh? TryTriangulate(Polygon polygon, int vertexCount, int segCount,
                                          QualitySettings quality,
                                          bool conforming,
                                          out string? errorMessage,
                                          bool useConvexHull,
                                          Func<TriangleNet.TrianglePool> takePool,
                                          Func<bool>? shouldCancel = null)
    {
        errorMessage = null;
        ThrowIfCancellationRequested(shouldCancel);

        // ConformingDelaunay inserts Steiner points to make the mesh globally Delaunay across
        // constrained edges. This is expensive and unnecessary for plain terrain CDT — non-conforming
        // CDT still respects all segment constraints, just without extra Steiner insertion.
        // Only enable conforming when quality refinement is also requested (e.g. Remesh component).
        var constraintOpts = new ConstraintOptions
        {
            ConformingDelaunay = conforming && segCount > 0 && quality.HasConstraints,
            Convex = useConvexHull,
            SegmentSplitting = 0
        };

        TriangleNet.Meshing.QualityOptions? qualityOpts = null;
        if (quality.HasConstraints)
        {
            qualityOpts = new TriangleNet.Meshing.QualityOptions();
            if (quality.MaxArea > 0)
                qualityOpts.MaximumArea = quality.MaxArea;
            if (quality.MinAngle > 0)
                qualityOpts.MinimumAngle = quality.MinAngle;
            qualityOpts.SteinerPoints = ComputeSteinerPointCap(vertexCount, segCount, quality, conforming);
        }

        IMesh mesh;
        try
        {
            mesh = TriangulationHelper.TriangulatePolygon(polygon, constraintOpts, qualityOpts, takePool());
        }
        catch (Exception ex)
        {
            errorMessage = $"Triangle.NET: {ex.Message}";
            return null;
        }

        if (mesh.Triangles.Count == 0)
        {
            errorMessage = "Triangulation produced 0 triangles.";
            return null;
        }

        return mesh;
    }

    private static int ComputeSteinerPointCap(int vertexCount, int segCount, QualitySettings quality, bool conforming)
    {
        int complexity = Math.Max(vertexCount + Math.Max(segCount, 0), vertexCount);
        int multiplier = quality.HasConstraints ? SteinerPointCapMultiplier : Math.Max(4, SteinerPointCapMultiplier / 2);
        if (!conforming)
            multiplier = Math.Max(2, multiplier / 2);

        long cap = (long)complexity * multiplier;
        cap = Math.Max(cap, MinSteinerPointCap);
        cap = Math.Min(cap, MaxSteinerPointCap);
        return (int)cap;
    }

    private static string AppendBuildMessage(string? existing, string addition)
    {
        if (string.IsNullOrWhiteSpace(existing))
            return addition;
        if (string.IsNullOrWhiteSpace(addition))
            return existing;
        return $"{existing} {addition}";
    }

    private static void ThrowIfCancellationRequested(Func<bool>? shouldCancel)
    {
        if (shouldCancel?.Invoke() == true)
            throw new OperationCanceledException("Triangulation cancelled.");
    }

    private static TinResult BuildResult(
        IMesh mesh,
        double[] xyCoords,
        double[] zValues,
        int[] segments,
        BoundaryTrianglePeelSettings boundaryPeelSettings,
        bool includeEdgeTopology)
    {
        var extracted = TriangleNetExtractor.Extract(
            mesh,
            includeNativeAdjacency: boundaryPeelSettings.Enabled);
        int outVertexCount = extracted.VertexCount;
        var outVerts = new double[outVertexCount * 3];
        var sourceIds = extracted.SourceIds;
        int inputVertexCount = xyCoords.Length / 2;

        // Use sourceIds (= original Vertex.ID = input index) for direct Z lookup.
        // This avoids building a coordinate-keyed dictionary for every output vertex.
        // Any vertex whose sourceId is out of range is a Steiner point needing interpolation.
        var steinerIndices = new List<int>();
        for (int outIndex = 0; outIndex < outVertexCount; outIndex++)
        {
            double x = extracted.Xy[outIndex * 2];
            double y = extracted.Xy[outIndex * 2 + 1];
            outVerts[outIndex * 3] = x;
            outVerts[outIndex * 3 + 1] = y;

            int srcId = extracted.SourceIds[outIndex];
            if (srcId >= 0 && srcId < inputVertexCount && !double.IsNaN(zValues[srcId]))
            {
                outVerts[outIndex * 3 + 2] = zValues[srcId];
            }
            else
            {
                outVerts[outIndex * 3 + 2] = double.NaN;
                steinerIndices.Add(outIndex);
            }
        }

        int faceCount = extracted.FaceCount;
        int[] outFaces = extracted.Faces;
        TriangleNetExtractor.NativeAdjacency? nativeAdjacency = extracted.Adjacency;
        bool canUseNativeAdjacency = nativeAdjacency?.IsValid == true;
        IndexedMeshTools.EdgeTopology? topology = null;
        if (includeEdgeTopology ||
            steinerIndices.Count > 0 ||
            (boundaryPeelSettings.Enabled && !canUseNativeAdjacency))
        {
            topology = IndexedMeshTools.BuildEdgeTopology(outFaces, faceCount);
        }

        if (steinerIndices.Count > 0)
        {
            InterpolateSteinerZ(outVerts, outVertexCount,
                                topology!.Edges, topology.EdgeCount,
                                outFaces, faceCount,
                                steinerIndices,
                                xyCoords, zValues, segments);
        }

        if (boundaryPeelSettings.Enabled)
        {
            // When auto-threshold is requested (maxBoundaryEdgeLength == 0), compute it from the
            // topology we already built rather than letting Cull rebuild edge topology internally.
            double maxBoundaryEdgeLength = boundaryPeelSettings.MaxBoundaryEdgeLength;
            double effectiveBoundaryEdgeLength = maxBoundaryEdgeLength == 0
                ? topology != null
                    ? TriangleBoundaryCuller.ComputeAutoThreshold(outVerts, topology)
                    : TriangleBoundaryCuller.ComputeAutoThreshold(
                        outVerts,
                        outFaces,
                        faceCount,
                        nativeAdjacency!)
                : maxBoundaryEdgeLength;
            BoundaryTrianglePeelSettings effectivePeelSettings = new()
            {
                Enabled = true,
                MaxBoundaryEdgeLength = effectiveBoundaryEdgeLength,
                MaxInteriorAngleDegrees = boundaryPeelSettings.MaxInteriorAngleDegrees,
                MaxSlopeAngleDegrees = boundaryPeelSettings.MaxSlopeAngleDegrees
            };

            TriangleBoundaryCuller.Result cullResult = canUseNativeAdjacency
                ? TriangleBoundaryCuller.CullUsingNativeAdjacency(
                    outVerts,
                    outVertexCount,
                    outFaces,
                    faceCount,
                    xyCoords,
                    segments,
                    effectivePeelSettings,
                    nativeAdjacency!)
                : TriangleBoundaryCuller.Cull(
                    outVerts,
                    outVertexCount,
                    outFaces,
                    faceCount,
                    xyCoords,
                    segments,
                    effectivePeelSettings);

            if (cullResult.Changed)
            {
                outVerts = IndexedMeshTools.CompactDoubleData(outVerts, 3, cullResult.NewToOld, cullResult.VertexCount);
                var compactedSourceIds = new int[cullResult.VertexCount];
                for (int newIdx = 0; newIdx < cullResult.VertexCount; newIdx++)
                    compactedSourceIds[newIdx] = sourceIds[cullResult.NewToOld[newIdx]];
                sourceIds = compactedSourceIds;
                outFaces = cullResult.Faces;
                outVertexCount = cullResult.VertexCount;
                faceCount = cullResult.FaceCount;
                topology = includeEdgeTopology
                    ? IndexedMeshTools.BuildEdgeTopology(outFaces, faceCount)
                    : null;
            }
        }

        int[] edgeList = includeEdgeTopology ? topology!.Edges : Array.Empty<int>();
        int edgeCount = includeEdgeTopology ? topology!.EdgeCount : 0;
        int[] nakedEdges = includeEdgeTopology ? topology!.NakedEdges : Array.Empty<int>();
        int nakedEdgeCount = includeEdgeTopology ? topology!.NakedEdgeCount : 0;

        return new TinResult(
            outVerts, outVertexCount,
            outFaces, faceCount,
            edgeList, edgeCount,
            nakedEdges, nakedEdgeCount,
            sourceIds);
    }

    private static void InterpolateSteinerZ(double[] verts, int vertCount,
                                             int[] edges, int edgeCount,
                                             int[] faces, int faceCount,
                                             List<int> steinerIndices,
                                             double[] inputXy, double[] inputZ, int[] inputSegments)
    {
        const double eps = 1e-9;
        int inputVertCount = inputXy.Length / 2;
        int inputSegCount = inputSegments.Length / 2;

        if (steinerIndices.Count == 0)
            return;

        void GatherCandidatesOrAll(
            SpatialHashGrid2D index,
            in Bounds2D queryBounds,
            List<int> candidates,
            SpatialHashGrid2D.QueryScratch scratch,
            int itemCount)
        {
            index.GatherCandidates(queryBounds, candidates, scratch);
            if (candidates.Count == 0)
            {
                for (int i = 0; i < itemCount; i++)
                    candidates.Add(i);
            }
        }

        var inputSegmentInfos = new List<SegmentInfo>(inputSegCount);

        for (int s = 0; s < inputSegCount; s++)
        {
            int a = inputSegments[s * 2];
            int b = inputSegments[s * 2 + 1];

            if (a < 0 || a >= inputVertCount || b < 0 || b >= inputVertCount || a == b)
                continue;

            double x0 = inputXy[a * 2];
            double y0 = inputXy[a * 2 + 1];
            double x1 = inputXy[b * 2];
            double y1 = inputXy[b * 2 + 1];
            double dx = x1 - x0;
            double dy = y1 - y0;
            double lenSq = dx * dx + dy * dy;
            if (lenSq < eps * eps)
                continue;

            double tol = Math.Sqrt(lenSq) * 1e-6 + 1e-8;
            inputSegmentInfos.Add(new SegmentInfo(
                a,
                b,
                x0,
                y0,
                dx,
                dy,
                lenSq,
                tol * tol,
                new Bounds2D(
                    Math.Min(x0, x1) - tol,
                    Math.Max(x0, x1) + tol,
                    Math.Min(y0, y1) - tol,
                    Math.Max(y0, y1) + tol)));
        }

        var edgeInfos = new List<SegmentInfo>(edgeCount);

        for (int e = 0; e < edgeCount; e++)
        {
            int i0 = edges[e * 2];
            int i1 = edges[e * 2 + 1];

            if (i0 < 0 || i0 >= vertCount || i1 < 0 || i1 >= vertCount || i0 == i1)
                continue;

            double x0 = verts[i0 * 3];
            double y0 = verts[i0 * 3 + 1];
            double x1 = verts[i1 * 3];
            double y1 = verts[i1 * 3 + 1];
            double dx = x1 - x0;
            double dy = y1 - y0;
            double lenSq = dx * dx + dy * dy;
            if (lenSq < eps * eps)
                continue;

            double tol = eps * (Math.Sqrt(lenSq) + 1.0);
            edgeInfos.Add(new SegmentInfo(
                i0,
                i1,
                x0,
                y0,
                dx,
                dy,
                lenSq,
                tol * tol,
                new Bounds2D(
                    Math.Min(x0, x1) - tol,
                    Math.Max(x0, x1) + tol,
                    Math.Min(y0, y1) - tol,
                    Math.Max(y0, y1) + tol)));
        }

        var faceInfos = new List<FaceInfo>(faceCount);

        for (int f = 0; f < faceCount; f++)
        {
            int i0 = faces[f * 3];
            int i1 = faces[f * 3 + 1];
            int i2 = faces[f * 3 + 2];

            if (i0 < 0 || i0 >= vertCount || i1 < 0 || i1 >= vertCount || i2 < 0 || i2 >= vertCount)
                continue;

            double x0 = verts[i0 * 3];
            double y0 = verts[i0 * 3 + 1];
            double x1 = verts[i1 * 3];
            double y1 = verts[i1 * 3 + 1];
            double x2 = verts[i2 * 3];
            double y2 = verts[i2 * 3 + 1];

            double denom = (y1 - y2) * (x0 - x2) + (x2 - x1) * (y0 - y2);
            if (Math.Abs(denom) < eps)
                continue;

            faceInfos.Add(new FaceInfo(
                i0,
                i1,
                i2,
                x0,
                y0,
                x1,
                y1,
                x2,
                y2,
                denom,
                new Bounds2D(
                    Math.Min(x0, Math.Min(x1, x2)) - eps,
                    Math.Max(x0, Math.Max(x1, x2)) + eps,
                    Math.Min(y0, Math.Min(y1, y2)) - eps,
                    Math.Max(y0, Math.Max(y1, y2)) + eps)));
        }

        var inputSegBounds = new Bounds2D[inputSegmentInfos.Count];
        for (int i = 0; i < inputSegmentInfos.Count; i++)
            inputSegBounds[i] = inputSegmentInfos[i].Bounds;

        var edgeBounds = new Bounds2D[edgeInfos.Count];
        for (int i = 0; i < edgeInfos.Count; i++)
            edgeBounds[i] = edgeInfos[i].Bounds;

        var faceBounds = new Bounds2D[faceInfos.Count];
        for (int i = 0; i < faceInfos.Count; i++)
            faceBounds[i] = faceInfos[i].Bounds;

        var inputSegIndex = SpatialHashGrid2D.Build(inputSegBounds);
        var edgeIndex = SpatialHashGrid2D.Build(edgeBounds);
        var faceIndex = SpatialHashGrid2D.Build(faceBounds);
        var inputSegScratch = new SpatialHashGrid2D.QueryScratch(inputSegmentInfos.Count);
        var edgeScratch = new SpatialHashGrid2D.QueryScratch(edgeInfos.Count);
        var faceScratch = new SpatialHashGrid2D.QueryScratch(faceInfos.Count);

        var inputSegCandidates = new List<int>(32);
        var edgeCandidates = new List<int>(32);
        var faceCandidates = new List<int>(32);

        bool TryResolveFromInputSegments(int si)
        {
            if (inputSegmentInfos.Count == 0)
                return false;

            double px = verts[si * 3];
            double py = verts[si * 3 + 1];
            GatherCandidatesOrAll(
                inputSegIndex,
                Bounds2D.FromPoint(px, py),
                inputSegCandidates,
                inputSegScratch,
                inputSegmentInfos.Count);

            foreach (int s in inputSegCandidates)
            {
                SegmentInfo segment = inputSegmentInfos[s];

                double t = ((px - segment.X0) * segment.Dx + (py - segment.Y0) * segment.Dy) / segment.LengthSquared;
                if (t < -0.001 || t > 1.001) continue;

                double projX = segment.X0 + t * segment.Dx;
                double projY = segment.Y0 + t * segment.Dy;
                double ddx = px - projX;
                double ddy = py - projY;
                double distSq = ddx * ddx + ddy * ddy;
                if (distSq >= segment.ToleranceSquared) continue;

                t = Math.Max(0, Math.Min(1, t));
                int a = segment.A;
                int b = segment.B;
                verts[si * 3 + 2] = inputZ[a] + t * (inputZ[b] - inputZ[a]);
                return true;
            }

            return false;
        }

        bool TryResolveFromEdges(int si)
        {
            if (edgeInfos.Count == 0)
                return false;

            double px = verts[si * 3];
            double py = verts[si * 3 + 1];
            GatherCandidatesOrAll(
                edgeIndex,
                Bounds2D.FromPoint(px, py),
                edgeCandidates,
                edgeScratch,
                edgeInfos.Count);

            foreach (int e in edgeCandidates)
            {
                SegmentInfo segment = edgeInfos[e];

                int i0 = segment.A;
                int i1 = segment.B;
                double z0 = verts[i0 * 3 + 2];
                double z1 = verts[i1 * 3 + 2];
                if (double.IsNaN(z0) || double.IsNaN(z1)) continue;

                double t = ((px - segment.X0) * segment.Dx + (py - segment.Y0) * segment.Dy) / segment.LengthSquared;
                if (t < -eps || t > 1.0 + eps) continue;

                double projX = segment.X0 + t * segment.Dx;
                double projY = segment.Y0 + t * segment.Dy;
                double ddx = px - projX;
                double ddy = py - projY;
                double distSq = ddx * ddx + ddy * ddy;
                if (distSq >= segment.ToleranceSquared) continue;

                t = Math.Max(0, Math.Min(1, t));
                verts[si * 3 + 2] = z0 + t * (z1 - z0);
                return true;
            }

            return false;
        }

        bool TryResolveFromFaces(int si)
        {
            if (faceInfos.Count == 0)
                return false;

            double px = verts[si * 3];
            double py = verts[si * 3 + 1];
            GatherCandidatesOrAll(
                faceIndex,
                Bounds2D.FromPoint(px, py),
                faceCandidates,
                faceScratch,
                faceInfos.Count);

            foreach (int f in faceCandidates)
            {
                FaceInfo face = faceInfos[f];

                int i0 = face.I0;
                int i1 = face.I1;
                int i2 = face.I2;
                double z0 = verts[i0 * 3 + 2];
                double z1 = verts[i1 * 3 + 2];
                double z2 = verts[i2 * 3 + 2];
                if (double.IsNaN(z0) || double.IsNaN(z1) || double.IsNaN(z2)) continue;

                double denom = face.Denominator;
                double w0 = ((face.Y1 - face.Y2) * (px - face.X2) + (face.X2 - face.X1) * (py - face.Y2)) / denom;
                double w1 = ((face.Y2 - face.Y0) * (px - face.X2) + (face.X0 - face.X2) * (py - face.Y2)) / denom;
                double w2 = 1.0 - w0 - w1;

                if (w0 < -1e-4 || w1 < -1e-4 || w2 < -1e-4) continue;

                verts[si * 3 + 2] = w0 * z0 + w1 * z1 + w2 * z2;
                return true;
            }

            return false;
        }

        // Priority 1: interpolate from input breakline segments.
        foreach (int si in steinerIndices)
        {
            if (!double.IsNaN(verts[si * 3 + 2])) continue;
            TryResolveFromInputSegments(si);
        }

        // Priority 2: interpolate from output edges.
        foreach (int si in steinerIndices)
        {
            if (!double.IsNaN(verts[si * 3 + 2])) continue;
            TryResolveFromEdges(si);
        }

        // Priority 3: interpolate from containing face.
        foreach (int si in steinerIndices)
        {
            if (!double.IsNaN(verts[si * 3 + 2])) continue;
            TryResolveFromFaces(si);
        }

        // Priority 4: iterative propagation for chain dependencies.
        int maxIter = steinerIndices.Count + 1;
        for (int iter = 0; iter < maxIter; iter++)
        {
            int resolved = 0;
            foreach (int si in steinerIndices)
            {
                if (!double.IsNaN(verts[si * 3 + 2])) continue;

                if (TryResolveFromEdges(si) || TryResolveFromFaces(si))
                    resolved++;
            }

            if (resolved == 0) break;
        }

        // Priority 5: nearest known vertex fallback.
        var knownVertexIndices = new List<int>(vertCount);
        for (int i = 0; i < vertCount; i++)
        {
            if (!double.IsNaN(verts[i * 3 + 2]))
                knownVertexIndices.Add(i);
        }

        foreach (int si in steinerIndices)
        {
            if (!double.IsNaN(verts[si * 3 + 2])) continue;

            if (knownVertexIndices.Count == 0)
                continue;

            double px = verts[si * 3];
            double py = verts[si * 3 + 1];
            double nearestZ = 0;
            double nearestDistSq = double.MaxValue;

            foreach (int i in knownVertexIndices)
            {
                double dx = verts[i * 3] - px;
                double dy = verts[i * 3 + 1] - py;
                double distSq = dx * dx + dy * dy;

                if (distSq < nearestDistSq)
                {
                    nearestDistSq = distSq;
                    nearestZ = verts[i * 3 + 2];
                }
            }

            verts[si * 3 + 2] = nearestZ;
        }
    }
}
