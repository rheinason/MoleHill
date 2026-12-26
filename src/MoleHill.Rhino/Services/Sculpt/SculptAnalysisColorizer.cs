using MoleHill.Core.Engine;
using MoleHill.Core.Analysis;
using MoleHill.Rhino.Model;
using Rhino;
using Rhino.Geometry;
using RhinoMesh = Rhino.Geometry.Mesh;

namespace MoleHill.Rhino.Services;

/// <summary>
/// Live analysis coloring for the sculpt session's working mesh: when the terrain shows a slope or
/// elevation preview, the working mesh carries vertex colors and every dab recolors just the
/// vertices it touched, so the analysis reads in real time while sculpting. Values come from data
/// the session already keeps fresh per dab (vertex normals via <see cref="SculptNormalPatcher"/>,
/// vertex Z), and the color range is pinned until an edit changes the colouring, so colors don't rescale mid-stroke.
/// Per-vertex coloring shades smoothly rather than the baked preview's crisp per-face look; the
/// canonical rebuild at session end restores the baked mesh. Cut/fill uses the same reference-mesh
/// projection as the baked preview, sampled at working-mesh vertices for responsive live feedback.
/// </summary>
internal sealed class SculptAnalysisColorizer
{
    private enum Mode { Slope, Elevation, CutFill }

    private readonly AnalysisDefinition _analysis;
    private readonly Mode _mode;
    private readonly SlopeAnalyzer.SlopeUnit _unit;
    private readonly SlopeAnalyzer.ColorStop[] _stops;
    private readonly AnalysisRange _range;
    private readonly IReadOnlyList<AnalysisColorMapper.Band>? _bands;

    private readonly AnalysisColorMapper.Mode _colorMode;
    private readonly byte _alpha;
    private RhinoMesh? _referenceMesh;
    private MeshHeightProjector? _referenceProjector;
    private ulong? _baseFingerprint;
    private bool _measuresAgainstBase;
    private readonly IReadOnlyList<Curve> _boundaries;
    private readonly double _tolerance;

    /// <summary>Cut/fill at every vertex as measured when this was created, NaN where there is no reference.
    /// Projecting a whole terrain is the slow part, so the first colouring reuses it; a dab outdates it.</summary>
    private double[]? _measuredCutFill;

    private SculptAnalysisColorizer(
        AnalysisDefinition analysis,
        Mode mode,
        SlopeAnalyzer.SlopeUnit unit,
        SlopeAnalyzer.ColorStop[] stops,
        AnalysisRange range,
        AnalysisColorMapper.Mode colorMode,
        double interval,
        byte alpha,
        RhinoMesh? referenceMesh = null,
        MeshHeightProjector? referenceProjector = null,
        IReadOnlyList<Curve>? boundaries = null,
        double tolerance = 1e-6,
        double[]? measuredCutFill = null)
    {
        _measuredCutFill = measuredCutFill;
        _analysis = analysis;
        _mode = mode;
        _unit = unit;
        _stops = stops;
        _range = range;
        _colorMode = colorMode;
        _bands = AnalysisColorMapper.ResolveBandsFor(range, colorMode, interval, stops);
        _alpha = alpha;
        _referenceMesh = referenceMesh;
        _referenceProjector = referenceProjector;
        _boundaries = boundaries ?? Array.Empty<Curve>();
        _tolerance = tolerance;
    }

    /// <summary>Null when the terrain has no live-colorable analysis preview (hidden outputs, no
    /// enabled slope/elevation/cut-fill analysis, or an unavailable cut/fill reference) — the session
    /// then shows the plain working mesh exactly as before.</summary>
    public static SculptAnalysisColorizer? TryCreate(
        RhinoDoc doc,
        TerrainDefinition terrain,
        RhinoMesh? baseTerrainMesh,
        double[] vertices,
        int[] faces,
        int faceCount,
        Func<Guid, RhinoMesh?>? resolveReferenceTerrainMesh = null)
    {
        if (!terrain.ShowAnalysisOutputs)
            return null;

        AnalysisDefinition? active = TerrainAnalysisPreviewBuilder.FindColoringAnalysis(terrain);
        byte alpha = System.Drawing.Color.FromArgb(terrain.TerrainColorArgb).A;

        switch (active)
        {
            case SlopeAnalysisDefinition slope:
            {
                var stops = slope.ResolveRamp().Stops.ToArray();
                AnalysisRange slopeRange = ResolveSlopeRange(vertices, faces, faceCount, slope);
                return new SculptAnalysisColorizer(
                    slope, Mode.Slope, slope.Unit, stops, slopeRange, slope.ColorMode, slope.ColorInterval, alpha);
            }

            case ElevationAnalysisDefinition elevation:
            {
                var stops = elevation.ResolveRamp().Stops.ToArray();
                AnalysisRange elevationRange = ResolveElevationRange(vertices, faces, faceCount, elevation);
                return new SculptAnalysisColorizer(
                    elevation, Mode.Elevation, default, stops, elevationRange, elevation.ColorMode, elevation.ColorInterval, alpha);
            }

            case CutFillAnalysisDefinition cutFill:
            {
                RhinoMesh? referenceMesh = TerrainAnalysisPreviewBuilder.ResolveReferenceMesh(doc, cutFill.Reference)
                    ?? (cutFill.ReferenceTerrainId is { } referenceId ? resolveReferenceTerrainMesh?.Invoke(referenceId) : null)
                    ?? baseTerrainMesh;
                if (referenceMesh == null)
                    return null;

                MeshHeightProjector? projector = TerrainAnalysisPreviewBuilder.CreateReferenceProjector(referenceMesh);
                var boundaries = RhinoSourceResolver.ResolveCurves(doc, cutFill.Boundary);
                double tolerance = doc.ModelAbsoluteTolerance;
                double[] measured = MeasureCutFill(referenceMesh, projector, boundaries, vertices, tolerance);
                AnalysisRange cutFillRange = ResolveCutFillRange(measured, cutFill);

                return new SculptAnalysisColorizer(
                    cutFill,
                    Mode.CutFill,
                    default,
                    cutFill.ResolveRamp().Stops.ToArray(),
                    cutFillRange,
                    cutFill.ColorMode,
                    cutFill.ColorInterval,
                    alpha,
                    referenceMesh,
                    projector,
                    boundaries,
                    tolerance,
                    measured);
            }

            // Aspect deliberately has no live sculpt colouring: its colours are per-face directions, and a
            // stroke changes the direction of every face it touches, so there is nothing to pin the way a
            // range is pinned here. An active aspect card means the sculpt stage draws in the terrain's own
            // colour, which is the same thing that happens with no analysis at all.
            default:
                return null;
        }
    }

    /// <summary>
    /// For the frames of a drag: colours whole meshes against a range already on screen, without measuring a
    /// terrain first. Null when the active analysis has no live colouring, or when a cut/fill boundary would
    /// have to be tested at every vertex of every frame.
    /// </summary>
    public static SculptAnalysisColorizer? TryCreatePinned(
        RhinoDoc doc,
        TerrainDefinition terrain,
        AnalysisRange range,
        Func<Guid, RhinoMesh?> resolveReferenceTerrainMesh)
    {
        if (!terrain.ShowAnalysisOutputs)
            return null;

        byte alpha = System.Drawing.Color.FromArgb(terrain.TerrainColorArgb).A;
        switch (TerrainAnalysisPreviewBuilder.FindColoringAnalysis(terrain))
        {
            case SlopeAnalysisDefinition slope:
                return new SculptAnalysisColorizer(
                    slope, Mode.Slope, slope.Unit, slope.ResolveRamp().Stops.ToArray(), range, slope.ColorMode, slope.ColorInterval, alpha);

            case ElevationAnalysisDefinition elevation:
                return new SculptAnalysisColorizer(
                    elevation, Mode.Elevation, default, elevation.ResolveRamp().Stops.ToArray(), range,
                    elevation.ColorMode, elevation.ColorInterval, alpha);

            case CutFillAnalysisDefinition cutFill when !cutFill.Boundary.HasReferences:
            {
                RhinoMesh? reference = TerrainAnalysisPreviewBuilder.ResolveReferenceMesh(doc, cutFill.Reference)
                    ?? (cutFill.ReferenceTerrainId is { } referenceId ? resolveReferenceTerrainMesh(referenceId) : null);
                return new SculptAnalysisColorizer(
                    cutFill, Mode.CutFill, default, cutFill.ResolveRamp().Stops.ToArray(), range,
                    cutFill.ColorMode, cutFill.ColorInterval, alpha, reference,
                    reference == null ? null : TerrainAnalysisPreviewBuilder.CreateReferenceProjector(reference),
                    tolerance: doc.ModelAbsoluteTolerance)
                {
                    _measuresAgainstBase = reference == null
                };
            }

            default:
                return null;
        }
    }

    /// <summary>These colours compare the terrain with its own ground before grading (cut/fill with no
    /// reference picked), so <see cref="ColorFrame"/> needs that surface.</summary>
    public bool MeasuresAgainstBase => _measuresAgainstBase;

    /// <summary>
    /// Colours one drag frame. Cut/fill with no reference of its own measures against the terrain's base
    /// surface, which a dragged survey object moves too, so it follows <paramref name="baseFingerprint"/>.
    /// </summary>
    public void ColorFrame(RhinoMesh mesh, RhinoMesh? baseMesh, ulong baseFingerprint)
    {
        if (_mode == Mode.CutFill)
        {
            if (_measuresAgainstBase && _baseFingerprint != baseFingerprint)
            {
                _referenceMesh = baseMesh;
                _referenceProjector = baseMesh == null ? null : TerrainAnalysisPreviewBuilder.CreateReferenceProjector(baseMesh);
                _baseFingerprint = baseFingerprint;
            }

            if (_referenceMesh == null)
                return;

            Point3d[] points = mesh.Vertices.ToPoint3dArray();
            var vertices = new double[points.Length * 3];
            for (int i = 0; i < points.Length; i++)
                (vertices[i * 3], vertices[(i * 3) + 1], vertices[(i * 3) + 2]) = (points[i].X, points[i].Y, points[i].Z);
            _measuredCutFill = MeasureCutFill(_referenceMesh, _referenceProjector, _boundaries, vertices, _tolerance);
        }

        ColorAll(mesh);
    }

    /// <summary>What the legend and the card say about these colours: the pinned range, and how the ground is
    /// distributed over it (per face as the preview counts it; per vertex for cut/fill, like its range).</summary>
    public SculptColoring Describe(double[] vertices, int[] faces, int faceCount)
    {
        double[] values;
        double[] weights = Array.Empty<double>();
        if (_mode == Mode.Slope)
        {
            values = SlopeAnalyzer.Analyze(
                new IndexedTriMesh(vertices, vertices.Length / 3, faces, faceCount),
                _unit, autoRange: false, _range.Low, _range.High).Slopes;
        }
        else if (_mode == Mode.Elevation)
        {
            (values, weights) = MeasureElevations(vertices, faces, faceCount);
        }
        else
        {
            values = _measuredCutFill ?? MeasureCutFill(_referenceMesh!, _referenceProjector, _boundaries, vertices, _tolerance);
        }

        double[]? distribution = TerrainAnalysisPreviewBuilder.BuildRangeDistribution(
            values, weights, mask: null, _range, TerrainAnalysisPreviewBuilder.HistogramBars);
        return new SculptColoring(_analysis.Id, _analysis.Label, _range, distribution);
    }

    /// <summary>Colors every vertex — call once at bind and again whenever DynTopo rebuilds the
    /// working mesh (the colorizer holds no per-topology state, only the pinned range).</summary>
    public void ColorAll(RhinoMesh mesh)
    {
        int count = mesh.Vertices.Count;
        var colors = new System.Drawing.Color[count];
        for (int i = 0; i < count; i++)
            colors[i] = _measuredCutFill != null ? ColorOfCutFill(_measuredCutFill[i]) : ColorAt(mesh, i);
        mesh.VertexColors.SetColors(colors);
    }

    /// <summary>Recolors a subset — the vertices whose normals the last dab refreshed.</summary>
    public void Recolor(RhinoMesh mesh, IReadOnlyList<int> vertices)
    {
        _measuredCutFill = null;
        foreach (int i in vertices)
            mesh.VertexColors.SetColor(i, ColorAt(mesh, i));
    }

    private System.Drawing.Color ColorAt(RhinoMesh mesh, int vertexIndex)
    {
        double value;
        if (_mode == Mode.Slope)
        {
            var normal = mesh.Normals[vertexIndex];
            double horizontal = Math.Sqrt((double)normal.X * normal.X + (double)normal.Y * normal.Y);
            double absNz = Math.Abs((double)normal.Z);
            double ratio = absNz < 1e-12 ? double.PositiveInfinity : horizontal / absNz;
            value = SlopeAnalyzer.ConvertRatioToUnit(ratio, _unit);
        }
        else if (_mode == Mode.Elevation)
        {
            value = mesh.Vertices[vertexIndex].Z;
        }
        else
        {
            Point3f vertex = mesh.Vertices[vertexIndex];
            var point = new Point3d(vertex.X, vertex.Y, vertex.Z);
            return ColorOfCutFill(
                TerrainAnalysisPreviewBuilder.IsInsideBoundaries(point, _boundaries, _tolerance) &&
                TerrainAnalysisPreviewBuilder.TryProjectReferencePoint(
                    _referenceMesh!, _referenceProjector, point, _tolerance, out Point3d referencePoint)
                    ? point.Z - referencePoint.Z
                    : double.NaN);
        }

        return ColorOf(value);
    }

    private System.Drawing.Color ColorOfCutFill(double value) =>
        double.IsNaN(value) ? System.Drawing.Color.FromArgb(_alpha, 130, 130, 130) : ColorOf(value);

    private System.Drawing.Color ColorOf(double value)
    {
        var mapped = AnalysisColorMapper.SampleResolved(value, _range, _colorMode, _bands, _stops);

        return System.Drawing.Color.FromArgb(_alpha, mapped.R, mapped.G, mapped.B);
    }

    /// <summary>
    /// The slope range to pin for this session, resolved exactly as
    /// <see cref="TerrainAnalysisPreviewBuilder"/> resolves it so the live colours match the baked
    /// preview the session replaces.
    /// </summary>
    private static AnalysisRange ResolveSlopeRange(
        double[] vertices,
        int[] faces,
        int faceCount,
        SlopeAnalysisDefinition slope)
    {
        if (!slope.AutoColorRange)
            return AnalysisRange.FromRequested(slope.RangeLow, slope.RangeHigh, RangeShape.FromZero);

        var summary = SlopeAnalyzer.Summarize(new IndexedTriMesh(vertices, vertices.Length / 3, faces, faceCount), slope.Unit, autoRange: true);
        return summary.Range;
    }

    internal static AnalysisRange ResolveElevationRange(
        double[] vertices,
        int[] faces,
        int faceCount,
        ElevationAnalysisDefinition elevation)
    {
        if (!elevation.AutoColorRange)
            return AnalysisRange.FromRequested(elevation.RangeLow, elevation.RangeHigh, RangeShape.MinMax);

        (double[] values, double[] areas) = MeasureElevations(vertices, faces, faceCount);
        return AnalysisRange.Resolve(
            values, areas, auto: true, elevation.RangeLow, elevation.RangeHigh, RangeShape.MinMax);
    }

    private static (double[] Values, double[] PlanAreas) MeasureElevations(double[] vertices, int[] faces, int faceCount)
    {
        var values = new double[faceCount];
        var areas = new double[faceCount];
        for (int f = 0; f < faceCount; f++)
        {
            int i0 = faces[f * 3];
            int i1 = faces[f * 3 + 1];
            int i2 = faces[f * 3 + 2];
            values[f] = (vertices[i0 * 3 + 2] + vertices[i1 * 3 + 2] + vertices[i2 * 3 + 2]) / 3.0;

            // Plan (XY-projected) area, as TerrainAnalysisPreviewBuilder.MeasureFace weights it: with 3D
            // area the sculpt session's auto-range disagreed with the preview's, so colours jumped when a
            // session started and ended.
            double e1x = vertices[i1 * 3] - vertices[i0 * 3];
            double e1y = vertices[i1 * 3 + 1] - vertices[i0 * 3 + 1];
            double e2x = vertices[i2 * 3] - vertices[i0 * 3];
            double e2y = vertices[i2 * 3 + 1] - vertices[i0 * 3 + 1];
            double nz = (e1x * e2y) - (e1y * e2x);
            areas[f] = Math.Abs(nz) * 0.5;
        }

        return (values, areas);
    }

    private static AnalysisRange ResolveCutFillRange(double[] measured, CutFillAnalysisDefinition analysis)
    {
        double[] values = Array.FindAll(measured, double.IsFinite);
        return values.Length == 0
            ? AnalysisRange.FromRequested(analysis.RangeLow, analysis.RangeHigh, RangeShape.SymmetricAboutZero)
            : AnalysisRange.Resolve(
                values,
                ReadOnlySpan<double>.Empty,
                analysis.AutoColorRange,
                analysis.RangeLow,
                analysis.RangeHigh,
                RangeShape.SymmetricAboutZero);
    }

    /// <summary>Height above the reference at every vertex, NaN where there is none. The projector only reads,
    /// so it runs in parallel; everything that calls into Rhino geometry stays on this thread.</summary>
    private static double[] MeasureCutFill(
        RhinoMesh referenceMesh,
        MeshHeightProjector? projector,
        IReadOnlyList<Curve> boundaries,
        double[] vertices,
        double tolerance)
    {
        int count = vertices.Length / 3;
        var values = new double[count];
        Array.Fill(values, double.NaN);
        var needsRhino = new bool[count];
        Parallel.For(0, count, i =>
        {
            double z = vertices[i * 3 + 2];
            MeshHeightProjector.ProjectionStatus status = MeshHeightProjector.ProjectionStatus.RequiresFallback;
            if (projector != null &&
                projector.TryProjectZ(vertices[i * 3], vertices[i * 3 + 1], z, tolerance, out double referenceZ, out status))
                values[i] = z - referenceZ;
            else
                needsRhino[i] = status == MeshHeightProjector.ProjectionStatus.RequiresFallback;
        });

        for (int i = 0; i < count; i++)
        {
            if (boundaries.Count == 0 && !needsRhino[i])
                continue;

            var point = new Point3d(vertices[i * 3], vertices[i * 3 + 1], vertices[i * 3 + 2]);
            if (!TerrainAnalysisPreviewBuilder.IsInsideBoundaries(point, boundaries, tolerance))
                values[i] = double.NaN;
            else if (needsRhino[i] && TerrainAnalysisPreviewBuilder.TryProjectReferencePoint(
                         referenceMesh, projector, point, tolerance, out Point3d referencePoint))
                values[i] = point.Z - referencePoint.Z;
        }

        return values;
    }
}
