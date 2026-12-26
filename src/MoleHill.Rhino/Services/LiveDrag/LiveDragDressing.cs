using System.Drawing;
using MoleHill.Core.Analysis;
using MoleHill.Core.Engine;
using MoleHill.Rhino.Model;
using Rhino;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

/// <summary>
/// What a drag frame wears over its bare mesh: the terrain's analysis colours, its contours, and its zones
/// moved with the ground. Everything read from the document is captured when the drag starts; the rest runs on
/// the frame's worker.
/// </summary>
internal sealed class LiveDragDressing
{
    private sealed record ContourStyle(ContourAnnotationDefinition Annotation, (Color Color, int Width) Minor, (Color Color, int Width) Major);

    private readonly List<ContourStyle> _contours = new();
    private readonly SculptAnalysisColorizer? _colorizer;
    private readonly double _tolerance;
    private readonly Mesh? _publishedTerrain;
    private readonly List<Mesh> _zoneMeshes;

    public LiveDragDressing(
        RhinoDoc doc, TerrainDefinition terrain, TerrainDisplayState published, Func<Guid, Mesh?> resolveReferenceTerrain)
    {
        _tolerance = Math.Max(doc.ModelAbsoluteTolerance, double.Epsilon);
        _publishedTerrain = published.TerrainMesh;
        _zoneMeshes = terrain.ShowZoneMeshes
            ? published.ZoneObjects.Where(FollowsGround).Select(zone => zone.Geometry).OfType<Mesh>().ToList()
            : new List<Mesh>();

        // The range on screen is held for the whole drag, so a colour means the same height or slope throughout.
        _colorizer = published.ActiveAnalysisRange is { } range
            ? SculptAnalysisColorizer.TryCreatePinned(doc, terrain, range, resolveReferenceTerrain)
            : null;

        LayerRoleTable roles = LayerRoleService.GetTable(doc, terrain);
        foreach (ContourAnnotationDefinition annotation in terrain.Annotations.OfType<ContourAnnotationDefinition>())
        {
            if (annotation.IsEnabled)
            {
                _contours.Add(new ContourStyle(
                    annotation,
                    SculptLiveContours.ResolveStyle(doc, terrain, roles, annotation, isMajor: false),
                    SculptLiveContours.ResolveStyle(doc, terrain, roles, annotation, isMajor: true)));
            }
        }
    }

    public IReadOnlySet<Guid> ContourAnnotationIds => _contours.Select(style => style.Annotation.Id).ToHashSet();

    /// <summary>Whether <see cref="Color"/> reads the ground before grading. Only cut/fill does.</summary>
    public bool NeedsBaseSurface => _colorizer?.MeasuresAgainstBase == true;

    public void Color(Mesh mesh, Mesh? baseMesh, ulong baseFingerprint) =>
        _colorizer?.ColorFrame(mesh, baseMesh, baseFingerprint);

    public List<(Color, int, List<Line>)> TraceContours(IndexedTriMesh data)
    {
        var drawn = new List<(Color, int, List<Line>)>();
        if (_contours.Count == 0)
            return drawn;

        double low = double.PositiveInfinity, high = double.NegativeInfinity;
        for (int i = 0; i < data.VertexCount; i++)
        {
            low = Math.Min(low, data.Vertices[(i * 3) + 2]);
            high = Math.Max(high, data.Vertices[(i * 3) + 2]);
        }

        foreach (ContourStyle style in _contours)
        {
            double interval = Math.Max(style.Annotation.Interval, _tolerance);
            List<double> levels = TerrainBuildService.BuildContourLevels(low, high, style.Annotation.StartZ, interval);
            if (levels.Count == 0)
                continue;

            double[] sorted = levels.Distinct().OrderBy(level => level).ToArray();
            bool[] isMajor = sorted
                .Select(level => TerrainBuildService.IsMajorContourLevel(level, style.Annotation, _tolerance)).ToArray();
            var minor = new List<Line>();
            var major = new List<Line>();
            foreach (ContourSegment s in IncrementalContourTracer.TraceAll(data, sorted))
                (isMajor[s.Level] ? major : minor).Add(new Line(s.Ax, s.Ay, s.Az, s.Bx, s.By, s.Bz));
            if (minor.Count > 0)
                drawn.Add((style.Minor.Color, style.Minor.Width, minor));
            if (major.Count > 0)
                drawn.Add((style.Major.Color, style.Major.Width, major));
        }

        return drawn;
    }

    /// <summary>
    /// The zone's surface and the formation under it, which moves with it. Layer solids are too heavy to move
    /// for every frame, so <see cref="TerrainDisplayState.DrawnZoneObjects"/> leaves them out of a drag instead.
    /// </summary>
    internal static bool FollowsGround(GeneratedRhinoObject zone) => zone.Role is LayerRole.Zones or LayerRole.ZoneFormation;

    /// <summary>Copies of the zone meshes the ground moved under. Zones clear of the change are left out.</summary>
    public Dictionary<Mesh, Mesh> FollowZones(IndexedTriMesh terrain, LiveDragBaselines baselines)
    {
        var moved = new Dictionary<Mesh, Mesh>(ReferenceEqualityComparer<Mesh>.Instance);
        if (_zoneMeshes.Count == 0 || _publishedTerrain == null)
            return moved;

        SurfaceHeightChange change = SurfaceHeightChange.Between(
            baselines.Of(_publishedTerrain),
            terrain,
            _tolerance);
        if (change.ChangedFaceCount == 0)
            return moved;

        foreach (Mesh zone in _zoneMeshes)
        {
            Point3d[] points = zone.Vertices.ToPoint3dArray();
            var offsets = new double[points.Length];
            Parallel.For(0, points.Length, i => offsets[i] = change.At(points[i].X, points[i].Y, points[i].Z));
            if (!offsets.Any(offset => offset != 0.0))
                continue;

            Mesh copy = zone.DuplicateMesh();
            for (int i = 0; i < points.Length; i++)
            {
                if (offsets[i] != 0.0)
                    copy.Vertices.SetVertex(i, points[i].X, points[i].Y, points[i].Z + offsets[i]);
            }

            copy.Normals.ComputeNormals();
            moved.Add(zone, copy);
        }

        return moved;
    }
}
