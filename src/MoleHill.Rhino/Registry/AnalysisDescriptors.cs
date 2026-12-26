using MoleHill.Core.Analysis;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Services;
using AnalysisParam = MoleHill.Rhino.Registry.ParameterDescriptor<MoleHill.Rhino.Model.AnalysisDefinition>;
using RhinoObjectType = Rhino.DocObjects.ObjectType;

namespace MoleHill.Rhino.Registry;

// One descriptor per concrete analysis type — content that evaluates the terrain, producing a
// measurement: a number, or a colour mapped onto the mesh. Grouped in a single file for brevity;
// reflection discovery in AnalysisTypeRegistry treats each class independently.
//
// Types that describe rather than evaluate live in AnnotationDescriptors.cs.

internal sealed class EarthworkAnalysisDescriptor : AnalysisTypeDescriptor
{
    public override string Kind => "earthwork";

    public override string Summarize(TerrainDefinition terrain, AnalysisDefinition definition, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        var earthwork = (EarthworkAnalysisDefinition)definition;
        static int Refs(SourceReferenceSet set) => set.ObjectIds.Count + set.LayerPaths.Count;
        return summary != null
            ? $"Net {format.Volume(summary.NetVolume)} · {(summary.EarthworkIsEstimated ? "Estimated" : "Exact")}" +
              (summary.EarthworkMeasuredToFormation == true ? " · To formation" : string.Empty)
            : $"{SummaryText.Sources(earthwork.Reference)} · {Refs(earthwork.Boundary)} bounds";
    }
    public override Type DefinitionType => typeof(EarthworkAnalysisDefinition);
    public override string TypeLabel => "Earthworks";
    public override string MenuLabel => "Earthworks";
    public override string IconLabel => "EW";
    public override string? IconName => "AnEarthwork";
    public override int AccentArgb => unchecked((int)0xFF8D6E63);
    public override string Subtitle => "Refs + summary";
    public override int SortOrder => 0;
    public override AnalysisDefinition Create() => new EarthworkAnalysisDefinition();

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnalysisDefinition analysis) =>
        TerrainBuildService.BuildEarthworkSummary(c.Snapshot, c.FallbackBaseMesh, c.CurrentMesh, c.Mesh.Vertices, c.Mesh.Faces, (EarthworkAnalysisDefinition)analysis, c.SurfaceArea, c.ElevationMinZ, c.ElevationMaxZ, c.Build, c.ReferenceComparisonCache, c.ReferenceProjectionCache, c.ShouldCancel);

    public override IReadOnlyList<ResultRow> DescribeResult(AnalysisDefinition analysis, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return new[] { ResultRow.RebuildRequired("Rebuild the terrain to populate earthwork values.") };

        string summaryText =
            $"Cut: {format.Volume(summary.CutVolume)}{Environment.NewLine}" +
            $"Fill: {format.Volume(summary.FillVolume)}{Environment.NewLine}" +
            $"Net: {format.Volume(summary.NetVolume)}{Environment.NewLine}" +
            $"Mode: {(summary.EarthworkIsEstimated ? "Estimated from terrain delta" : "Exact")}" +
            (summary.EarthworkMeasuredToFormation == true
                ? $"{Environment.NewLine}Measured to: formation under zone build-ups"
                : string.Empty);
        return new[]
        {
            ResultRow.Summary(
                "Summary",
                summaryText,
                "Earthwork summary from the last terrain build. Click into the field to select and copy values.")
        };
    }

    public override IReadOnlyList<AnalysisParam> Parameters { get; } = ComparisonParameters.Analysis().Concat(new[]
    {
        AnalysisParam.Sources(
            "Boundary", "Boundary",
            a => ((EarthworkAnalysisDefinition)a).Boundary,
            RhinoObjectType.Curve),
        AnalysisParam.Choice(
            "MeasureTo", "Measure to",
            new[]
            {
                (nameof(EarthworkSurface.Formation), "Formation"),
                (nameof(EarthworkSurface.Finished), "Finished surface"),
            },
            a => ((EarthworkAnalysisDefinition)a).MeasureTo.ToString(),
            (a, key) => ((EarthworkAnalysisDefinition)a).MeasureTo =
                Enum.TryParse(key, out EarthworkSurface surface) ? surface : EarthworkSurface.Formation,
            "Formation measures zones with a build-up at the underside of the build-up: the ground dug out " +
            "or filled before it goes in. Finished surface ignores build-ups. Zones without one, and ground " +
            "outside every zone, are measured at the finished surface either way.",
            segmented: true),
    }).ToArray();

    public override string? DescribeBlocker(TerrainDefinition terrain, AnalysisDefinition analysis)
    {
        var earthwork = (EarthworkAnalysisDefinition)analysis;
        if (AnalysisPrerequisites.DescribeMissingReference(ComparisonModes.Of(earthwork), earthwork.Reference.HasReferences, earthwork.ReferenceTerrainId.HasValue) is { } missing)
            return missing;
        return earthwork.Reference.HasReferences || earthwork.ReferenceTerrainId.HasValue ||
               AnalysisPrerequisites.HasElevationChangingModifier(terrain)
            ? null
            : AnalysisPrerequisites.NothingToCompareMessage;
    }

    public override string? DescribeBasis(TerrainDefinition terrain, AnalysisDefinition analysis)
    {
        var earthwork = (EarthworkAnalysisDefinition)analysis;
        return AnalysisPrerequisites.DescribeBasis(earthwork.Reference.HasReferences || earthwork.ReferenceTerrainId.HasValue);
    }
}

internal sealed class SlopeAnalysisDescriptor : AnalysisTypeDescriptor
{
    public override string Kind => "slope";

    public override string Summarize(TerrainDefinition terrain, AnalysisDefinition definition, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        var slope = (SlopeAnalysisDefinition)definition;
        return $"{AnalysisFormatting.FormatSlopeValue(slope.RangeLow, slope.Unit)} to " +
            (slope.RangeHigh > slope.RangeLow ? AnalysisFormatting.FormatSlopeValue(slope.RangeHigh, slope.Unit) : "Auto");
    }
    public override Type DefinitionType => typeof(SlopeAnalysisDefinition);
    public override string TypeLabel => "Slope";
    public override string MenuLabel => "Slope";
    public override string IconLabel => "%";
    public override string? IconName => "AnSlope";
    public override int AccentArgb => unchecked((int)0xFF43A047);
    public override string Subtitle => "Slope preview";
    public override string? ActiveSubtitle => "Preview colors";
    public override int SortOrder => 1;
    public override AnalysisDefinition Create() => new SlopeAnalysisDefinition();

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnalysisDefinition analysis) =>
        TerrainBuildService.BuildSlopeSummary(c.Mesh, (SlopeAnalysisDefinition)analysis, c.SurfaceArea);

    public override IReadOnlyList<ResultRow> DescribeResult(AnalysisDefinition analysis, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        // The mapped range and the ramp itself are the colour card's job now; what is left here is the
        // statistic the card cannot know — what the terrain actually measured on the last build.
        if (summary == null)
            return Array.Empty<ResultRow>();

        var slope = (SlopeAnalysisDefinition)analysis;
        return new[]
        {
            ResultRow.Of(
                "Min / Avg / Max",
                $"{AnalysisFormatting.FormatSlopeSummaryValue(summary.SlopeMinPercent, slope.Unit)} / {AnalysisFormatting.FormatSlopeSummaryValue(summary.SlopeAveragePercent, slope.Unit)} / {AnalysisFormatting.FormatSlopeSummaryValue(summary.SlopeMaxPercent, slope.Unit)}",
                "Current terrain slope summary from the last build.")
        };
    }

    public override IReadOnlyList<AnalysisParam> Parameters { get; } = new[]
    {
        AnalysisParam.Choice(
            "Unit", "Units",
            new[]
            {
                (AnalysisFormatting.GetSlopeUnitKey(SlopeAnalyzer.SlopeUnit.Percent), "Percent"),
                (AnalysisFormatting.GetSlopeUnitKey(SlopeAnalyzer.SlopeUnit.Promille), "Promille"),
                (AnalysisFormatting.GetSlopeUnitKey(SlopeAnalyzer.SlopeUnit.Ratio), "Ratio"),
                (AnalysisFormatting.GetSlopeUnitKey(SlopeAnalyzer.SlopeUnit.Degrees), "Degrees"),
            },
            a => AnalysisFormatting.GetSlopeUnitKey(((SlopeAnalysisDefinition)a).Unit),
            (a, v) =>
            {
                // The ramp's range and interval are stored in the shown unit, so they convert with it.
                var slope = (SlopeAnalysisDefinition)a;
                var next = AnalysisFormatting.ParseSlopeUnit(v ?? string.Empty);
                if (next == slope.Unit)
                    return;

                slope.RangeLow = AnalysisFormatting.ConvertSlopeValue(slope.RangeLow, slope.Unit, next);
                slope.RangeHigh = AnalysisFormatting.ConvertSlopeValue(slope.RangeHigh, slope.Unit, next);
                slope.ColorInterval = AnalysisFormatting.ConvertSlopeValue(slope.ColorInterval, slope.Unit, next);
                slope.Unit = next;
            },
            "Show slope values as percent, promille, rise/run ratio, or degrees.",
            refreshOnly: true),
        AnalysisParam.ColorRamp(
            "Colours the terrain preview by slope. Drag the ramp's stops, the band interval, or the mapped range."),
    };
}

internal sealed class AspectAnalysisDescriptor : AnalysisTypeDescriptor
{
    public override string Kind => "aspect";
    public override Type DefinitionType => typeof(AspectAnalysisDefinition);
    public override string TypeLabel => "Aspect";
    public override string MenuLabel => "Aspect";
    public override string IconLabel => "N";
    public override int AccentArgb => unchecked((int)0xFF00897B);
    public override string Subtitle => "Which way it faces";
    public override string? ActiveSubtitle => "Preview colors";
    public override int SortOrder => 2;
    public override AnalysisDefinition Create() => new AspectAnalysisDefinition();

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnalysisDefinition analysis) =>
        TerrainBuildService.BuildAspectSummary(c.Snapshot, c.Mesh, (AspectAnalysisDefinition)analysis, c.SurfaceArea);

    public override IReadOnlyList<ResultRow> DescribeResult(AnalysisDefinition analysis, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return Array.Empty<ResultRow>();

        string dominant = summary.AspectDominantBearing is { } bearing
            ? $"{AspectAnalyzer.SectorName(bearing)} ({bearing:F0}°)"
            : "None — no mean direction";
        string flat = summary.AspectFaceCount > 0
            ? $"{summary.AspectFlatFaceCount:N0} of {summary.AspectFaceCount:N0} " +
              $"({(double)summary.AspectFlatFaceCount / summary.AspectFaceCount:P0})"
            : "—";
        return new[]
        {
            ResultRow.Of(
                "Facing",
                dominant,
                "The plan-area-weighted mean direction the terrain drains towards, from the last build."),
            ResultRow.Of(
                "Flat",
                flat,
                "Faces too flat to have an aspect. These are drawn neutral grey, not given a direction.")
        };
    }

    public override IReadOnlyList<AnalysisParam> Parameters { get; } = new[]
    {
        AnalysisParam.ColorRamp(
            "Colours the terrain preview by the compass direction it drains towards, through a wheel that " +
            "closes on itself so north has no seam. The range is the full compass and cannot be narrowed."),
        AnalysisParam.Slope(
            "FlatSlopeThreshold", "Flat Below",
            a => ((AspectAnalysisDefinition)a).FlatSlopeThresholdDegrees,
            (a, v) => ((AspectAnalysisDefinition)a).FlatSlopeThresholdDegrees = v,
            "Ground flatter than this has no direction to report and is drawn neutral grey. Raise it to " +
            "stop survey noise on a level pad reading as a hillside."),
    };
}

internal sealed class ElevationAnalysisDescriptor : AnalysisTypeDescriptor
{
    public override string Kind => "elevation";

    public override string Summarize(TerrainDefinition terrain, AnalysisDefinition definition, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        var elevation = (ElevationAnalysisDefinition)definition;
        return $"{elevation.RangeLow:G4} to {(elevation.RangeHigh > elevation.RangeLow ? elevation.RangeHigh.ToString("G4") : "Auto")}";
    }
    public override Type DefinitionType => typeof(ElevationAnalysisDefinition);
    public override string TypeLabel => "Elevation";
    public override string MenuLabel => "Elevation";
    public override string IconLabel => "Z";
    public override string? IconName => "AnElevation";
    public override int AccentArgb => unchecked((int)0xFF1E88E5);
    public override string Subtitle => "Elevation preview";
    public override string? ActiveSubtitle => "Preview colors";
    public override int SortOrder => 3;
    public override AnalysisDefinition Create() => new ElevationAnalysisDefinition();

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnalysisDefinition analysis) =>
        new TerrainAnalysisSummary
        {
            AnalysisId = analysis.Id,
            SurfaceArea = c.SurfaceArea,
            ElevationMinZ = c.ElevationMinZ,
            ElevationMaxZ = c.ElevationMaxZ
        };

    public override IReadOnlyList<ResultRow> DescribeResult(AnalysisDefinition analysis, TerrainAnalysisSummary? summary, ResultFormatter format) =>
        summary == null
            ? Array.Empty<ResultRow>()
            : new[] { ResultRow.Of("Area", format.Area(summary.SurfaceArea), "Terrain surface area from the last build.") };

    public override IReadOnlyList<AnalysisParam> Parameters { get; } = new[]
    {
        AnalysisParam.ColorRamp(
            "Colours the terrain preview by elevation. Drag the ramp's stops, the band interval, or the mapped range."),
    };
}

internal sealed class CutFillAnalysisDescriptor : AnalysisTypeDescriptor
{
    public override string Kind => "cut-fill";

    public override string Summarize(TerrainDefinition terrain, AnalysisDefinition definition, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        var cutFill = (CutFillAnalysisDefinition)definition;
        static int Refs(SourceReferenceSet set) => set.ObjectIds.Count + set.LayerPaths.Count;
        return summary != null
            ? $"{summary.CutVolume:F2} / {summary.FillVolume:F2} / {summary.NetVolume:F2}"
            : $"{SummaryText.Sources(cutFill.Reference)} · {Refs(cutFill.Boundary)} bounds";
    }
    public override Type DefinitionType => typeof(CutFillAnalysisDefinition);
    public override bool ColoringReadsOtherGeometry => true;
    public override string TypeLabel => "Cut / Fill";
    public override string MenuLabel => "Cut / Fill";
    public override string IconLabel => "+/-";
    public override string? IconName => "AnCutFill";
    public override int AccentArgb => unchecked((int)0xFFEF6C00);
    public override string Subtitle => "Signed delta preview";
    public override string? ActiveSubtitle => "Preview colors";
    public override int SortOrder => 4;
    public override AnalysisDefinition Create() => new CutFillAnalysisDefinition();

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnalysisDefinition analysis) =>
        TerrainBuildService.BuildCutFillSummary(c.Snapshot, c.FallbackBaseMesh, c.CurrentMesh, c.Mesh.Vertices, c.Mesh.Faces, (CutFillAnalysisDefinition)analysis, c.SurfaceArea, c.ElevationMinZ, c.ElevationMaxZ, c.Build, c.ReferenceComparisonCache, c.ReferenceProjectionCache, c.ShouldCancel);

    public override IReadOnlyList<ResultRow> DescribeResult(AnalysisDefinition analysis, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return Array.Empty<ResultRow>();

        var cutFill = (CutFillAnalysisDefinition)analysis;
        var rows = new List<ResultRow>
        {
            ResultRow.Of("Cut / Fill / Net",
                $"{summary.CutVolume:F2} / {summary.FillVolume:F2} / {summary.NetVolume:F2}",
                "Current earthworks summary from the last build.")
        };

        if (cutFill.DrawsDeltaOutput)
        {
            string balance = summary.CutFillBalanceCurveCount > 0
                ? $"{summary.CutFillBalanceCurveCount:N0} curve(s)"
                : cutFill.ShowBalanceLine ? "None — no sign change" : "Off";
            rows.Add(ResultRow.Of(
                "Drawn",
                $"{summary.CutFillDeltaContourCount:N0} delta contour(s) · balance: {balance}",
                "Delta lines drawn on the last build. A balance line only exists where the " +
                "delta changes sign — a site that is all fill has none."));
        }

        return rows;
    }

    public override IReadOnlyList<AnalysisParam> Parameters { get; } = ComparisonParameters.Analysis().Concat(new[]
    {
        AnalysisParam.Sources(
            "Boundary", "Boundary",
            a => ((CutFillAnalysisDefinition)a).Boundary,
            RhinoObjectType.Curve),
        AnalysisParam.ColorRamp(
            "Colours the terrain preview by cut and fill depth. The range stays symmetric about zero, so unchanged ground sits mid-ramp."),
        AnalysisParam.Bool(
            "ShowBalanceLine", "Balance Line",
            a => ((CutFillAnalysisDefinition)a).ShowBalanceLine,
            (a, v) => ((CutFillAnalysisDefinition)a).ShowBalanceLine = v,
            "Draw the line where the delta crosses zero — where cut meets fill.",
            rebuildAfterCommit: true),
        AnalysisParam.Color(
            "BalanceLineColorArgb", "Balance Color",
            a => ((CutFillAnalysisDefinition)a).BalanceLineColorArgb,
            (a, v) => ((CutFillAnalysisDefinition)a).BalanceLineColorArgb = v,
            "Explicit display and bake colour for the balance line. Clear to take the colour from the layer its role routes to.",
            fallbackColor: (terrain, _) => AnalysisFormatting.ResolveLayerColorArgb(
                AnalysisFormatting.GetRoleLayerPath(terrain, LayerRole.BalanceLine)),
            defaultText: (terrain, _) => AnalysisFormatting.GetRoleColorText(terrain, LayerRole.BalanceLine),
            visibleWhen: a => ((CutFillAnalysisDefinition)a).ShowBalanceLine),
        AnalysisParam.Bool(
            "ShowDeltaContours", "Delta Contours",
            a => ((CutFillAnalysisDefinition)a).ShowDeltaContours,
            (a, v) => ((CutFillAnalysisDefinition)a).ShowDeltaContours = v,
            "Draw contours of the depth itself, so “cut deeper than 1 m” is a line rather than a shade.",
            rebuildAfterCommit: true),
        AnalysisParam.Number(
            "DeltaContourInterval", "Delta Interval",
            a => ((CutFillAnalysisDefinition)a).DeltaContourInterval,
            (a, v) => ((CutFillAnalysisDefinition)a).DeltaContourInterval = Math.Max(0.0, v),
            "Depth between delta contours. Levels step out from zero both ways, so 0.5 draws at ±0.5, ±1.0 and so on.",
            min: 0.0,
            unit: ParameterUnit.ModelLength,
            rebuildAfterCommit: true,
            visibleWhen: a => ((CutFillAnalysisDefinition)a).ShowDeltaContours),
        AnalysisParam.Color(
            "DeltaContourColorArgb", "Contour Color",
            a => ((CutFillAnalysisDefinition)a).DeltaContourColorArgb,
            (a, v) => ((CutFillAnalysisDefinition)a).DeltaContourColorArgb = v,
            "Explicit display and bake colour for the delta contours. Clear to take the colour from the layer its role routes to.",
            fallbackColor: (terrain, _) => AnalysisFormatting.ResolveLayerColorArgb(
                AnalysisFormatting.GetRoleLayerPath(terrain, LayerRole.CutFillContours)),
            defaultText: (terrain, _) => AnalysisFormatting.GetRoleColorText(terrain, LayerRole.CutFillContours),
            visibleWhen: a => ((CutFillAnalysisDefinition)a).ShowDeltaContours),
    }).ToArray();

    public override string? DescribeBlocker(TerrainDefinition terrain, AnalysisDefinition analysis)
    {
        // No reference is the normal case, not a missing input: cut/fill compares this terrain's initial
        // triangulation against the finished modifier stack, which is what "how much did my grading move"
        // means. It only has nothing to say when nothing has moved the ground.
        var cutFill = (CutFillAnalysisDefinition)analysis;
        if (AnalysisPrerequisites.DescribeMissingReference(ComparisonModes.Of(cutFill), cutFill.Reference.HasReferences, cutFill.ReferenceTerrainId.HasValue) is { } missing)
            return missing;
        return cutFill.Reference.HasReferences || cutFill.ReferenceTerrainId.HasValue ||
               AnalysisPrerequisites.HasElevationChangingModifier(terrain)
            ? null
            : AnalysisPrerequisites.NothingToCompareMessage;
    }

    public override string? DescribeBasis(TerrainDefinition terrain, AnalysisDefinition analysis)
    {
        var cutFill = (CutFillAnalysisDefinition)analysis;
        return AnalysisPrerequisites.DescribeBasis(cutFill.Reference.HasReferences || cutFill.ReferenceTerrainId.HasValue);
    }

}

internal sealed class WaterflowAnalysisDescriptor : AnalysisTypeDescriptor
{
    public override string Kind => "waterflow";

    public override string Summarize(TerrainDefinition terrain, AnalysisDefinition definition, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        var waterflow = (WaterflowAnalysisDefinition)definition;
        return summary != null
            ? $"{summary.GeneratedOutputCount} paths · {summary.WaterflowBoundaryCount} boundary"
            : $"{SummaryText.Sources(waterflow.Sources)} · downhill paths";
    }
    public override Type DefinitionType => typeof(WaterflowAnalysisDefinition);
    public override string TypeLabel => "Waterflow from Points";
    public override string MenuLabel => "Waterflow from Points";
    public override string IconLabel => "WF";
    public override int AccentArgb => unchecked((int)0xFF1565C0);
    public override string Subtitle => "Downhill paths from point sources";
    public override int SortOrder => 5;
    public override AnalysisDefinition Create() => new WaterflowAnalysisDefinition();

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnalysisDefinition analysis) =>
        TerrainBuildService.BuildWaterflowSummary(c.Snapshot, c.Mesh.Vertices, c.Mesh.VertexCount, c.Mesh.Faces, c.Mesh.FaceCount, (WaterflowAnalysisDefinition)analysis, c.Build, c.ShouldCancel);

    public override IReadOnlyList<ResultRow> DescribeResult(AnalysisDefinition analysis, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return new[] { ResultRow.RebuildRequired("Rebuild the terrain to generate waterflow paths.") };

        return new[]
        {
            ResultRow.Of(
                "Points / Paths",
                $"{summary.SampleSourceCount} point(s) -> {summary.GeneratedOutputCount} path(s)",
                "Waterflow paths traced from the point sources across the final terrain."),
            ResultRow.Of(
                "Ends",
                $"{summary.WaterflowBoundaryCount} boundary · {summary.WaterflowSinkCount} sink · {summary.WaterflowRejectedCount} outside",
                "How the point paths ended during the last terrain build.")
        };
    }

    public override IReadOnlyList<AnalysisParam> Parameters { get; } = new[]
    {
        AnalysisParam.Sources(
            "Sources", "Points",
            a => ((WaterflowAnalysisDefinition)a).Sources,
            RhinoObjectType.Point,
            "Point objects or layers used as waterflow starts."),
        // Design review Step 70: blank (the saved 0) reads No limit.
        AnalysisParam.OptionalNumber(
            "MaxLength", "Max Length",
            a => ((WaterflowAnalysisDefinition)a).MaxLength,
            (a, v) => ((WaterflowAnalysisDefinition)a).MaxLength = Math.Max(0.0, v),
            _ => 0.0,
            "Maximum plan length of each path. Blank (No limit) continues each path to the terrain edge or a local sink.",
            blankText: "No limit"),
        AnalysisParam.Color(
            "ColorArgb", "Color",
            a => ((WaterflowAnalysisDefinition)a).ColorArgb,
            (a, v) => ((WaterflowAnalysisDefinition)a).ColorArgb = v,
            "Explicit display and bake color for waterflow curves. Clear to take the colour from the layer its role routes to.",
            fallbackColor: (terrain, _) => AnalysisFormatting.ResolveLayerColorArgb(
                AnalysisFormatting.GetRoleLayerPath(terrain, LayerRole.Waterflow)),
            defaultText: (terrain, _) => AnalysisFormatting.GetRoleColorText(terrain, LayerRole.Waterflow)),
    };

    public override string? DescribeBlocker(TerrainDefinition terrain, AnalysisDefinition analysis)
    {
        var waterflow = (WaterflowAnalysisDefinition)analysis;
        return waterflow.Sources.HasReferences
            ? null
            : "Needs start points to trace from — set “Points” below.";
    }

}

/// <summary>
/// Catchments: which ground drains to which outlet.
/// </summary>
/// <remarks>
/// No <c>ColorRamp</c> row, and that is the point rather than an omission. A ramp maps a measurement onto
/// a continuum, so neighbouring colours mean neighbouring values; a catchment index means nothing of the
/// sort, and stretching a ramp across the basins would give the picture a relationship the data does not
/// have. Basins are coloured categorically instead, from <c>CategoricalPalette</c>. Waterflow is already
/// a card with no ramp, so a card without one is the existing shape, not a new one.
/// </remarks>
internal sealed class CatchmentAnalysisDescriptor : AnalysisTypeDescriptor
{
    public override string Kind => "catchment";
    public override Type DefinitionType => typeof(CatchmentAnalysisDefinition);
    public override string TypeLabel => "Catchments";
    public override string MenuLabel => "Catchments";
    public override string IconLabel => "CA";
    public override int AccentArgb => unchecked((int)0xFF00897B);
    public override string Subtitle => "Where water drains to";
    public override string? ActiveSubtitle => "Preview colors";
    public override int SortOrder => 6;
    public override AnalysisDefinition Create() => new CatchmentAnalysisDefinition();

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnalysisDefinition analysis) =>
        TerrainBuildService.BuildCatchmentSummary(c.Snapshot, c.Mesh.Vertices, c.Mesh.Faces, (CatchmentAnalysisDefinition)analysis, c.Build, c.BasinGraphCache, c.ShouldCancel);

    public override IReadOnlyList<ResultRow> DescribeResult(AnalysisDefinition analysis, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return new[] { ResultRow.RebuildRequired("Rebuild the terrain to resolve catchments.") };

        var catchment = (CatchmentAnalysisDefinition)analysis;
        var rows = new List<ResultRow>
        {
            ResultRow.Of(
                "Catchments",
                summary.CatchmentLargestArea is { } largest
                    ? $"{summary.CatchmentBasinCount:N0} · largest {format.Area(largest)}"
                    : $"{summary.CatchmentBasinCount:N0}",
                "Catchments resolved on the last build, after any small ones were merged. " +
                "Raise “Merge Below” if there are too many to read."),

            // Surfaced on this card deliberately: the routing already knows the terrain holds
            // water somewhere, and saying nothing until a ponding card exists would be withholding
            // the one thing here that indicates a mistake rather than describing the design.
            ResultRow.Of(
                "Closed depressions",
                summary.CatchmentSinkCount > 0
                    ? $"{summary.CatchmentSinkCount:N0} — water has nowhere to go"
                    : "None",
                "Catchments with no outlet. Water reaching one stays there, which is usually a " +
                "grading mistake rather than a design.")
        };

        if (catchment.ShowBoundaries || catchment.ShowFlowPaths)
        {
            rows.Add(ResultRow.Of(
                "Drawn",
                $"{summary.GeneratedOutputCount:N0} curve(s)",
                "Boundary and flow-path curves drawn on the last build."));
        }

        return rows;
    }

    public override IReadOnlyList<AnalysisParam> Parameters { get; } = new[]
    {
        AnalysisParam.Slope(
            "FlatSlopeThreshold", "Flat Below",
            a => ((CatchmentAnalysisDefinition)a).FlatSlopeThresholdDegrees,
            (a, v) => ((CatchmentAnalysisDefinition)a).FlatSlopeThresholdDegrees = v,
            "Ground flatter than this drains as one region rather than face by face. Raise it if a level " +
            "pad breaks up into slivers; lower it if two areas that drain differently are being merged.",
            rebuildAfterCommit: true),
        AnalysisParam.Number(
            "MinimumBasinArea", "Merge Below",
            a => ((CatchmentAnalysisDefinition)a).MinimumBasinAreaPercent,
            (a, v) => ((CatchmentAnalysisDefinition)a).MinimumBasinAreaPercent = Math.Clamp(v, 0.0, 100.0),
            "Catchments smaller than this share of the terrain are absorbed into the one they spill into. " +
            "A share rather than an area, so the same setting works on a plot and on a quarry. Zero keeps " +
            "every catchment, which on a survey means hundreds of slivers along the low edge.",
            min: 0.0,
            max: 100.0,
            decimalPlaces: 2,
            unit: ParameterUnit.Percent,
            rebuildAfterCommit: true),
        AnalysisParam.Bool(
            "ShowBoundaries", "Boundaries",
            a => ((CatchmentAnalysisDefinition)a).ShowBoundaries,
            (a, v) => ((CatchmentAnalysisDefinition)a).ShowBoundaries = v,
            "Draw each catchment's boundary as a closed polygon.",
            rebuildAfterCommit: true),
        AnalysisParam.Color(
            "BoundaryColorArgb", "Boundary Color",
            a => ((CatchmentAnalysisDefinition)a).BoundaryColorArgb,
            (a, v) => ((CatchmentAnalysisDefinition)a).BoundaryColorArgb = v,
            "Explicit display and bake colour for catchment boundaries. Clear to take the colour from the " +
            "layer its role routes to.",
            fallbackColor: (terrain, _) => AnalysisFormatting.ResolveLayerColorArgb(
                AnalysisFormatting.GetRoleLayerPath(terrain, LayerRole.Catchments)),
            defaultText: (terrain, _) => AnalysisFormatting.GetRoleColorText(terrain, LayerRole.Catchments),
            visibleWhen: a => ((CatchmentAnalysisDefinition)a).ShowBoundaries),
        AnalysisParam.Bool(
            "ShowFlowPaths", "Flow Paths",
            a => ((CatchmentAnalysisDefinition)a).ShowFlowPaths,
            (a, v) => ((CatchmentAnalysisDefinition)a).ShowFlowPaths = v,
            "Draw each catchment's longest flow path, from its high point down to its outlet.",
            rebuildAfterCommit: true),
        AnalysisParam.Color(
            "FlowPathColorArgb", "Path Color",
            a => ((CatchmentAnalysisDefinition)a).FlowPathColorArgb,
            (a, v) => ((CatchmentAnalysisDefinition)a).FlowPathColorArgb = v,
            "Explicit display and bake colour for catchment flow paths. Clear to take the colour from the " +
            "layer its role routes to.",
            fallbackColor: (terrain, _) => AnalysisFormatting.ResolveLayerColorArgb(
                AnalysisFormatting.GetRoleLayerPath(terrain, LayerRole.CatchmentFlowPaths)),
            defaultText: (terrain, _) => AnalysisFormatting.GetRoleColorText(terrain, LayerRole.CatchmentFlowPaths),
            visibleWhen: a => ((CatchmentAnalysisDefinition)a).ShowFlowPaths),
    };
}

/// <summary>
/// Ponding: the depressions the terrain holds water in, measured.
/// </summary>
/// <remarks>
/// This one carries a ramp, where its sibling <see cref="CatchmentAnalysisDescriptor"/> deliberately does
/// not. The difference is not arbitrary: ponded depth is a *measurement* on a continuum, so near values
/// should read as near colours and a legend naming the ends means something — everything a catchment
/// index is not.
/// </remarks>
internal sealed class PondingAnalysisDescriptor : AnalysisTypeDescriptor
{
    public override string Kind => "ponding";

    // Design review Step 69: the ponding figures are looked up now and then, so Results starts closed.
    public override bool ResultsExpandedByDefault => false;
    public override Type DefinitionType => typeof(PondingAnalysisDefinition);
    public override string TypeLabel => "Ponding";
    public override string MenuLabel => "Ponding";
    public override string IconLabel => "PD";
    public override int AccentArgb => unchecked((int)0xFFD32F2F);
    public override string Subtitle => "Where water stands";
    public override string? ActiveSubtitle => "Preview colors";
    public override int SortOrder => 7;
    public override AnalysisDefinition Create() => new PondingAnalysisDefinition();

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnalysisDefinition analysis) =>
        TerrainBuildService.BuildPondingSummary(c.Snapshot, c.Mesh.Vertices, c.Mesh.Faces, (PondingAnalysisDefinition)analysis, c.Build, c.BasinGraphCache, c.ShouldCancel);

    public override IReadOnlyList<ResultRow> DescribeResult(AnalysisDefinition analysis, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return new[] { ResultRow.RebuildRequired("Rebuild the terrain to check for standing water.") };

        // Phrased as an answer, not a count. "None" is the result people are looking for, and
        // it should read as reassurance rather than as an empty field.
        var rows = new List<ResultRow>
        {
            ResultRow.Of(
                "Standing water",
                summary.PondCount == 0
                    ? "None — everywhere drains"
                    : $"{summary.PondCount:N0} depression(s)",
                "Closed depressions deeper than “Ignore Below”. Water reaching one stays " +
                "there.")
        };

        if (summary.PondCount > 0)
        {
            rows.Add(ResultRow.Of(
                "Deepest / Volume",
                $"{format.Length(summary.PondMaxDepth ?? 0.0)} / {format.Volume(summary.PondTotalVolume ?? 0.0)}",
                "Deepest standing water, and the total held across every depression, from the " +
                "last build."));
            rows.Add(ResultRow.Of(
                "Wet area",
                format.Area(summary.PondTotalArea ?? 0.0),
                "Total water-surface area at the level each depression overflows at."));
        }

        return rows;
    }

    public override IReadOnlyList<AnalysisParam> Parameters { get; } = new[]
    {
        AnalysisParam.ColorRamp(
            "Colours the terrain preview by how deep the water stands. Ground that drains is left alone."),
        AnalysisParam.Number(
            "MinimumDepth", "Ignore Below",
            a => ((PondingAnalysisDefinition)a).MinimumDepth,
            (a, v) => ((PondingAnalysisDefinition)a).MinimumDepth = Math.Max(0.0, v),
            "Depressions shallower than this are not reported. A survey-derived surface always has a few " +
            "millimetres of dimple in it, and reporting those as ponds is how a useful check becomes one " +
            "nobody looks at.",
            min: 0.0,
            unit: ParameterUnit.ModelLength,
            rebuildAfterCommit: true),
        AnalysisParam.Slope(
            "FlatSlopeThreshold", "Flat Below",
            a => ((PondingAnalysisDefinition)a).FlatSlopeThresholdDegrees,
            (a, v) => ((PondingAnalysisDefinition)a).FlatSlopeThresholdDegrees = v,
            "Ground flatter than this drains as one region rather than face by face. Shared with the " +
            "Catchments card — set them alike and the terrain is only routed once.",
            rebuildAfterCommit: true),
        AnalysisParam.Bool(
            "ShowOutlines", "Shorelines",
            a => ((PondingAnalysisDefinition)a).ShowOutlines,
            (a, v) => ((PondingAnalysisDefinition)a).ShowOutlines = v,
            "Draw each pond's edge at the level it overflows at.",
            rebuildAfterCommit: true),
        AnalysisParam.Color(
            "OutlineColorArgb", "Shoreline Color",
            a => ((PondingAnalysisDefinition)a).OutlineColorArgb,
            (a, v) => ((PondingAnalysisDefinition)a).OutlineColorArgb = v,
            "Explicit display and bake colour for shorelines. Clear to take the colour from the layer its " +
            "role routes to.",
            fallbackColor: (terrain, _) => AnalysisFormatting.ResolveLayerColorArgb(
                AnalysisFormatting.GetRoleLayerPath(terrain, LayerRole.Ponding)),
            defaultText: (terrain, _) => AnalysisFormatting.GetRoleColorText(terrain, LayerRole.Ponding),
            visibleWhen: a => ((PondingAnalysisDefinition)a).ShowOutlines),
        AnalysisParam.Bool(
            "ShowSpillPoints", "Spill Points",
            a => ((PondingAnalysisDefinition)a).ShowSpillPoints,
            (a, v) => ((PondingAnalysisDefinition)a).ShowSpillPoints = v,
            "Mark where each pond overflows. That is where to cut a channel, so it is usually the first " +
            "thing wanted after finding the pond.",
            rebuildAfterCommit: true),
        AnalysisParam.Color(
            "SpillPointColorArgb", "Spill Color",
            a => ((PondingAnalysisDefinition)a).SpillPointColorArgb,
            (a, v) => ((PondingAnalysisDefinition)a).SpillPointColorArgb = v,
            "Explicit display and bake colour for spill markers. Clear to take the colour from the layer " +
            "its role routes to.",
            fallbackColor: (terrain, _) => AnalysisFormatting.ResolveLayerColorArgb(
                AnalysisFormatting.GetRoleLayerPath(terrain, LayerRole.PondingSpillPoints)),
            defaultText: (terrain, _) => AnalysisFormatting.GetRoleColorText(terrain, LayerRole.PondingSpillPoints),
            visibleWhen: a => ((PondingAnalysisDefinition)a).ShowSpillPoints),
    };
}

/// <summary>
/// Gradient compliance: accessibility gradient rules checked against a standard the project sets.
/// </summary>
/// <remarks>
/// No <c>ColorRamp</c> row, for the reason Catchments has none: the colours are verdicts (pass, reported,
/// failed), not positions on a continuum. The standard is a dropdown of presets that copies its limits
/// into the card, and every limit stays editable below it; see <see cref="GradientRuleSet"/>.
/// </remarks>
internal sealed class GradientComplianceAnalysisDescriptor : AnalysisTypeDescriptor
{
    public override string Kind => "gradient-compliance";
    public override Type DefinitionType => typeof(GradientComplianceAnalysisDefinition);
    public override bool ColoringReadsOtherGeometry => true;
    public override string TypeLabel => "Gradient Compliance";
    public override string MenuLabel => "Gradient Compliance";
    public override string IconLabel => "GC";
    public override int AccentArgb => unchecked((int)0xFF6A1B9A);
    public override string Subtitle => "Accessibility gradient rules";
    public override string? ActiveSubtitle => "Preview colors";
    public override int SortOrder => 8;
    public override AnalysisDefinition Create() => new GradientComplianceAnalysisDefinition();

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnalysisDefinition analysis) =>
        TerrainBuildService.BuildGradientComplianceSummary(c.Snapshot, c.Mesh, (GradientComplianceAnalysisDefinition)analysis, c.ShouldCancel);

    public override IReadOnlyList<ResultRow> DescribeResult(AnalysisDefinition analysis, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return new[] { ResultRow.RebuildRequired("Rebuild the terrain to check the level areas.") };

        var compliance = (GradientComplianceAnalysisDefinition)analysis;
        var rows = new List<ResultRow>();

        if (summary.LevelAreaCheckedArea is { } checkedArea &&
            summary.LevelAreaSteepestSlopeDegrees is { } steepestDegrees)
        {
            double exceeding = summary.LevelAreaExceedingArea ?? 0.0;
            string verdict = compliance.Rules.LevelAreaMode == GradientRuleMode.Warn ? "fails" : "over the limit";

            // Phrased as an answer, like Ponding's: "all within" is what people are looking for.
            rows.Add(ResultRow.Of(
                "Level Result",
                exceeding > 0.0
                    ? $"{format.Area(exceeding)} of {format.Area(checkedArea)} {verdict}"
                    : $"All {format.Area(checkedArea)} within the limit",
                "Plan area of level-area ground checked on the last build, and how much of it is " +
                "steeper than the limit when measured over “Measure Over”."));
            rows.Add(ResultRow.Of(
                "Level Steepest",
                format.SlopeDegrees(steepestDegrees),
                "The steepest averaged gradient found in any level area, in any direction."));
        }
        else if (summary.RouteCheckedArea == null)
        {
            rows.Add(ResultRow.Of(
                "Result",
                "None checked",
                "No terrain lies inside a closed level-area curve or a route corridor, or the rules are off."));
        }

        if (summary.RouteCheckedArea is { } routeArea &&
            summary.RouteSteepestRunningDegrees is { } runningDegrees &&
            summary.RouteSteepestCrossDegrees is { } crossDegrees)
        {
            double runningFails = summary.RouteRunningExceedingArea ?? 0.0;
            double crossFails = summary.RouteCrossExceedingArea ?? 0.0;
            string routeVerdict = compliance.Rules.RouteMode == GradientRuleMode.Warn ? "fail" : "over";
            rows.Add(ResultRow.Of(
                "Route Result",
                runningFails > 0.0 || crossFails > 0.0
                    ? $"{format.Area(runningFails)} running, {format.Area(crossFails)} cross {routeVerdict}, of {format.Area(routeArea)}"
                    : $"All {format.Area(routeArea)} within the limits",
                "Route corridor checked on the last build. Running slope past the ramp limit and cross " +
                "slope past the cross limit are counted separately; ground failing both counts in each. Ground " +
                "that is also a level area is counted here too, though the preview colours it by the " +
                "level-area rule."));
            rows.Add(ResultRow.Of(
                "Route Ramps",
                format.Area(summary.RouteRampArea ?? 0.0),
                "Route ground steeper than a walk but within the ramp limit. Allowed; stage three will " +
                "hold it to ramp rules on rise and landings."));
            rows.Add(ResultRow.Of(
                "Route Steepest",
                $"{format.SlopeDegrees(runningDegrees)} running, {format.SlopeDegrees(crossDegrees)} cross",
                "The steepest averaged running and cross slope found on any route."));
        }

        if (summary.RouteRunCount is { } runCount)
        {
            int failed = summary.RouteFailedRunCount ?? 0;
            int landings = summary.RouteLandingCount ?? 0;
            rows.Add(ResultRow.Of(
                "Route Runs",
                (failed > 0 ? $"{failed:N0} of {runCount:N0} runs too high or long" : $"All {runCount:N0} runs within limits") +
                $", {landings:N0} landing(s) found" +
                (summary.RouteLargestRunRise is { } rise ? $", largest rise {format.Length(rise)}" : string.Empty),
                "Each route is followed along its length and split at landings: level stretches at least " +
                "“Landing Min” long, shown teal. The walks and ramps between them are checked for rise " +
                "and going; a failing run shows in the failure colour along its whole length."));
        }

        return rows;
    }

    private static GradientRuleSet Rules(AnalysisDefinition analysis) =>
        ((GradientComplianceAnalysisDefinition)analysis).Rules;

    private static readonly IReadOnlyList<(string Key, string Label)> RuleModeOptions = new[]
    {
        (nameof(GradientRuleMode.Off), "Off"),
        (nameof(GradientRuleMode.Report), "Show"),
        (nameof(GradientRuleMode.Warn), "Warn"),
    };

    public override IReadOnlyList<AnalysisParam> Parameters { get; } = new[]
    {
        AnalysisParam.Choice(
            "Standard", "Standard",
            null,
            a => Rules(a).PresetKey ?? GradientRulePresets.CustomKey,
            (a, key) => ((GradientComplianceAnalysisDefinition)a).Rules = ApplyStandard(Rules(a), key),
            "The accessibility standard the limits below come from. Choosing one copies its limits into " +
            "this card, so a later plug-in update cannot change a project's verdict. Every limit stays " +
            "editable; an edited standard is marked as modified.",
            rebuildAfterCommit: true,
            optionsFor: a => StandardOptions(Rules(a))),
        AnalysisParam.Number(
            "MeasurementLength", "Measure Over",
            a => ((GradientComplianceAnalysisDefinition)a).MeasurementLength,
            (a, v) => ((GradientComplianceAnalysisDefinition)a).MeasurementLength = Math.Max(0.0, v),
            "The length the gradient is averaged over, like a level laid on the ground. Zero measures " +
            "each triangle alone, which fails survey-derived landings a level would pass. Not part of the " +
            "standard: none states one.",
            min: 0.0,
            unit: ParameterUnit.ModelLength),
        AnalysisParam.Slope(
            "LevelAreaMaxSlope", "Level Limit",
            a => Rules(a).LevelAreaMaxSlopeDegrees,
            (a, v) =>
            {
                Rules(a).LevelAreaMaxSlopeDegrees = v;
                GradientRulePresets.RefreshModified(Rules(a));
            },
            "The steepest a level area may be in any direction, and the slope below which a stretch of " +
            "route counts as a landing. Typed in any slope unit: 1:48, 2.08% and 1.19deg are the same limit.",
            rebuildAfterCommit: true,
            // Shown while either rule is on: with level areas off it still decides which stretches of a
            // route are landings, and a limit that steers the result must never be hidden.
            visibleWhen: a => Rules(a).LevelAreaMode != GradientRuleMode.Off || Rules(a).RouteMode != GradientRuleMode.Off),
        AnalysisParam.Section("levelAreas", "Level Areas", expanded: true),
        AnalysisParam.Sources(
            "LevelAreas", "Areas",
            a => ((GradientComplianceAnalysisDefinition)a).LevelAreas,
            RhinoObjectType.Curve,
            "Closed curves around landings, turning spaces and other areas that must be level in every " +
            "direction. A curve inside another makes a hole."),
        AnalysisParam.Choice(
            "LevelAreaMode", "Level Rule",
            RuleModeOptions,
            a => Rules(a).LevelAreaMode.ToString(),
            (a, key) =>
            {
                if (Enum.TryParse(key, out GradientRuleMode mode))
                {
                    Rules(a).LevelAreaMode = mode;
                    GradientRulePresets.RefreshModified(Rules(a));
                }
            },
            "Off ignores level areas. Show marks ground over the limit in amber, as information. Warn " +
            "shows it in red, as a failure.",
            rebuildAfterCommit: true),
        AnalysisParam.Section("routes", "Routes", expanded: true),
        AnalysisParam.Sources(
            "Routes", "Curves",
            a => ((GradientComplianceAnalysisDefinition)a).Routes,
            RhinoObjectType.Curve,
            "Curves along the centre of accessible routes. Slope along a route is its running slope and " +
            "is allowed up to the ramp limit; slope across it is cross slope. Drawing direction does not " +
            "matter."),
        AnalysisParam.Number(
            "RouteWidth", "Route Width",
            a => ((GradientComplianceAnalysisDefinition)a).RouteWidth,
            (a, v) => ((GradientComplianceAnalysisDefinition)a).RouteWidth = Math.Max(0.0, v),
            "Width of the corridor checked along each route, centred on the curve.",
            min: 0.0,
            unit: ParameterUnit.ModelLength,
            rebuildAfterCommit: true),
        AnalysisParam.Choice(
            "RouteMode", "Route Rule",
            RuleModeOptions,
            a => Rules(a).RouteMode.ToString(),
            (a, key) =>
            {
                if (Enum.TryParse(key, out GradientRuleMode mode))
                {
                    Rules(a).RouteMode = mode;
                    GradientRulePresets.RefreshModified(Rules(a));
                }
            },
            "Off ignores routes. Show marks running or cross slope over the limit in amber; Warn marks " +
            "it in red. Ramps within the limit show blue either way: allowed, but not a walk.",
            rebuildAfterCommit: true),
        // Design review Step 72: the route thresholds are set once from the standard, so they sit closed.
        AnalysisParam.Section("routeLimits", "Route Limits", visibleWhen: a => Rules(a).RouteMode != GradientRuleMode.Off),
        RouteSlope("WalkMaxSlope", "Walk Limit",
            r => r.WalkMaxSlopeDegrees, (r, v) => r.WalkMaxSlopeDegrees = v,
            "The steepest running slope that is still a walk. Steeper, up to the ramp limit, is a ramp."),
        RouteSlope("RampMaxSlope", "Ramp Limit",
            r => r.RampMaxSlopeDegrees, (r, v) => r.RampMaxSlopeDegrees = v,
            "The steepest running slope allowed at all. Steeper fails."),
        RouteSlope("CrossMaxSlope", "Cross Limit",
            r => r.CrossMaxSlopeDegrees, (r, v) => r.CrossMaxSlopeDegrees = v,
            "The steepest a route may fall across its direction of travel."),
        RouteLength("LandingMinLength", "Landing Min",
            r => r.LandingMinLength, (r, v) => r.LandingMinLength = v,
            "The shortest level stretch of a route that counts as a landing. Landings are found along the " +
            "routes, not drawn: a stretch within the level limit for at least this long. A shorter flat " +
            "does not end the run it sits in."),
        RouteLength("WalkMaxRise", "Walk Max Rise",
            r => r.WalkMaxRise, (r, v) => r.WalkMaxRise = v,
            "The most a walk may climb between landings. Zero means no limit, as under ADA."),
        RouteLength("RampMaxRise", "Ramp Max Rise",
            r => r.RampMaxRise, (r, v) => r.RampMaxRise = v,
            "The most a ramp run may climb between landings. Zero means no limit."),
        AnalysisParam.GoingTable(
            "RampGoingLimits", "Ramp Goings",
            "The longest ramp run allowed at each gradient: a ramp at this gradient or gentler may run up " +
            "to this far between landings. Leave the table empty for no going limit. With Interpolate on, " +
            "gradients between two rows get a going between theirs, as Approved Document M allows.",
            visibleWhen: a => Rules(a).RouteMode != GradientRuleMode.Off),
    };

    public override string? DescribeBlocker(TerrainDefinition terrain, AnalysisDefinition analysis)
    {
        var compliance = (GradientComplianceAnalysisDefinition)analysis;
        bool levelOn = compliance.Rules.LevelAreaMode != GradientRuleMode.Off;
        bool routesOn = compliance.Rules.RouteMode != GradientRuleMode.Off;
        if (!levelOn && !routesOn)
            return "Every rule is off — set “Level Rule” or “Route Rule” below.";

        return (levelOn && compliance.LevelAreas.HasReferences) || (routesOn && compliance.Routes.HasReferences)
            ? null
            : "Needs something to check — set “Level Areas” or “Routes” below.";
    }

    private static AnalysisParam RouteLength(
        string key,
        string label,
        Func<GradientRuleSet, double> get,
        Action<GradientRuleSet, double> set,
        string help) =>
        AnalysisParam.Number(
            key, label,
            a => get(Rules(a)),
            (a, v) =>
            {
                set(Rules(a), Math.Max(0.0, v));
                GradientRulePresets.RefreshModified(Rules(a));
            },
            help,
            min: 0.0,
            unit: ParameterUnit.ModelLength,
            rebuildAfterCommit: true,
            visibleWhen: a => Rules(a).RouteMode != GradientRuleMode.Off);

    private static AnalysisParam RouteSlope(
        string key,
        string label,
        Func<GradientRuleSet, double> get,
        Action<GradientRuleSet, double> set,
        string help) =>
        AnalysisParam.Slope(
            key, label,
            a => get(Rules(a)),
            (a, v) =>
            {
                set(Rules(a), v);
                GradientRulePresets.RefreshModified(Rules(a));
            },
            help,
            rebuildAfterCommit: true,
            visibleWhen: a => Rules(a).RouteMode != GradientRuleMode.Off);


    public override string? DescribeBasis(TerrainDefinition terrain, AnalysisDefinition analysis)
    {
        GradientRuleSet rules = Rules(analysis);
        GradientRulePresets.Preset? preset = GradientRulePresets.Find(rules.PresetKey);
        if (preset == null)
            return "Custom limits, not taken from a built-in standard.";

        return rules.IsModified
            ? $"Based on {preset.Source} Edited since."
            : preset.Source;
    }

    private static IReadOnlyList<(string Key, string Label)> StandardOptions(GradientRuleSet rules)
    {
        var options = new List<(string Key, string Label)>(GradientRulePresets.All.Count + 1);
        foreach (GradientRulePresets.Preset preset in GradientRulePresets.All)
        {
            bool edited = rules.IsModified && string.Equals(rules.PresetKey, preset.Key, StringComparison.Ordinal);
            options.Add((preset.Key, edited ? $"{preset.Label} (modified)" : preset.Label));
        }

        options.Add((GradientRulePresets.CustomKey, "Custom"));
        return options;
    }

    /// <summary>
    /// Choosing a preset replaces every limit with the preset's. Choosing Custom keeps the current limits
    /// and drops their provenance: the numbers the user sees stay put, they just stop claiming a source.
    /// </summary>
    internal static GradientRuleSet ApplyStandard(GradientRuleSet current, string? key)
    {
        GradientRulePresets.Preset? preset = GradientRulePresets.Find(key);
        if (preset != null)
            return GradientRulePresets.CreateScaled(preset, current.ModelUnitsPerMeter);

        GradientRuleSet custom = current.Clone();
        custom.PresetKey = null;
        custom.IsModified = false;
        return custom;
    }
}

/// <summary>
/// Curvature and landform: convex, planar and concave ground, measured at a landform size. See Core
/// <c>CurvatureAnalyzer</c> and <c>LandformClassifier</c>.
/// </summary>
/// <remarks>
/// The ramp row only shows in Curvature mode: in Landforms mode the colours are classes, not positions on
/// a continuum, for the reason Gradient Compliance has no ramp. "Landform Size" rather than "feature size"
/// on the card, because "feature" is retired from user-facing text (it used to mean a kept edge).
/// </remarks>
internal sealed class CurvatureAnalysisDescriptor : AnalysisTypeDescriptor
{
    public override string Kind => "curvature";
    public override Type DefinitionType => typeof(CurvatureAnalysisDefinition);
    public override string TypeLabel => "Curvature";
    public override string MenuLabel => "Curvature / Landform";
    public override string IconLabel => "CV";
    public override int AccentArgb => unchecked((int)0xFFAD1457);
    public override string Subtitle => "Convex, planar, concave";
    public override string? ActiveSubtitle => "Preview colors";
    public override int SortOrder => 9;
    public override AnalysisDefinition Create() => new CurvatureAnalysisDefinition();

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnalysisDefinition analysis) =>
        TerrainBuildService.BuildCurvatureSummary(c.Mesh, (CurvatureAnalysisDefinition)analysis, c.SurfaceArea, c.ShouldCancel);

    public override IReadOnlyList<ResultRow> DescribeResult(AnalysisDefinition analysis, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return Array.Empty<ResultRow>();

        if (summary.LandformMeasuredArea is not { } measured || summary.LandformClassShares is not { } shares)
        {
            return new[]
            {
                ResultRow.Of(
                    "Landforms",
                    "None measured",
                    "Too few points to fit a surface anywhere: the terrain needs a few triangles in every direction.")
            };
        }

        // Auto's resolved size shows greyed in the Landform Size box itself (InheritedValueFromTerrain).
        var rows = new List<ResultRow>();

        var lines = new List<string>();
        foreach (LandformClass landform in LandformClassifier.All)
        {
            int index = (int)landform;
            double share = index < shares.Length ? shares[index] : 0.0;
            if (share <= 0.0)
                continue;

            lines.Add($"{LandformClassifier.NameOf(landform)}: {share:P0} ({format.Area(share * measured)})");
        }

        rows.Add(ResultRow.Summary(
            "Landforms",
            string.Join(Environment.NewLine, lines),
            "Plan area of each landform on the last build, at this card's landform size and flatness tolerance. " +
            "Click into the field to select and copy values."));
        return rows;
    }

    private static CurvatureAnalysisDefinition Curvature(AnalysisDefinition analysis) => (CurvatureAnalysisDefinition)analysis;

    /// <summary>The size the last build resolved Auto to, for the greyed placeholder; 0 before any build.</summary>
    private static double ResolvedLandformSize(TerrainDefinition terrain, AnalysisDefinition analysis) =>
        terrain.LastAnalysisResults.FirstOrDefault(summary => summary.AnalysisId == analysis.Id)?.LandformSize ?? 0.0;

    private static readonly IReadOnlyList<(string Key, string Label)> DisplayOptions = new[]
    {
        (nameof(CurvatureDisplay.Landforms), "Landforms"),
        (nameof(CurvatureDisplay.Curvature), "Curvature"),
    };

    private static readonly IReadOnlyList<(string Key, string Label)> MeasureOptions = new[]
    {
        (nameof(CurvatureMeasure.Mean), "Mean"),
        (nameof(CurvatureMeasure.Profile), "Along"),
        (nameof(CurvatureMeasure.Plan), "Across"),
    };

    public override IReadOnlyList<AnalysisParam> Parameters { get; } = new[]
    {
        AnalysisParam.Choice(
            "Display", "Show",
            DisplayOptions,
            a => Curvature(a).Display.ToString(),
            (a, key) =>
            {
                if (Enum.TryParse(key, out CurvatureDisplay display))
                    Curvature(a).Display = display;
            },
            "Landforms colours each face convex, planar or concave. Curvature colours it by how " +
            "sharply it bends, convex warm and concave cool. Both read the same measurement, so switching " +
            "recolours without measuring again.",
            refreshOnly: true,
            fullRow: true),
        AnalysisParam.ColorKey(
            "LandformKey", "Key",
            _ => LandformClassifier.All
                .Select(landform =>
                {
                    var (r, g, b) = LandformClassifier.ColorOf(landform);
                    return (unchecked((int)0xFF000000) | (r << 16) | (g << 8) | b, LandformClassifier.NameOf(landform));
                })
                .ToList(),
            "The colour each landform is drawn in on the terrain.",
            visibleWhen: a => Curvature(a).Display == CurvatureDisplay.Landforms),
        AnalysisParam.Choice(
            "Measure", "Measure",
            MeasureOptions,
            a => Curvature(a).Measure.ToString(),
            (a, key) =>
            {
                if (Enum.TryParse(key, out CurvatureMeasure measure))
                    Curvature(a).Measure = measure;
            },
            "Mean is how the ground bends overall. Along is the bend down the fall line: positive where a " +
            "slope steepens over an edge, negative where it eases out at the foot. Across is the bend across " +
            "the fall line: positive on ridges and spurs that shed water, negative in valleys that gather it.",
            refreshOnly: true,
            optionHelp: new Dictionary<string, string>
            {
                // Design review Step 73: tooltips explain the direction of each measure.
                [nameof(CurvatureMeasure.Mean)] = "How the ground bends overall.",
                [nameof(CurvatureMeasure.Profile)] = "The bend down the fall line: positive where a slope steepens over an edge, negative where it eases out at the foot.",
                [nameof(CurvatureMeasure.Plan)] = "The bend across the fall line: positive on ridges and spurs that shed water, negative in valleys that gather it.",
            },
            visibleWhen: a => Curvature(a).Display == CurvatureDisplay.Curvature),
        AnalysisParam.ColorRamp(
            "Colours the terrain by curvature in 1/model-unit, convex positive. The range is symmetric about " +
            "zero, so the middle colour is straight ground.",
            visibleWhen: a => Curvature(a).Display == CurvatureDisplay.Curvature),
        AnalysisParam.OptionalNumber(
            "FeatureSize", "Landform Size",
            a => Curvature(a).FeatureSize,
            (a, v) => Curvature(a).FeatureSize = Math.Max(0.0, v),
            _ => 0.0,
            "The radius the surface is measured over. Landforms about this size and larger are what the map " +
            "shows; smaller surface detail averages away. A 0.3 m hump on a mound shows at a 0.5 m size and " +
            "is gone at 10 m. Below the survey spacing it measures at the spacing. Blank is Auto: a tenth of " +
            "the shorter side of the terrain's plan, rounded to 1, 2, 2.5 or 5 (20 m on a 200 m site), shown " +
            "greyed once the terrain has built. Type a size to override it; clear the box to return to Auto.",
            unit: ParameterUnit.ModelLength,
            inheritedValueFromTerrain: ResolvedLandformSize),
        AnalysisParam.Number(
            "FlatnessTolerance", "Flatness Tolerance",
            a => Curvature(a).FlatnessTolerance,
            (a, v) => Curvature(a).FlatnessTolerance = Math.Max(0.0, v),
            "Ground within this height of flat across one landform size counts as planar. Ground that " +
            "bulges up more is convex, ground that dips down more is concave. It follows the landform " +
            "size, so the same tolerance means the same at any size.",
            min: 0.0,
            unit: ParameterUnit.ModelLength),
    };

    public override string? DescribeBasis(TerrainDefinition terrain, AnalysisDefinition analysis) =>
        Curvature(analysis).Display == CurvatureDisplay.Curvature
            ? "Convex is positive and concave negative, in 1/model-unit."
            : null;
}
