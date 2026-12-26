using TriangleNet.Geometry;
using TriangleNet.Meshing;

namespace MoleHill.Core.Engine;

[Flags]
public enum TriangulationWarningFlags
{
    None = 0,
    UsedNonConformingCdt = 1 << 0,
    DroppedQualityConstraints = 1 << 1,
    DroppedSegments = 1 << 2,
    UsedPlainDelaunayFallback = 1 << 3
}

public sealed class TriangulationOutcome
{
    public IMesh? Mesh { get; init; }

    public string? WarningMessage { get; init; }

    public TriangulationWarningFlags Flags { get; init; }

    public IReadOnlyList<string> FailureDetails { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Shared triangulation with multi-tier fallback.
/// Used by TinEngine, PadGrader, RemeshComponent, MeshAreaSplitter.
/// </summary>
public static class TriangulationHelper
{
    private static readonly object TriangulateLock = new();

    public static IMesh TriangulatePolygon(
        Polygon polygon,
        ConstraintOptions options,
        QualityOptions? qualityOptions = null)
    {
        return TriangulatePolygon(polygon, options, qualityOptions, pool: null);
    }

    /// <summary>
    /// As the public overload, but building the mesh from the triangles in <paramref name="pool"/>, which ends
    /// the life of any mesh built from it before. A large mesh is several objects per triangle, and having the
    /// garbage collector trace them all afresh costs more than triangulating does.
    /// </summary>
    internal static IMesh TriangulatePolygon(
        Polygon polygon,
        ConstraintOptions options,
        QualityOptions? qualityOptions,
        TriangleNet.TrianglePool? pool)
    {
        GenericMesher mesher = pool == null
            ? new GenericMesher()
            : new GenericMesher(new TriangleNet.Configuration(
                () => TriangleNet.RobustPredicates.Default, () => pool.Restart()));

        // Null quality is the vendor's "no refinement" sentinel; TriangleNet's signature predates
        // nullable annotations, so the argument is forgiven rather than defaulted.
        lock (TriangulateLock)
            return mesher.Triangulate(polygon, options, qualityOptions!);
    }

    /// <summary>
    /// Triangulate vertices + segments with automatic fallback:
    /// 1. Conforming CDT + quality
    /// 2. Non-conforming CDT + quality
    /// 3. Conforming CDT, no quality
    /// 4. Non-conforming CDT, no quality
    /// 5. Plain Delaunay (drops segments)
    /// </summary>
    public static TriangulationOutcome Triangulate(
        List<double> xyList, int vertexCount,
        List<(int a, int b)> segments,
        double maxArea, double minAngle,
        bool convex = true,
        int segmentSplitting = 0)
    {
        return Triangulate(xyList, vertexCount, segments, maxArea, minAngle, convex, segmentSplitting, ownMesher: null);
    }

    /// <summary>
    /// A mesher one thread may use while others triangulate, through the <c>ownMesher</c> overload. Triangle.NET's
    /// default predicates are one shared object with scratch buffers, which is what the lock here protects;
    /// this one carries its own. Never share it between threads.
    /// </summary>
    /// <remarks>
    /// It also reuses one triangle pool: a pool reserves 16 KB, which for a face cut into three triangles is
    /// nearly all the work, and enough garbage to make parallel workers slower than one. A mesh it returns is
    /// therefore valid only until its next triangulation - extract the arrays first.
    /// </remarks>
    internal static GenericMesher CreateOwnMesher()
    {
        var predicates = new TriangleNet.RobustPredicates();
        var pool = new TriangleNet.TrianglePool();
        return new GenericMesher(new TriangleNet.Configuration(() => predicates, () => pool.Restart()));
    }

    /// <summary>
    /// As the public overload, but with <paramref name="ownMesher"/> (see <see cref="CreateOwnMesher"/>) it
    /// takes no lock, so many small triangulations can run side by side. The result is the same either way.
    /// </summary>
    internal static TriangulationOutcome Triangulate(
        List<double> xyList, int vertexCount,
        List<(int a, int b)> segments,
        double maxArea, double minAngle,
        bool convex,
        int segmentSplitting,
        GenericMesher? ownMesher)
    {
        bool hasSegs = segments.Count > 0;
        bool hasQuality = maxArea > 0 || minAngle > 0;
        GenericMesher mesher = ownMesher ?? new GenericMesher();
        var failureDetails = new List<string>(5);

        // A breakline ending on another leaves a vertex on the other's segment. Split the containing
        // segment at that existing vertex before handing the constraints to Triangle.NET. This changes
        // only the segment list; vertex IDs and the caller's input list remain untouched.
        if (hasSegs)
        {
            double[] xyCoords = xyList.Take(vertexCount * 2).ToArray();
            int[] segmentArray = new int[segments.Count * 2];
            for (int i = 0; i < segments.Count; i++)
            {
                segmentArray[i * 2] = segments[i].a;
                segmentArray[i * 2 + 1] = segments[i].b;
            }

            segmentArray = BreaklineTJunctions.SplitAtVertices(
                xyCoords, segmentArray, TJunctionTolerance(xyCoords), out _);

            segments = new List<(int a, int b)>(segmentArray.Length / 2);
            for (int i = 0; i < segmentArray.Length; i += 2)
                segments.Add((segmentArray[i], segmentArray[i + 1]));
        }

        // Fewer than three vertices cannot form a triangle. Triangle.NET returns an empty mesh from
        // every constrained tier on such input and then throws a NullReferenceException inside the
        // plain-Delaunay fallback, so the caller sees "all attempts failed" plus an NRE instead of the
        // actual problem. Diagnose it up front.
        if (vertexCount < 3)
        {
            return new TriangulationOutcome
            {
                WarningMessage =
                    $"Triangulation needs at least 3 distinct vertices; got {vertexCount}."
            };
        }

        Polygon BuildPolygon(bool includeSegs)
        {
            var polygon = new Polygon(vertexCount);
            var verts = new Vertex[vertexCount];
            for (int i = 0; i < vertexCount; i++)
            {
                var v = new Vertex(xyList[i * 2], xyList[i * 2 + 1]) { ID = i };
                verts[i] = v;
                polygon.Add(v);
            }
            if (includeSegs)
            {
                foreach (var (a, b) in segments)
                {
                    if (a >= 0 && a < vertexCount && b >= 0 && b < vertexCount)
                        polygon.Add(new Segment(verts[a], verts[b], 1), false);
                }
            }
            return polygon;
        }

        static string FormatFailure(string attemptName, Exception? ex, string? detail = null)
        {
            if (!string.IsNullOrWhiteSpace(detail))
                return $"{attemptName}: {detail}";

            if (ex == null)
                return $"{attemptName}: failed.";

            return $"{attemptName}: {ex.GetType().Name}: {ex.Message}";
        }

        var constrainedPolygon = BuildPolygon(includeSegs: true);
        Polygon? unconstrainedPolygon = hasSegs ? null : constrainedPolygon;

        QualityOptions? quality = null;
        if (hasQuality)
        {
            quality = new QualityOptions();
            if (maxArea > 0) quality.MaximumArea = maxArea;
            if (minAngle > 0) quality.MinimumAngle = minAngle;
            // Cap Steiner points to prevent runaway refinement.
            // Derive the cap from the expected output triangle count (bbox area / maxArea)
            // rather than input vertex count, since vertex count is uncorrelated with output size.
            // Without a cap, Triangle.NET can cascade indefinitely when quality options are active.
            int steinCap;
            if (maxArea > 0 && vertexCount > 0)
            {
                double minX = double.MaxValue, maxX = double.MinValue;
                double minY = double.MaxValue, maxY = double.MinValue;
                for (int i = 0; i < vertexCount; i++)
                {
                    double x = xyList[i * 2], y = xyList[i * 2 + 1];
                    if (x < minX) minX = x; if (x > maxX) maxX = x;
                    if (y < minY) minY = y; if (y > maxY) maxY = y;
                }
                double bboxArea = (maxX - minX) * (maxY - minY);
                // Allow 3× the expected triangle count as a safety margin.
                int expectedTriangles = (int)Math.Min(3.0 * bboxArea / maxArea, 2_000_000.0);
                steinCap = Math.Max(expectedTriangles, vertexCount * 4);
            }
            else
            {
                // minAngle-only quality: bound loosely by vertex count
                steinCap = vertexCount * 10;
            }
            quality.SteinerPoints = Math.Min(steinCap, 2_000_000);
        }

        IMesh? TryMesh(Polygon poly, bool conforming, QualityOptions? qualityOptions, string attemptName)
        {
            var opts = new ConstraintOptions
            {
                // ConformingDelaunay inserts Steiner points along segments to enforce the
                // Voronoi/Delaunay property — independently of the QualityOptions.SteinerPoints cap.
                // With tight parallel constraints (e.g. road edges near a retaining wall) this
                // cascades indefinitely.  Only enable it when quality refinement is also active so
                // the SteinerPoints cap actually governs the conforming pass too.
                ConformingDelaunay = conforming && hasSegs && hasQuality,
                Convex = convex,
                SegmentSplitting = segmentSplitting
            };
            try
            {
                IMesh mesh;
                if (ownMesher != null)
                {
                    mesh = mesher.Triangulate(poly, opts, qualityOptions!);
                }
                else
                {
                    lock (TriangulateLock)
                    {
                        mesh = mesher.Triangulate(poly, opts, qualityOptions!);
                    }
                }
                if (mesh.Triangles.Count > 0)
                    return mesh;

                failureDetails.Add(FormatFailure(attemptName, null, "produced 0 triangles"));
                return null;
            }
            catch (Exception ex)
            {
                failureDetails.Add(FormatFailure(attemptName, ex));
                return null;
            }
        }

        // Tier 1: Conforming CDT + quality
        var result = TryMesh(constrainedPolygon, true, quality, "Conforming CDT + quality");
        if (result != null)
        {
            return new TriangulationOutcome
            {
                Mesh = result
            };
        }

        // Tier 2: Non-conforming CDT + quality
        if (hasSegs)
        {
            result = TryMesh(constrainedPolygon, false, quality, "Non-conforming CDT + quality");
            if (result != null)
            {
                return new TriangulationOutcome
                {
                    Mesh = result,
                    WarningMessage = "Using non-conforming CDT for tightly spaced constraints.",
                    Flags = TriangulationWarningFlags.UsedNonConformingCdt
                };
            }
        }

        // Tier 3: Conforming CDT, no quality
        if (hasQuality)
        {
            result = TryMesh(constrainedPolygon, true, null, "Conforming CDT without quality");
            if (result != null)
            {
                return new TriangulationOutcome
                {
                    Mesh = result,
                    WarningMessage = "Quality constraints could not be applied.",
                    Flags = TriangulationWarningFlags.DroppedQualityConstraints
                };
            }
        }

        // Tier 4: Non-conforming CDT, no quality
        if (hasSegs)
        {
            result = TryMesh(constrainedPolygon, false, null, "Non-conforming CDT without quality");
            if (result != null)
            {
                return new TriangulationOutcome
                {
                    Mesh = result,
                    WarningMessage = "Using non-conforming CDT without quality constraints.",
                    Flags = TriangulationWarningFlags.UsedNonConformingCdt | TriangulationWarningFlags.DroppedQualityConstraints
                };
            }
        }

        // Tier 5: Plain Delaunay (drop segments)
        unconstrainedPolygon ??= BuildPolygon(includeSegs: false);
        result = TryMesh(unconstrainedPolygon, false, null, hasSegs ? "Plain Delaunay fallback" : "Delaunay");
        if (result != null)
        {
            TriangulationWarningFlags flags = TriangulationWarningFlags.None;
            if (hasSegs)
                flags |= TriangulationWarningFlags.DroppedSegments | TriangulationWarningFlags.UsedPlainDelaunayFallback;
            if (hasQuality)
                flags |= TriangulationWarningFlags.DroppedQualityConstraints;

            return new TriangulationOutcome
            {
                Mesh = result,
                WarningMessage = hasSegs
                    ? failureDetails.Count > 0
                        ? $"Constraints could not be enforced ({failureDetails[0]}). Using plain Delaunay."
                        : "Constraints could not be enforced. Using plain Delaunay."
                    : null,
                Flags = flags
            };
        }

        string? failureSummary = failureDetails.Count > 0
            ? string.Join(" | ", failureDetails)
            : null;
        return new TriangulationOutcome
        {
            WarningMessage = failureSummary == null
                ? "All triangulation attempts failed."
                : $"All triangulation attempts failed. {failureSummary}",
            FailureDetails = failureDetails
        };
    }

    /// <summary>
    /// Floating-point noise at the coordinates' magnitude, as single precision: what this re-triangulates is
    /// usually a stage's mesh, whose arrays are float-rounded by design (<c>RhinoGeometryConversions.BuildMesh</c>),
    /// beside constraints computed in double. A rail stationed along an existing line then sits up to a float's
    /// rounding off it, and at double-noise tolerance the two copies reached Triangle.NET as crossings: Remesh
    /// Rebuild spun on them for over 20 minutes (copied case 2026-10-26). Four float ulps; TinEngine, fed the
    /// user's double-precision curves, keeps double noise.
    /// </summary>
    private static double TJunctionTolerance(double[] xyCoords)
    {
        double magnitude = 1.0;
        foreach (double value in xyCoords)
            magnitude = Math.Max(magnitude, Math.Abs(value));
        return magnitude * (1.0 / (1 << 22));
    }
}
