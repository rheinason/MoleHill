using System.Runtime.CompilerServices;
using MoleHill.Core.Analysis;
using MoleHill.Core.Engine;
using MoleHill.Shared;
using Rhino.Geometry;
using RhinoMesh = Rhino.Geometry.Mesh;

namespace MoleHill.Rhino.Services;

internal readonly record struct TerrainSectionVertex(double Station, Point3d World);

internal sealed class TerrainSectionSegment
{
    public TerrainSectionSegment(IReadOnlyList<TerrainSectionVertex> vertices)
    {
        Vertices = vertices;
    }

    public IReadOnlyList<TerrainSectionVertex> Vertices { get; }

    public double StartStation => Vertices.Count > 0 ? Vertices[0].Station : 0.0;

    public double EndStation => Vertices.Count > 0 ? Vertices[Vertices.Count - 1].Station : 0.0;
}

internal sealed class TerrainSectionResult
{
    public TerrainSectionResult(
        IReadOnlyList<TerrainSectionSegment> segments,
        double totalStationLength,
        double minimumElevation,
        double maximumElevation)
    {
        Segments = segments;
        TotalStationLength = totalStationLength;
        MinimumElevation = minimumElevation;
        MaximumElevation = maximumElevation;
    }

    public IReadOnlyList<TerrainSectionSegment> Segments { get; }

    public double TotalStationLength { get; }

    public double MinimumElevation { get; }

    public double MaximumElevation { get; }

    public bool IsEmpty => Segments.Count == 0;

    public static TerrainSectionResult Empty { get; } =
        new(Array.Empty<TerrainSectionSegment>(), 0.0, 0.0, 0.0);
}

internal static class TerrainSectionSlicer
{
    /// <summary>
    /// One plan index per mesh, shared by every section, station and build that cuts it. Meshes handed to
    /// the section builders are not modified once built (the extracted-array cache relies on the same), so
    /// keying by instance is safe, and the entry dies with the mesh.
    /// </summary>
    private static readonly ConditionalWeakTable<RhinoMesh, MeshSectionIndex?> Indexes = new();

    internal static MeshSectionIndex? GetIndex(RhinoMesh mesh) =>
        Indexes.GetValue(mesh, static m =>
            RhinoGeometryConversions.TryExtractMesh(m, out IndexedTriMesh extracted, out _)
                ? new MeshSectionIndex(extracted, weldCoincidentVertices: false)
                : null);

    public static TerrainSectionResult SliceAlongPolyline(
        RhinoMesh mesh,
        IReadOnlyList<Point3d> cutPolylineVertices,
        double tolerance)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(cutPolylineVertices);
        if (cutPolylineVertices.Count < 2)
            return TerrainSectionResult.Empty;

        MeshSectionIndex? index = GetIndex(mesh);
        if (index == null)
            return TerrainSectionResult.Empty;

        double clampTol = Math.Max(Math.Abs(tolerance), double.Epsilon);
        var perSegmentIntersections = new List<Polyline[]?>(cutPolylineVertices.Count - 1);
        for (int i = 1; i < cutPolylineVertices.Count; i++)
        {
            Point3d a = cutPolylineVertices[i - 1];
            Point3d b = cutPolylineVertices[i];
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            if (Math.Sqrt((dx * dx) + (dy * dy)) <= clampTol)
            {
                perSegmentIntersections.Add(null);
                continue;
            }

            List<double[]> chains = index.SliceSegment(a.X, a.Y, b.X, b.Y, clampTol);
            var polylines = new Polyline[chains.Count];
            for (int c = 0; c < chains.Count; c++)
            {
                double[] chain = chains[c];
                var polyline = new Polyline(chain.Length / 3);
                for (int k = 0; k < chain.Length; k += 3)
                    polyline.Add(chain[k], chain[k + 1], chain[k + 2]);
                polylines[c] = polyline;
            }

            perSegmentIntersections.Add(polylines);
        }

        return SliceFromPolylineIntersections(cutPolylineVertices, perSegmentIntersections, tolerance);
    }

    internal static TerrainSectionResult SliceFromPolylineIntersections(
        IReadOnlyList<Point3d> cutPolylineVertices,
        IReadOnlyList<Polyline[]?> perSegmentIntersections,
        double tolerance)
    {
        ArgumentNullException.ThrowIfNull(cutPolylineVertices);
        ArgumentNullException.ThrowIfNull(perSegmentIntersections);
        if (cutPolylineVertices.Count < 2)
            return TerrainSectionResult.Empty;

        double clampTol = Math.Max(Math.Abs(tolerance), double.Epsilon);
        var rawSegments = new List<TerrainSectionSegment>();
        double cumulativeLength = 0.0;
        double minZ = double.PositiveInfinity;
        double maxZ = double.NegativeInfinity;

        int segmentIndex = 0;
        for (int i = 1; i < cutPolylineVertices.Count; i++, segmentIndex++)
        {
            Point3d a = cutPolylineVertices[i - 1];
            Point3d b = cutPolylineVertices[i];
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double segmentLength = Math.Sqrt((dx * dx) + (dy * dy));
            if (segmentLength <= clampTol)
                continue;

            var direction = new Vector3d(dx / segmentLength, dy / segmentLength, 0.0);
            var origin = new Point3d(a.X, a.Y, 0.0);

            Polyline[]? polylines = segmentIndex < perSegmentIntersections.Count
                ? perSegmentIntersections[segmentIndex]
                : null;

            if (polylines is { Length: > 0 })
            {
                AppendClippedSegments(
                    polylines,
                    origin,
                    direction,
                    segmentLength,
                    cumulativeLength,
                    clampTol,
                    rawSegments,
                    ref minZ,
                    ref maxZ);
            }

            cumulativeLength += segmentLength;
        }

        var stitched = StitchAdjacentSegments(rawSegments, clampTol);
        if (double.IsPositiveInfinity(minZ))
        {
            minZ = 0.0;
            maxZ = 0.0;
        }

        return new TerrainSectionResult(stitched, cumulativeLength, minZ, maxZ);
    }

    public static TerrainSectionResult SampleAlongCurve(
        RhinoMesh mesh,
        Curve curve,
        double sampleSpacing,
        double tolerance)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(curve);

        double clampTol = Math.Max(Math.Abs(tolerance), double.Epsilon);
        double spacing = Math.Max(sampleSpacing, clampTol * 10.0);

        MeshSectionIndex? index = GetIndex(mesh);
        if (index == null)
            return TerrainSectionResult.Empty;

        var parameters = new List<double> { curve.Domain.T0 };
        if (curve.DivideByLength(spacing, true) is { Length: > 0 } divisions)
            parameters.AddRange(divisions);
        if (Math.Abs(parameters[parameters.Count - 1] - curve.Domain.T1) > double.Epsilon)
            parameters.Add(curve.Domain.T1);

        var resultSegments = new List<TerrainSectionSegment>();
        var current = new List<TerrainSectionVertex>();
        var crossings = new List<(double Station, double Z)>();
        double totalLength = 0.0;
        double minZ = double.PositiveInfinity;
        double maxZ = double.NegativeInfinity;
        Point3d previous = Point3d.Unset;

        void EndSegment()
        {
            if (current.Count > 1)
                resultSegments.Add(new TerrainSectionSegment(current.ToArray()));
            current = new List<TerrainSectionVertex>();
        }

        void Append(double station, double x, double y, double z)
        {
            // A courtyard between two points on the terrain is a gap, not a bridge.
            if (current.Count > 0)
            {
                Point3d last = current[^1].World;
                if (!index.TryGetTopZ((last.X + x) * 0.5, (last.Y + y) * 0.5, out _))
                    EndSegment();
            }

            minZ = Math.Min(minZ, z);
            maxZ = Math.Max(maxZ, z);
            current.Add(new TerrainSectionVertex(station, new Point3d(x, y, z)));
        }

        foreach (double parameter in parameters)
        {
            Point3d sample = curve.PointAt(parameter);
            if (previous.IsValid)
            {
                double dx = sample.X - previous.X;
                double dy = sample.Y - previous.Y;
                double length = Math.Sqrt((dx * dx) + (dy * dy));

                // The curve's ends are listed twice, and a vertical stretch adds no station.
                if (length <= clampTol * 1e-6)
                    continue;

                // The terrain is flat between mesh edges, so a point on every edge crossed makes the
                // profile exact however far apart the samples are: a sharp crest is never cut off.
                CollectEdgeCrossings(index, previous, sample, length, crossings);
                foreach ((double station, double crossingZ) in crossings)
                {
                    double x = previous.X + (dx * station / length);
                    double y = previous.Y + (dy * station / length);
                    // On the terrain's border, rounding can put the point just outside; the edge knows its height.
                    double z = index.TryGetTopZ(x, y, out double top) ? top : crossingZ;
                    Append(totalLength + station, x, y, z);
                }

                totalLength += length;
            }

            previous = sample;

            // The top surface, as a ray cast down from above the mesh would find it.
            if (index.TryGetTopZ(sample.X, sample.Y, out double topZ))
                Append(totalLength, sample.X, sample.Y, topZ);
            else
                EndSegment();
        }

        if (current.Count > 1)
            resultSegments.Add(new TerrainSectionSegment(current.ToArray()));

        if (double.IsPositiveInfinity(minZ))
        {
            minZ = 0.0;
            maxZ = 0.0;
        }

        return new TerrainSectionResult(resultSegments, totalLength, minZ, maxZ);
    }

    /// <summary>Where the plan line between two samples crosses mesh edges, in order, ends excluded.</summary>
    private static void CollectEdgeCrossings(
        MeshSectionIndex index, Point3d from, Point3d to, double length, List<(double Station, double Z)> crossings)
    {
        crossings.Clear();
        double separation = Math.Max(length * 1e-9, 1e-12);
        if (!(length > separation))
            return;

        double ux = (to.X - from.X) / length;
        double uy = (to.Y - from.Y) / length;
        foreach (double[] chain in index.SliceSegment(from.X, from.Y, to.X, to.Y, 0.0))
        {
            for (int i = 0; i < chain.Length; i += 3)
            {
                double station = ((chain[i] - from.X) * ux) + ((chain[i + 1] - from.Y) * uy);
                if (station > separation && station < length - separation)
                    crossings.Add((station, chain[i + 2]));
            }
        }

        crossings.Sort(static (a, b) => a.Station.CompareTo(b.Station));
        int kept = 0;
        for (int i = 0; i < crossings.Count; i++)
        {
            if (kept == 0 || crossings[i].Station - crossings[kept - 1].Station > separation)
                crossings[kept++] = crossings[i];
        }

        crossings.RemoveRange(kept, crossings.Count - kept);
    }

    private static void AppendClippedSegments(
        Polyline[] polylines,
        Point3d segmentOrigin,
        Vector3d direction,
        double segmentLength,
        double stationOffset,
        double tolerance,
        List<TerrainSectionSegment> output,
        ref double minZ,
        ref double maxZ)
    {
        foreach (Polyline poly in polylines)
        {
            if (poly == null || poly.Count < 2)
                continue;

            var current = new List<TerrainSectionVertex>();

            for (int i = 0; i < poly.Count - 1; i++)
            {
                Point3d a = poly[i];
                Point3d b = poly[i + 1];
                double ua = ((a.X - segmentOrigin.X) * direction.X) + ((a.Y - segmentOrigin.Y) * direction.Y);
                double ub = ((b.X - segmentOrigin.X) * direction.X) + ((b.Y - segmentOrigin.Y) * direction.Y);

                bool aIn = ua >= -tolerance && ua <= segmentLength + tolerance;
                bool bIn = ub >= -tolerance && ub <= segmentLength + tolerance;
                bool straddles = !aIn && !bIn && ((ua < -tolerance && ub > segmentLength + tolerance) ||
                                                  (ub < -tolerance && ua > segmentLength + tolerance));

                if (!aIn && !bIn && !straddles)
                {
                    FlushIfReady(output, ref current);
                    continue;
                }

                Point3d clippedA = a;
                Point3d clippedB = b;
                double uClippedA = ua;
                double uClippedB = ub;

                if (!aIn)
                {
                    double targetU = ua < 0 ? 0.0 : segmentLength;
                    double t = (targetU - ua) / (ub - ua);
                    clippedA = new Point3d(a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t), a.Z + ((b.Z - a.Z) * t));
                    uClippedA = targetU;
                }

                if (!bIn)
                {
                    double targetU = ub < 0 ? 0.0 : segmentLength;
                    double t = (targetU - ua) / (ub - ua);
                    clippedB = new Point3d(a.X + ((b.X - a.X) * t), a.Y + ((b.Y - a.Y) * t), a.Z + ((b.Z - a.Z) * t));
                    uClippedB = targetU;
                }

                double aStation = stationOffset + Math.Clamp(uClippedA, 0.0, segmentLength);
                double bStation = stationOffset + Math.Clamp(uClippedB, 0.0, segmentLength);

                if (current.Count == 0)
                {
                    current.Add(new TerrainSectionVertex(aStation, clippedA));
                }
                else
                {
                    var last = current[current.Count - 1];
                    double gap = last.World.DistanceTo(clippedA);
                    if (gap > tolerance)
                    {
                        FlushIfReady(output, ref current);
                        current.Add(new TerrainSectionVertex(aStation, clippedA));
                    }
                }

                current.Add(new TerrainSectionVertex(bStation, clippedB));

                if (clippedA.Z < minZ) minZ = clippedA.Z;
                if (clippedA.Z > maxZ) maxZ = clippedA.Z;
                if (clippedB.Z < minZ) minZ = clippedB.Z;
                if (clippedB.Z > maxZ) maxZ = clippedB.Z;

                if (!bIn)
                    FlushIfReady(output, ref current);
            }

            FlushIfReady(output, ref current);
        }
    }

    private static void FlushIfReady(List<TerrainSectionSegment> output, ref List<TerrainSectionVertex> buffer)
    {
        if (buffer.Count > 1)
            output.Add(new TerrainSectionSegment(buffer.ToArray()));
        buffer = new List<TerrainSectionVertex>();
    }

    private static IReadOnlyList<TerrainSectionSegment> StitchAdjacentSegments(
        List<TerrainSectionSegment> input,
        double tolerance)
    {
        if (input.Count <= 1)
            return input;

        input.Sort((x, y) => x.StartStation.CompareTo(y.StartStation));

        var result = new List<TerrainSectionSegment>();
        var current = new List<TerrainSectionVertex>(input[0].Vertices);

        for (int i = 1; i < input.Count; i++)
        {
            var next = input[i].Vertices;
            var lastCurrent = current[current.Count - 1];
            var firstNext = next[0];
            if (lastCurrent.World.DistanceTo(firstNext.World) <= tolerance)
            {
                for (int j = 1; j < next.Count; j++)
                    current.Add(next[j]);
            }
            else
            {
                if (current.Count > 1)
                    result.Add(new TerrainSectionSegment(current.ToArray()));
                current = new List<TerrainSectionVertex>(next);
            }
        }

        if (current.Count > 1)
            result.Add(new TerrainSectionSegment(current.ToArray()));

        return result;
    }
}
