using MoleHill.Core.Analysis;
using MoleHill.Core.Engine;
using MoleHill.Rhino.Model;
using MoleHill.Shared;
using Rhino;
using Rhino.Geometry;
using RhinoMesh = Rhino.Geometry.Mesh;

namespace MoleHill.Rhino.Services;

internal static class TerrainAnalysisPreviewBuilder
{
    private const int ParallelColorThreshold = 20_000;

    /// <summary>Bars in the card's histogram strip. Enough to show a distribution's shape at the width of
    /// a docked panel, and few enough that each bar is still more than a hairline.</summary>
    internal const int HistogramBars = 44;

    /// <summary>Faces with no comparable reference (outside the boundary, or over a hole in the reference
    /// mesh) are drawn in this neutral grey.</summary>
    private static readonly SlopeAnalyzer.ColorStop UnmappedColor = new(0.0, 130, 130, 130);

    /// <summary>The terrain mesh in the colours of its active analysis. Reads no document, so a build's worker
    /// can call it.</summary>
    public static TerrainColoring Color(
        TerrainDefinition terrain,
        RhinoMesh terrainMesh,
        RhinoMesh? baseMesh,
        DrainagePreviewCache drainage,
        TerrainColoringInputs inputs)
    {
        string key = TerrainColoring.KeyOf(terrain, inputs.NorthAzimuthDegrees, inputs.Tolerance);
        AnalysisDefinition? activeAnalysis = TerrainColoring.HasColors(terrain) ? FindColoringAnalysis(terrain) : null;
        if (activeAnalysis == null)
            return TerrainColoring.Plain(key, drainage);

        byte alpha = GetAlpha(terrain.TerrainColorArgb);
        AnalysisRange? range = null;
        double[]? distribution = null;
        RhinoMesh? previewMesh = activeAnalysis switch
        {
            SlopeAnalysisDefinition slope => BuildSlopePreviewMesh(terrainMesh, slope, alpha, out range, out distribution),
            AspectAnalysisDefinition aspect => BuildAspectPreviewMesh(inputs.NorthAzimuthDegrees, terrainMesh, aspect, alpha, out range, out distribution),
            ElevationAnalysisDefinition elevation => BuildElevationPreviewMesh(terrainMesh, elevation, alpha, out range, out distribution),
            CutFillAnalysisDefinition cutFill => BuildCutFillPreviewMesh(terrainMesh, baseMesh, cutFill, alpha, inputs, out range, out distribution),
            CatchmentAnalysisDefinition catchment => BuildCatchmentPreviewMesh(terrainMesh, drainage, catchment, alpha),
            PondingAnalysisDefinition ponding => BuildPondingPreviewMesh(terrainMesh, drainage, ponding, alpha, out range, out distribution),
            GradientComplianceAnalysisDefinition compliance => BuildGradientCompliancePreviewMesh(inputs, terrainMesh, compliance, alpha),
            CurvatureAnalysisDefinition curvature => BuildCurvaturePreviewMesh(terrainMesh, drainage, curvature, alpha, out range, out distribution),
            _ => null
        };

        // The legend reads the range back, so it always describes the mesh on screen: colour edits recolour
        // without a rebuild, and the last build's summary would otherwise be stale.
        return new TerrainColoring(
            key, previewMesh, activeAnalysis.Id, activeAnalysis.Label, range, distribution, drainage);
    }

    /// <summary>The range an analysis maps across its palette, resolved the same way the preview mesh
    /// resolves it. Used by the panel to label the legend without forcing a rebuild.</summary>
    public static RangeShape GetRangeShape(AnalysisDefinition analysis) => analysis switch
    {
        SlopeAnalysisDefinition => RangeShape.FromZero,
        AspectAnalysisDefinition => RangeShape.Cyclic,
        CutFillAnalysisDefinition => RangeShape.SymmetricAboutZero,
        CurvatureAnalysisDefinition => RangeShape.SymmetricAboutZero,
        PondingAnalysisDefinition => RangeShape.FromZero,
        _ => RangeShape.MinMax
    };

    private static RhinoMesh? BuildSlopePreviewMesh(
        RhinoMesh mesh,
        SlopeAnalysisDefinition analysis,
        byte alpha,
        out AnalysisRange? range,
        out double[]? distribution)
    {
        range = null;
        distribution = null;
        if (!RhinoGeometryConversions.TryExtractMesh(mesh, out IndexedTriMesh extracted, out _))
            return null;

        (double[] vertices, _, int[] faces, int faceCount) = extracted;
        var palette = analysis.ResolveRamp();
        var slope = SlopeAnalyzer.Analyze(extracted, analysis.Unit, analysis.AutoColorRange, analysis.RangeLow, analysis.RangeHigh, palette.Stops, analysis.ColorMode, analysis.ColorInterval);

        range = slope.Range;
        distribution = BuildDistribution(slope.Slopes, ReadOnlySpan<double>.Empty, slope.Range);
        return BuildFaceColorMesh(vertices, faces, faceCount, slope.FaceColors, alpha);
    }

    /// <summary>
    /// Aspect colours the terrain by the compass direction each face drains towards.
    ///
    /// Unlike the slope and elevation builders beside it, this pairs the extracted arrays with the counts
    /// the SAME extraction returned. <c>TryExtractMeshData</c> normalizes a copy of the mesh, so its arrays
    /// routinely describe fewer vertices and faces than <c>mesh.Faces.Count</c> reports, and pairing the two
    /// reads off the end of the array on a worker thread. See CLAUDE.md — the neighbours here still pair the
    /// old way and are not a template.
    /// </summary>
    private static RhinoMesh? BuildAspectPreviewMesh(
        double northAzimuthDegrees,
        RhinoMesh mesh,
        AspectAnalysisDefinition analysis,
        byte alpha,
        out AnalysisRange? range,
        out double[]? distribution)
    {
        range = null;
        distribution = null;
        if (!RhinoGeometryConversions.TryExtractMesh(mesh, out IndexedTriMesh extracted, out _))
            return null;

        (double[] vertices, _, int[] faces, int faceCount) = extracted;
        var aspect = AspectAnalyzer.Analyze(extracted, northAzimuthDegrees, SlopeAnalyzer.ConvertUnitToRatio(analysis.FlatSlopeThresholdDegrees, SlopeAnalyzer.SlopeUnit.Degrees), analysis.ResolveRamp().Stops, analysis.ColorMode, analysis.ColorInterval, UnmappedColor);

        range = aspect.Range;

        // Flat faces carry NaN, which the histogram ignores outright, so the rose shows the directions that
        // exist rather than a spike at north for every level face.
        distribution = BuildDistribution(aspect.Bearings, aspect.PlanAreas, aspect.Range);
        return BuildFaceColorMesh(vertices, faces, faceCount, aspect.FaceColors, alpha);
    }

    /// <summary>
    /// Catchments colour the terrain by which outlet each face drains to.
    /// </summary>
    /// <remarks>
    /// It writes no range and no distribution, and that is correct rather than unfinished: both describe
    /// where a value sits on a continuum, and a catchment index is a name, not a magnitude. The card
    /// draws no ramp and no histogram, because there is nothing for either to be about. Colours come from
    /// <see cref="CategoricalPalette"/>, whose job is that two adjacent catchments never look alike.
    /// </remarks>
    private static RhinoMesh? BuildCatchmentPreviewMesh(
        RhinoMesh mesh,
        DrainagePreviewCache cache,
        CatchmentAnalysisDefinition analysis,
        byte alpha)
    {
        double flatSlopeRatio = SlopeAnalyzer.ConvertUnitToRatio(
            analysis.FlatSlopeThresholdDegrees, SlopeAnalyzer.SlopeUnit.Degrees);
        double mergeShare = Math.Clamp(analysis.MinimumBasinAreaPercent, 0.0, 100.0) / 100.0;

        // Catchment colours are categorical and carry no palette setting, so the whole coloured result is
        // what the solve determines; only the alpha is applied per refresh.
        CatchmentPreviewSolve? solved = cache.GetOrCompute(
            mesh,
            new DrainagePreviewKey("catchments", flatSlopeRatio, mergeShare, 0.0),
            () => SolveCatchmentPreview(mesh, flatSlopeRatio, mergeShare));
        if (!solved.IsValid)
            return null;

        return BuildFaceColorMesh(solved.Vertices, solved.Faces, solved.FaceCount, solved.Colors, alpha);
    }

    private static CatchmentPreviewSolve SolveCatchmentPreview(RhinoMesh mesh, double flatSlopeRatio, double mergeShare)
    {
        if (!RhinoGeometryConversions.TryExtractMeshData(
                mesh, out var vertices, out int vertexCount, out var faces, out int faceCount, out _))
            return CatchmentPreviewSolve.Invalid;

        BasinGraph graph = DrainageBasinAnalyzer.Analyze(
            vertices,
            vertexCount,
            faces,
            faceCount,
            new DrainageBasinAnalyzer.Options
            {
                FlatSlopeRatio = flatSlopeRatio,
                MinimumBasinAreaShare = mergeShare
            });

        return new CatchmentPreviewSolve(vertices, faces, faceCount, TerrainBuildService.BuildCatchmentFaceColors(graph));
    }

    private sealed record CatchmentPreviewSolve(double[] Vertices, int[] Faces, int FaceCount, byte[] Colors)
    {
        public static readonly CatchmentPreviewSolve Invalid = new(Array.Empty<double>(), Array.Empty<int>(), 0, Array.Empty<byte>());

        public bool IsValid => FaceCount > 0;
    }

    /// <summary>
    /// Ponding colours the terrain by how deep the water stands.
    /// </summary>
    /// <remarks>
    /// Ramped, where the catchment map beside it is categorical — and the difference is the point. Ponded
    /// depth is a measurement on a continuum, so near values ought to read as near colours and a legend
    /// naming the ends means something.
    ///
    /// Dry ground is *masked*, not mapped to zero. Mapping it would paint every draining face at the
    /// ramp's low end, which is a colour, and the reader would have to know that this particular colour
    /// means "no water" rather than "a little water" — on the one analysis whose whole job is to make a
    /// problem obvious. Masked ground draws neutral grey and is excluded from the range fit and the
    /// histogram, so the ramp is fitted to the water rather than to the site.
    /// </remarks>
    private static RhinoMesh? BuildPondingPreviewMesh(
        RhinoMesh mesh,
        DrainagePreviewCache cache,
        PondingAnalysisDefinition analysis,
        byte alpha,
        out AnalysisRange? range,
        out double[]? distribution)
    {
        range = null;
        distribution = null;
        double flatSlopeRatio = SlopeAnalyzer.ConvertUnitToRatio(
            analysis.FlatSlopeThresholdDegrees, SlopeAnalyzer.SlopeUnit.Degrees);
        double minimumDepth = Math.Max(0.0, analysis.MinimumDepth);

        // Depths are a property of the water, not of how it is drawn, so they are what gets cached. The
        // range fit, histogram and colouring below read the palette settings and run on every refresh.
        PondingPreviewSolve? solved = cache.GetOrCompute(
            mesh,
            new DrainagePreviewKey("ponding", flatSlopeRatio, 0.0, minimumDepth),
            () => SolvePondingPreview(mesh, flatSlopeRatio, minimumDepth));
        if (!solved.IsValid)
            return null;

        double[] vertices = solved.Vertices;
        int[] faces = solved.Faces;
        int faceCount = solved.FaceCount;
        double[] depths = solved.Depths;
        double[] areas = solved.Areas;
        bool[] wet = solved.Wet;

        AnalysisRange resolved = ResolveMaskedRange(
            depths, areas, wet, analysis.AutoColorRange, analysis.RangeLow, analysis.RangeHigh,
            RangeShape.FromZero);
        range = resolved;
        distribution = BuildMaskedDistribution(depths, areas, wet, resolved);

        var palette = analysis.ResolveRamp().Stops;
        var bands = AnalysisColorMapper.ResolveBandsFor(resolved, analysis.ColorMode, analysis.ColorInterval, palette);
        var colors = new byte[faceCount * 3];
        for (int faceIndex = 0; faceIndex < faceCount; faceIndex++)
        {
            if (!wet[faceIndex])
            {
                WriteColor(colors, faceIndex, UnmappedColor.R, UnmappedColor.G, UnmappedColor.B);
                continue;
            }

            var color = AnalysisColorMapper.SampleResolved(
                depths[faceIndex], resolved, analysis.ColorMode, bands, palette);
            WriteColor(colors, faceIndex, color.R, color.G, color.B);
        }

        return BuildFaceColorMesh(vertices, faces, faceCount, colors, alpha);
    }

    private sealed record PondingPreviewSolve(double[] Vertices, int[] Faces, int FaceCount, double[] Depths, double[] Areas, bool[] Wet)
    {
        public static readonly PondingPreviewSolve Invalid = new(
            Array.Empty<double>(), Array.Empty<int>(), 0, Array.Empty<double>(), Array.Empty<double>(), Array.Empty<bool>());

        public bool IsValid => FaceCount > 0;
    }

    private static PondingPreviewSolve SolvePondingPreview(RhinoMesh mesh, double flatSlopeRatio, double minimumDepth)
    {
        if (!RhinoGeometryConversions.TryExtractMeshData(
                mesh, out var vertices, out int vertexCount, out var faces, out int faceCount, out _))
            return PondingPreviewSolve.Invalid;

        BasinGraph graph = DrainageBasinAnalyzer.Analyze(
            vertices,
            vertexCount,
            faces,
            faceCount,
            new DrainageBasinAnalyzer.Options { FlatSlopeRatio = flatSlopeRatio });
        IReadOnlyList<PondingSolver.Pond> ponds = PondingSolver.Solve(
            graph, vertices, vertexCount, faces,
            new PondingSolver.Options { MinimumDepth = minimumDepth });

        var depths = new double[faceCount];
        var areas = new double[faceCount];
        var wet = new bool[faceCount];
        for (int faceIndex = 0; faceIndex < faceCount; faceIndex++)
            MeasureFace(vertices, faces, faceIndex, depths, areas);

        // depths currently holds face-average elevation; turn it into depth below each pond's surface.
        var surfaceOfBasin = new Dictionary<int, double>(ponds.Count);
        foreach (PondingSolver.Pond pond in ponds)
            surfaceOfBasin[pond.BasinIndex] = pond.SpillZ;

        for (int faceIndex = 0; faceIndex < faceCount; faceIndex++)
        {
            int basin = graph.FaceBasin[faceIndex];
            if (basin < 0 || !surfaceOfBasin.TryGetValue(basin, out double surfaceZ))
            {
                depths[faceIndex] = double.NaN;
                continue;
            }

            double depth = surfaceZ - depths[faceIndex];
            if (depth <= 0.0)
            {
                depths[faceIndex] = double.NaN;
                continue;
            }

            depths[faceIndex] = depth;
            wet[faceIndex] = true;
        }

        return new PondingPreviewSolve(vertices, faces, faceCount, depths, areas, wet);
    }

    /// <summary>
    /// Gradient compliance colours each face by its verdict: pass (or walk), ramp, over a Report limit,
    /// over a Warn limit, or not checked.
    /// </summary>
    /// <remarks>
    /// Categorical, like catchments, and for the same reason: a verdict is not a position on a
    /// continuum, so it writes no range and no distribution. The build stage runs the same evaluation
    /// through <see cref="GradientComplianceEvaluator"/>, so the colours and the card's figures agree.
    /// </remarks>
    private static RhinoMesh? BuildGradientCompliancePreviewMesh(
        TerrainColoringInputs inputs,
        RhinoMesh mesh,
        GradientComplianceAnalysisDefinition analysis,
        byte alpha)
    {
        if (!RhinoGeometryConversions.TryExtractMeshData(
                mesh, out var vertices, out int vertexCount, out var faces, out int faceCount, out _))
            return null;

        var evaluation = GradientComplianceEvaluator.Evaluate(
            new IndexedTriMesh(vertices, vertexCount, faces, faceCount),
            inputs.ResolveCurves(analysis.LevelAreas),
            inputs.ResolveCurves(analysis.Routes),
            analysis,
            inputs.Tolerance);
        byte[] colors = GradientComplianceEvaluator.BuildFaceColors(evaluation, analysis.Rules);
        return BuildFaceColorMesh(vertices, faces, faceCount, colors, alpha);
    }

    /// <summary>
    /// Curvature colours each face by its landform class, or by a curvature measure through the ramp.
    /// </summary>
    /// <remarks>
    /// The surface fit is the expensive part and depends only on the mesh and the landform size, so it is
    /// cached in the preview slot the drainage cards use; the planar threshold, the measure shown, the
    /// display mode and the colours are applied on every refresh. Landforms write no range or distribution
    /// (they are classes, like Gradient Compliance's verdicts); the value ramp fits a range symmetric
    /// about zero over the measured faces only, so unmeasured ground is grey and never pulls the fit.
    /// </remarks>
    private static RhinoMesh? BuildCurvaturePreviewMesh(
        RhinoMesh mesh,
        DrainagePreviewCache cache,
        CurvatureAnalysisDefinition analysis,
        byte alpha,
        out AnalysisRange? range,
        out double[]? distribution)
    {
        range = null;
        distribution = null;
        // Auto (0) resolves from the mesh's plan extent first: the key and the fit use the resolved size.
        BoundingBox box = mesh.GetBoundingBox(false);
        double landformSize = LandformSize.Resolve(
            analysis.FeatureSize, box.IsValid ? box.Max.X - box.Min.X : 0.0, box.IsValid ? box.Max.Y - box.Min.Y : 0.0);
        CurvaturePreviewSolve solved = cache.GetOrCompute(
            mesh,
            new CurvaturePreviewKey(landformSize),
            () => SolveCurvaturePreview(mesh, landformSize));
        if (!solved.IsValid)
            return null;

        CurvatureField field = solved.Field;
        if (analysis.Display == CurvatureDisplay.Landforms)
        {
            byte[] classColors = LandformClassifier.BuildFaceColors(LandformClassifier.Classify(field, analysis.FlatnessTolerance));
            return BuildFaceColorMesh(solved.Vertices, solved.Faces, solved.FaceCount, classColors, alpha);
        }

        double[] values = field.Values(analysis.Measure);
        var measured = new bool[values.Length];
        for (int face = 0; face < values.Length; face++)
            measured[face] = double.IsFinite(values[face]);

        AnalysisRange resolved = ResolveMaskedRange(
            values, field.PlanAreas, measured, analysis.AutoColorRange, analysis.RangeLow, analysis.RangeHigh,
            RangeShape.SymmetricAboutZero);
        range = resolved;
        distribution = BuildMaskedDistribution(values, field.PlanAreas, measured, resolved);

        var palette = analysis.ResolveRamp().Stops;
        var bands = AnalysisColorMapper.ResolveBandsFor(resolved, analysis.ColorMode, analysis.ColorInterval, palette);
        var colors = new byte[solved.FaceCount * 3];
        for (int face = 0; face < solved.FaceCount; face++)
        {
            SlopeAnalyzer.ColorStop color = measured[face]
                ? AnalysisColorMapper.SampleResolved(values[face], resolved, analysis.ColorMode, bands, palette)
                : UnmappedColor;
            WriteColor(colors, face, color.R, color.G, color.B);
        }

        return BuildFaceColorMesh(solved.Vertices, solved.Faces, solved.FaceCount, colors, alpha);
    }

    private static CurvaturePreviewSolve SolveCurvaturePreview(RhinoMesh mesh, double landformSize)
    {
        if (!RhinoGeometryConversions.TryExtractMesh(mesh, out IndexedTriMesh extracted, out _))
            return CurvaturePreviewSolve.Invalid;

        return new CurvaturePreviewSolve(
            extracted.Vertices,
            extracted.Faces,
            extracted.FaceCount,
            CurvatureAnalyzer.Measure(extracted, landformSize));
    }

    private sealed record CurvaturePreviewSolve(double[] Vertices, int[] Faces, int FaceCount, CurvatureField Field)
    {
        public static readonly CurvaturePreviewSolve Invalid = new(
            Array.Empty<double>(), Array.Empty<int>(), 0, CurvatureAnalyzer.Measure(IndexedTriMesh.Empty, 0.0));

        public bool IsValid => FaceCount > 0;
    }

    /// <summary>
    /// The analysis the terrain is coloured by: the first enabled one that colours the mesh. The preview
    /// shows one colouring at a time, and the Legend annotation keys whichever this returns, so the two
    /// resolve it in one place.
    /// </summary>
    internal static AnalysisDefinition? FindColoringAnalysis(TerrainDefinition terrain) =>
        terrain.Analyses.FirstOrDefault(analysis => analysis.IsEnabled && SupportsTerrainPreview(analysis));

    internal static bool SupportsTerrainPreview(AnalysisDefinition analysis)
    {
        return analysis is SlopeAnalysisDefinition or AspectAnalysisDefinition or ElevationAnalysisDefinition
            or CutFillAnalysisDefinition or CatchmentAnalysisDefinition or PondingAnalysisDefinition
            or GradientComplianceAnalysisDefinition or CurvatureAnalysisDefinition;
    }

    /// <summary>
    /// Whether this content emits geometry into the drawing (as opposed to only colouring the terrain
    /// mesh or reporting a number). Every annotation does, by definition; on the analysis side waterflow
    /// always does, and cut/fill does when either of its drawn outputs is switched on — which is what
    /// makes an edit to the layer template invalidate its cached curves.
    /// </summary>
    internal static bool ProducesGeneratedOutput(ITerrainContentItem item)
    {
        return item is AnnotationDefinition or WaterflowAnalysisDefinition
            or CutFillAnalysisDefinition { DrawsDeltaOutput: true }
            or CatchmentAnalysisDefinition { ShowBoundaries: true }
            or CatchmentAnalysisDefinition { ShowFlowPaths: true }
            or PondingAnalysisDefinition { ShowOutlines: true }
            or PondingAnalysisDefinition { ShowSpillPoints: true };
    }

    internal static bool ShouldDisplayGeneratedOutput(TerrainDefinition terrain, GeneratedRhinoObject generated)
    {
        if (generated.Kind == GeneratedObjectKind.SlopePreview)
            return terrain.ShowAnalysisOutputs && terrain.ShowSlopePreview;

        return !generated.AnalysisId.HasValue ||
            TerrainContentVisibility.IsOwnerVisible(terrain, generated.AnalysisId.Value);
    }

    private static RhinoMesh? BuildElevationPreviewMesh(
        RhinoMesh mesh,
        ElevationAnalysisDefinition analysis,
        byte alpha,
        out AnalysisRange? range,
        out double[]? distribution)
    {
        range = null;
        distribution = null;
        if (!RhinoGeometryConversions.TryExtractMeshData(
                mesh, out var vertices, out _, out var faces, out int faceCount, out _))
            return null;

        var values = new double[faceCount];
        var areas = new double[faceCount];
        if (faceCount >= ParallelColorThreshold)
            Parallel.For(0, faceCount, faceIndex => MeasureFace(vertices, faces, faceIndex, values, areas));
        else
            for (int faceIndex = 0; faceIndex < faceCount; faceIndex++)
                MeasureFace(vertices, faces, faceIndex, values, areas);

        AnalysisRange resolved = AnalysisRange.Resolve(
            values, areas, analysis.AutoColorRange, analysis.RangeLow, analysis.RangeHigh, RangeShape.MinMax);
        range = resolved;

        distribution = BuildDistribution(values, areas, resolved);

        var palette = analysis.ResolveRamp().Stops;
        byte[] colors = BuildMappedColors(values, resolved, analysis.ColorMode, analysis.ColorInterval, palette);
        return BuildFaceColorMesh(vertices, faces, faceCount, colors, alpha);
    }

    /// <summary>
    /// Face-average elevation and the face's <em>plan</em> (XY-projected) area, the two inputs a weighted
    /// range fit needs. Plan area, not 3D area: these maps are read in plan, so a near-vertical face should
    /// carry the weight of the ground it covers, which is almost none.
    /// </summary>
    private static void MeasureFace(double[] vertices, int[] faces, int faceIndex, double[] values, double[] planAreas)
    {
        int a = faces[faceIndex * 3];
        int b = faces[faceIndex * 3 + 1];
        int c = faces[faceIndex * 3 + 2];

        values[faceIndex] = (vertices[a * 3 + 2] + vertices[b * 3 + 2] + vertices[c * 3 + 2]) / 3.0;

        double e1x = vertices[b * 3] - vertices[a * 3];
        double e1y = vertices[b * 3 + 1] - vertices[a * 3 + 1];
        double e1z = vertices[b * 3 + 2] - vertices[a * 3 + 2];
        double e2x = vertices[c * 3] - vertices[a * 3];
        double e2y = vertices[c * 3 + 1] - vertices[a * 3 + 1];
        double e2z = vertices[c * 3 + 2] - vertices[a * 3 + 2];
        double nx = (e1y * e2z) - (e1z * e2y);
        double ny = (e1z * e2x) - (e1x * e2z);
        double nz = (e1x * e2y) - (e1y * e2x);
        planAreas[faceIndex] = Math.Abs(nz) * 0.5;
    }

    private static RhinoMesh? BuildCutFillPreviewMesh(
        RhinoMesh terrainMesh,
        RhinoMesh? baseMesh,
        CutFillAnalysisDefinition analysis,
        byte alpha,
        TerrainColoringInputs inputs,
        out AnalysisRange? range,
        out double[]? distribution)
    {
        range = null;
        distribution = null;
        if (!RhinoGeometryConversions.TryExtractMeshData(
                terrainMesh, out var vertices, out _, out var faces, out int faceCount, out _))
            return null;

        RhinoMesh? referenceTerrainMesh = analysis.ReferenceTerrainId is { } referenceTerrainId
            ? inputs.ResolveReferenceTerrain(referenceTerrainId)
            : null;
        RhinoMesh? referenceMesh = CombineReferenceMeshes(inputs.ResolveMeshes(analysis.Reference)) ?? referenceTerrainMesh ?? baseMesh;
        if (referenceMesh == null)
            return null;

        MeshHeightProjector? referenceProjector = CreateReferenceProjector(referenceMesh);
        var boundaries = inputs.ResolveCurves(analysis.Boundary);
        var values = new double[faceCount];
        var areas = new double[faceCount];

        // An explicit flag rather than a sentinel colour: the old code re-detected "unmapped" by testing
        // for RGB 130,130,130, which a palette is free to produce.
        var mapped = new bool[faceCount];

        for (int faceIndex = 0; faceIndex < faceCount; faceIndex++)
        {
            MeasureFace(vertices, faces, faceIndex, values, areas);
            double centroidZ = values[faceIndex];
            int a = faces[faceIndex * 3];
            int b = faces[faceIndex * 3 + 1];
            int c = faces[faceIndex * 3 + 2];
            var centroid = new Point3d(
                (vertices[a * 3] + vertices[b * 3] + vertices[c * 3]) / 3.0,
                (vertices[a * 3 + 1] + vertices[b * 3 + 1] + vertices[c * 3 + 1]) / 3.0,
                centroidZ);

            values[faceIndex] = 0.0;
            if (!IsInsideBoundaries(centroid, boundaries, inputs.Tolerance))
                continue;

            if (!TryProjectReferencePoint(
                    referenceMesh,
                    referenceProjector,
                    centroid,
                    inputs.Tolerance,
                    out Point3d referencePoint))
                continue;

            values[faceIndex] = centroid.Z - referencePoint.Z;
            mapped[faceIndex] = true;
        }

        // Only comparable faces may influence the fitted range.
        AnalysisRange resolved = ResolveMaskedRange(
            values, areas, mapped, analysis.AutoColorRange, analysis.RangeLow, analysis.RangeHigh, RangeShape.SymmetricAboutZero);
        range = resolved;

        // Only the comparable faces belong in the histogram too — an unmapped face has no depth, and
        // counting it as zero would put a spike at "no change" that isn't in the data.
        distribution = BuildMaskedDistribution(values, areas, mapped, resolved);

        var palette = analysis.ResolveRamp().Stops;
        IReadOnlyList<AnalysisColorMapper.Band>? bands =
            AnalysisColorMapper.ResolveBandsFor(resolved, analysis.ColorMode, analysis.ColorInterval, palette);

        var colors = new byte[faceCount * 3];
        for (int faceIndex = 0; faceIndex < faceCount; faceIndex++)
        {
            SlopeAnalyzer.ColorStop color = !mapped[faceIndex]
                ? UnmappedColor
                : AnalysisColorMapper.SampleResolved(
                    values[faceIndex], resolved, analysis.ColorMode, bands, palette);
            WriteColor(colors, faceIndex, color.R, color.G, color.B);
        }

        return BuildFaceColorMesh(vertices, faces, faceCount, colors, alpha);
    }

    /// <summary>
    /// Bars for the analysis card's histogram, area-weighted where areas are available so a thousand
    /// slivers cannot out-vote the ground they sit on — the same weighting the range fit uses.
    ///
    /// Binned over the mapped <paramref name="range"/>, not the data's own extent: the card draws the bars
    /// across the ramp, which spans the mapped range, so a bar must sit under the colour its faces are
    /// painted. Values outside the range fall in the end bars, as they take the end colours.
    /// </summary>
    private static double[]? BuildDistribution(ReadOnlySpan<double> values, ReadOnlySpan<double> weights, AnalysisRange? range)
        => BuildRangeDistribution(values, weights, mask: null, range, HistogramBars);

    private static double[]? BuildMaskedDistribution(double[] values, double[] areas, bool[] mask, AnalysisRange range)
        => BuildRangeDistribution(values, areas, mask, range, HistogramBars);

    /// <summary>
    /// Weighted bar heights over <paramref name="range"/>, scaled so the tallest is 1.0 — the shape the
    /// card draws behind its ramp. Non-finite values (vertical or flat faces) and masked-out entries are
    /// ignored; an empty weight span weights every value equally. Null when there is nothing to draw.
    /// </summary>
    internal static double[]? BuildRangeDistribution(
        ReadOnlySpan<double> values,
        ReadOnlySpan<double> weights,
        bool[]? mask,
        AnalysisRange? range,
        int barCount)
    {
        if (values.Length == 0 || barCount <= 0 || range is not { } mapped)
            return null;

        double low = mapped.Low;
        double span = mapped.High - mapped.Low;
        if (!double.IsFinite(low) || !double.IsFinite(span) || span <= 0.0)
            return null;

        var bars = new double[barCount];
        bool any = false;
        for (int i = 0; i < values.Length; i++)
        {
            if (mask != null && (i >= mask.Length || !mask[i]))
                continue;

            double value = values[i];
            if (!double.IsFinite(value))
                continue;

            double weight = weights.Length == values.Length ? weights[i] : 1.0;
            if (!double.IsFinite(weight) || weight <= 0.0)
                continue;

            int bar = (int)Math.Floor((value - low) / span * barCount);
            bars[Math.Clamp(bar, 0, barCount - 1)] += weight;
            any = true;
        }

        if (!any)
            return null;

        double tallest = bars.Max();
        if (tallest <= 0.0)
            return null;

        for (int i = 0; i < barCount; i++)
            bars[i] /= tallest;
        return bars;
    }

    /// <summary>Fits a range over only the entries flagged in <paramref name="mask"/>.</summary>
    private static AnalysisRange ResolveMaskedRange(
        double[] values,
        double[] areas,
        bool[] mask,
        bool auto,
        double requestedLow,
        double requestedHigh,
        RangeShape shape)
    {
        if (!auto)
            return AnalysisRange.FromRequested(requestedLow, requestedHigh, shape);

        var histogram = new AnalysisRange.Histogram();
        for (int i = 0; i < values.Length; i++)
        {
            if (mask[i])
                histogram.Observe(values[i]);
        }

        histogram.FreezeBounds();
        for (int i = 0; i < values.Length; i++)
        {
            if (mask[i])
                histogram.Add(values[i], areas[i]);
        }

        return histogram.ResolveAuto(shape);
    }

    internal static MeshHeightProjector? CreateReferenceProjector(RhinoMesh referenceMesh)
    {
        return RhinoGeometryConversions.TryExtractMeshData(referenceMesh, out var vertices, out _, out var faces, out _, out _)
            ? new MeshHeightProjector(vertices, vertices.Length / 3, faces, faces.Length / 3)
            : null;
    }

    internal static bool TryProjectReferencePoint(
        RhinoMesh referenceMesh,
        MeshHeightProjector? projector,
        Point3d point,
        double tolerance,
        out Point3d projectedPoint)
    {
        MeshHeightProjector.ProjectionStatus status = MeshHeightProjector.ProjectionStatus.OutsideMesh;
        if (projector != null &&
            projector.TryProjectZ(point.X, point.Y, point.Z, tolerance, out double z, out status))
        {
            projectedPoint = new Point3d(point.X, point.Y, z);
            return true;
        }

        if (projector == null || status == MeshHeightProjector.ProjectionStatus.RequiresFallback)
            return TerrainMeshProjection.TryProjectPointAlongWorldZ(referenceMesh, point, tolerance, out projectedPoint);

        projectedPoint = Point3d.Unset;
        return false;
    }

    internal static RhinoMesh? ResolveReferenceMesh(RhinoDoc doc, SourceReferenceSet referenceSet) =>
        CombineReferenceMeshes(RhinoSourceResolver.ResolveMeshes(doc, referenceSet));

    private static RhinoMesh? CombineReferenceMeshes(List<RhinoMesh> meshes)
    {
        if (meshes.Count == 0)
            return null;
        if (meshes.Count == 1)
            return meshes[0];

        var combined = new RhinoMesh();
        foreach (var mesh in meshes)
            combined.Append(mesh);
        RhinoGeometryConversions.NormalizeMeshInPlace(combined);
        return combined;
    }

    /// <summary>
    /// True when <paramref name="point"/> lies inside or on any boundary in plan, or when there are no
    /// boundaries. Shared by the preview and the build so both clip an analysis to the same region.
    /// </summary>
    internal static bool IsInsideBoundaries(Point3d point, IReadOnlyList<Curve> boundaries, double tolerance)
    {
        if (boundaries.Count == 0)
            return true;

        foreach (var curve in boundaries)
        {
            var containment = curve.Contains(new Point3d(point.X, point.Y, curve.PointAtStart.Z), Plane.WorldXY, tolerance);
            if (containment == PointContainment.Inside || containment == PointContainment.Coincident)
                return true;
        }

        return false;
    }

    /// <summary>
    /// The terrain with every face its own three vertices and one colour. The arrays come from a normalized
    /// mesh, whose winding is already consistent, so the copy needs normals but no unifying; unifying half a
    /// million loose faces took longer than everything else here together.
    /// </summary>
    private static RhinoMesh BuildFaceColorMesh(double[] vertices, int[] faces, int faceCount, byte[] colors, byte alpha)
    {
        var points = new Point3d[faceCount * 3];
        var meshFaces = new MeshFace[faceCount];
        var vertexColors = new System.Drawing.Color[faceCount * 3];
        Parallel.For(0, faceCount, f =>
        {
            int first = f * 3;
            var color = System.Drawing.Color.FromArgb(alpha, colors[first], colors[first + 1], colors[first + 2]);
            for (int corner = first; corner < first + 3; corner++)
            {
                int v = faces[corner] * 3;
                points[corner] = new Point3d(vertices[v], vertices[v + 1], vertices[v + 2]);
                vertexColors[corner] = color;
            }

            meshFaces[f] = new MeshFace(first, first + 1, first + 2);
        });

        var coloredMesh = new RhinoMesh();
        coloredMesh.Vertices.AddVertices(points);
        coloredMesh.Faces.AddFaces(meshFaces);
        coloredMesh.VertexColors.SetColors(vertexColors);
        MeshNormalOrientation.ComputeNormalsConsistentlyWound(coloredMesh);
        TerrainPresentationMesh.MarkReadyToShade(coloredMesh);
        return coloredMesh;
    }

    private static byte GetAlpha(int argb)
    {
        return System.Drawing.Color.FromArgb(argb).A;
    }

    private static byte[] BuildMappedColors(
        double[] values,
        AnalysisRange range,
        AnalysisColorMapper.Mode mode,
        double interval,
        IReadOnlyList<SlopeAnalyzer.ColorStop> palette)
    {
        var colors = new byte[values.Length * 3];
        IReadOnlyList<AnalysisColorMapper.Band>? bands =
            AnalysisColorMapper.ResolveBandsFor(range, mode, interval, palette);

        for (int index = 0; index < values.Length; index++)
        {
            SlopeAnalyzer.ColorStop color =
                AnalysisColorMapper.SampleResolved(values[index], range, mode, bands, palette);
            WriteColor(colors, index, color.R, color.G, color.B);
        }

        return colors;
    }

    private static void WriteColor(byte[] colors, int faceIndex, byte r, byte g, byte b)
    {
        colors[faceIndex * 3] = r;
        colors[faceIndex * 3 + 1] = g;
        colors[faceIndex * 3 + 2] = b;
    }
}
