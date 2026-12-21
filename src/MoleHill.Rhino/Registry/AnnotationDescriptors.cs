using MoleHill.Core.Analysis;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Services;
using AnnotationParam = MoleHill.Rhino.Registry.ParameterDescriptor<MoleHill.Rhino.Model.AnnotationDefinition>;
using RhinoObjectType = Rhino.DocObjects.ObjectType;

namespace MoleHill.Rhino.Registry;

// One descriptor per concrete annotation type — content that describes the terrain (contours, spot
// labels, callouts, sections). Grouped in a single file for brevity; reflection discovery in
// AnnotationTypeRegistry treats each class independently. Discriminators are unchanged from when these
// types lived in the analysis family, so saved documents still load.
//
// Parameters cover every field the schema card builder can express; anything left out here (summaries,
// the insertion-origin picker) stays in the panel's bespoke before/after hooks (MoleHillPanel.Annotations.cs).

internal static class AnnotationParameterCatalog
{
    /// <summary>
    /// Where a section card's laid-out drawing goes (design review Step 26). A picked point places it with
    /// world X/Z axes; clearing hands placement back to the builder, beside the terrain.
    /// </summary>
    public static AnnotationParam SectionInsertionPoint() => AnnotationParam.InsertionPoint(
        "InsertionPoint",
        a =>
        {
            var section = (TerrainSectionAnnotationDefinitionBase)a;
            return (section.HasInsertionPlane, section.InsertionOriginX, section.InsertionOriginY, section.InsertionOriginZ);
        },
        (a, point) =>
        {
            var section = (TerrainSectionAnnotationDefinitionBase)a;
            section.HasInsertionPlane = point.HasValue;
            if (point is not { } p)
                return;

            (section.InsertionOriginX, section.InsertionOriginY, section.InsertionOriginZ) = (p.X, p.Y, p.Z);
            (section.InsertionXAxisX, section.InsertionXAxisY, section.InsertionXAxisZ) = (1.0, 0.0, 0.0);
            (section.InsertionYAxisX, section.InsertionYAxisY, section.InsertionYAxisZ) = (0.0, 1.0, 0.0);
        },
        "Where the laid-out section is drawn. Pick a point, or leave it to sit beside the terrain.");

    /// <summary>Key of the <see cref="TextSize"/> placeholder.</summary>
    public const string TextSizeKey = "textSize";

    /// <summary>
    /// Where the card's Text Size readout goes: a placeholder the panel fills with the style-derived size
    /// (it needs the document's annotation style, which a definition alone cannot read). A card that
    /// declares it puts the readout with the settings it belongs to (labels, Appearance); one that does
    /// not gets it after its rows.
    /// </summary>
    public static AnnotationParam TextSize(Func<AnnotationDefinition, bool>? visibleWhen = null) =>
        AnnotationParam.ReadOnly(TextSizeKey, "Text Size", _ => string.Empty, visibleWhen: visibleWhen);

    public static readonly IReadOnlyList<(string Key, string Label)> SlopeUnitOptions = new[]
    {
        (AnalysisFormatting.GetSlopeUnitKey(SlopeAnalyzer.SlopeUnit.Percent), "Percent"),
        (AnalysisFormatting.GetSlopeUnitKey(SlopeAnalyzer.SlopeUnit.Promille), "Promille"),
        (AnalysisFormatting.GetSlopeUnitKey(SlopeAnalyzer.SlopeUnit.Ratio), "Ratio"),
        (AnalysisFormatting.GetSlopeUnitKey(SlopeAnalyzer.SlopeUnit.Degrees), "Degrees"),
    };

    /// <summary>
    /// The vertical scale row, shared by every section type. Landform sections are read for a metre or two
    /// of relief across a hundred of length, so at true scale the interesting part collapses to a hairline;
    /// exaggerating the vertical is how the drawing is made readable, and it belongs on all three section
    /// types rather than two of them.
    /// </summary>
    public static AnnotationParam VerticalExaggeration() =>
        AnnotationParam.Number(
            "VerticalExaggeration", "Vertical Scale",
            a => ((TerrainSectionAnnotationDefinitionBase)a).VerticalExaggeration,
            (a, v) => ((TerrainSectionAnnotationDefinitionBase)a).VerticalExaggeration = Math.Max(0.1, v),
            "Vertical scale relative to horizontal. 1 draws the section true to shape; 5 or 10 stretches " +
            "elevations so gentle ground reads. Affects the drawing only, never the terrain.",
            min: 0.1,
            decimalPlaces: 2);

    /// <summary>The labelling rows every section type shares, appended after its own rows.</summary>
    public static AnnotationParam[] SectionLabelling() => new[]
    {
        AnnotationParam.Bool(
            "ShowElevationLabels", "Elevation Labels",
            a => ((TerrainSectionAnnotationDefinitionBase)a).ShowElevationLabels,
            (a, v) => ((TerrainSectionAnnotationDefinitionBase)a).ShowElevationLabels = v,
            "Label real elevations up the left edge of each section, one per elevation grid step " +
            "(the grid interval, or an automatic one when that is 0)."),
        AnnotationParam.Bool(
            "ShowSectionTitle", "Section Title",
            a => ((TerrainSectionAnnotationDefinitionBase)a).ShowSectionTitle,
            (a, v) => ((TerrainSectionAnnotationDefinitionBase)a).ShowSectionTitle = v,
            "Print a title beneath each section: its mark (A-A', B-B', ...) or, for cross-sections, its station."),
        AnnotationParam.Bool(
            "ShowPlanLabels", "Section Marks",
            a => ((TerrainSectionAnnotationDefinitionBase)a).ShowPlanLabels,
            (a, v) => ((TerrainSectionAnnotationDefinitionBase)a).ShowPlanLabels = v,
            "Mark each section in plan: A and A' at the ends of the cut line, or the station beside each " +
            "cross-section's cut.",
            labelFor: a => a is CrossSectionStationAnnotationDefinition ? "Station Labels" : "Section Marks"),
    };

    public static AnnotationParam SlopeUnitChoice(string help) =>
        AnnotationParam.Choice(
            "Unit", "Units", SlopeUnitOptions,
            a => AnalysisFormatting.GetSlopeUnitKey(GetUnit(a)),
            (a, v) => SetUnit(a, AnalysisFormatting.ParseSlopeUnit(v ?? "percent")),
            help);

    private static SlopeAnalyzer.SlopeUnit GetUnit(AnnotationDefinition a) => a switch
    {
        SpotSlopeAnnotationDefinition d => d.Unit,
        ReportTableAnnotationDefinition d => d.Unit,
        _ => SlopeAnalyzer.SlopeUnit.Percent
    };

    private static void SetUnit(AnnotationDefinition a, SlopeAnalyzer.SlopeUnit unit)
    {
        switch (a)
        {
            case SpotSlopeAnnotationDefinition d: d.Unit = unit; break;
            case ReportTableAnnotationDefinition d: d.Unit = unit; break;
        }
    }

    /// <summary>The shared tail of the spot label cards, all inside Label Settings: block, decimals,
    /// prefix/suffix, block scale, colour and the style-derived text size.</summary>
    public static IEnumerable<AnnotationParam> BlockAttributeTail<TAnalysis>(MarkerBlockTemplate template, string formatHelp)
        where TAnalysis : BlockAttributeAnnotationDefinition
    {
        yield return AnnotationParam.BlockPicker(
            "BlockDefinitionName", "Block",
            a => ((TAnalysis)a).BlockDefinitionName,
            (a, v) => ((TAnalysis)a).BlockDefinitionName = string.IsNullOrWhiteSpace(v) ? null : v.Trim(),
            template,
            "The block drawn at each label. Leave on the built-in block, pick any block in this document, " +
            "or copy the built-in one to make your own and edit it with Rhino's block editor.");
        yield return AnnotationParam.Choice(
            "ValueFormat", "Decimals", null,
            a => ((TAnalysis)a).ValueFormat,
            (a, v) => ((TAnalysis)a).ValueFormat = v ?? "F1",
            formatHelp,
            optionsFor: a => AnalysisFormatting.GetValueFormatOptions(((TAnalysis)a).ValueFormat));
        yield return AnnotationParam.Text(
            "AttributePrefix", "Prefix",
            a => ((TAnalysis)a).AttributePrefix,
            (a, v) => ((TAnalysis)a).AttributePrefix = v ?? string.Empty,
            "Text prepended to the formatted value when filling the DISPLAY block attribute.",
            trim: false);
        yield return AnnotationParam.Text(
            "AttributeSuffix", "Suffix",
            a => ((TAnalysis)a).AttributeSuffix,
            (a, v) => ((TAnalysis)a).AttributeSuffix = v ?? string.Empty,
            "Text appended after the formatted value and unit when filling the DISPLAY block attribute.",
            trim: false);
        yield return AnnotationParam.Number(
            "BlockScale", "Block Scale",
            a => ((TAnalysis)a).BlockScale,
            (a, v) => ((TAnalysis)a).BlockScale = v,
            "Scale factor for inserted annotation blocks.",
            min: 0.01);
        yield return AnnotationParam.Color(
            "ColorArgb", "Color",
            a => ((TAnalysis)a).ColorArgb,
            (a, v) => ((TAnalysis)a).ColorArgb = v,
            "Explicit display and bake color for generated annotation blocks. Clear to take the colour from the layer its role routes to.",
            fallbackColor: (terrain, _) => AnalysisFormatting.ResolveLayerColorArgb(
                AnalysisFormatting.GetRoleLayerPath(terrain, LayerRole.Markers)),
            defaultText: (terrain, _) => AnalysisFormatting.GetRoleColorText(terrain, LayerRole.Markers));
        // Declared here so it lands inside the card's Label Settings with the rest of the label's look;
        // undeclared, the panel appends it after every section.
        yield return TextSize();
    }
}

internal sealed class ContourAnnotationDescriptor : AnnotationTypeDescriptor
{
    public override string Kind => "contour";

    public override string Summarize(TerrainDefinition terrain, AnnotationDefinition definition, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        var contour = (ContourAnnotationDefinition)definition;
        return summary != null
            ? $"{summary.ContourCurveCount} curves · {contour.Interval:G4} @ {contour.StartZ:G4}"
            : $"{contour.Interval:G4} every · start {contour.StartZ:G4}";
    }
    public override Type DefinitionType => typeof(ContourAnnotationDefinition);
    public override string TypeLabel => "Contours";
    public override string MenuLabel => "Contours";
    public override string IconLabel => "CT";
    public override string? IconName => "AnContour";
    public override int AccentArgb => unchecked((int)0xFF00796B);
    public override string Subtitle => "Contour lines at fixed intervals";
    public override int SortOrder => 0;
    public override AnnotationDefinition Create() => new ContourAnnotationDefinition();

    public override bool DrawsText(AnnotationDefinition annotation) =>
        ((ContourAnnotationDefinition)annotation).ShowLabels;

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnnotationDefinition annotation) =>
        TerrainBuildService.BuildContourSummary(c.Terrain, c.CurrentMesh, (ContourAnnotationDefinition)annotation, c.ElevationMinZ, c.ElevationMaxZ, c.Snapshot.ModelAbsoluteTolerance, c.Build, c.Snapshot.AnnotationStyle, c.Snapshot.LayerRoles);

    public override IReadOnlyList<ResultRow> DescribeResult(AnnotationDefinition annotation, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return new[] { ResultRow.RebuildRequired("Rebuild the terrain to generate contour curves.") };

        return new[]
        {
            ResultRow.Of(
                "Curves",
                $"{summary.ContourCurveCount} curve(s) across {summary.ContourLevelCount} level(s)",
                "Contour output generated from the last terrain build."),
            ResultRow.Of(
                "Levels",
                summary.ContourLevelCount > 0
                    ? $"{summary.ContourFirstLevel:G4} to {summary.ContourLastLevel:G4}"
                    : "No contour levels intersected the terrain",
                "First and last contour elevations emitted by the last build.")
        };
    }

    public override IReadOnlyList<AnnotationParam> Parameters { get; } = new[]
    {
        AnnotationParam.Number(
            "Interval", "Interval",
            a => ((ContourAnnotationDefinition)a).Interval,
            (a, v) => ((ContourAnnotationDefinition)a).Interval = Math.Max(double.Epsilon, v),
            "Vertical spacing between generated contour levels.",
            min: 0.0, incrementalCommit: true),
        AnnotationParam.Number(
            "StartZ", "Base Elevation",
            a => ((ContourAnnotationDefinition)a).StartZ,
            (a, v) => ((ContourAnnotationDefinition)a).StartZ = v,
            "The reference elevation the contour levels are stepped from: a level falls on it and every Interval above and below. Not a lower cutoff; levels continue below it.",
            min: null, incrementalCommit: true),
        AnnotationParam.Number(
            "MajorEveryNth", "Major Every",
            a => ((ContourAnnotationDefinition)a).MajorEveryNth,
            (a, v) => ((ContourAnnotationDefinition)a).MajorEveryNth = Math.Max(1, (int)Math.Round(v)),
            "How often a level is major (index): 5 makes every fifth contour level major, the usual survey convention; 1 makes every contour major.",
            min: 1, decimalPlaces: 0, incrementalCommit: true),
        AnnotationParam.Bool(
            "ShowLabels", "Label Contours",
            a => ((ContourAnnotationDefinition)a).ShowLabels,
            (a, v) => ((ContourAnnotationDefinition)a).ShowLabels = v,
            "Place elevation text along generated contour curves.",
            incrementalCommit: true),
        AnnotationParam.Number(
            "LabelInterval", "Label Interval",
            a => ((ContourAnnotationDefinition)a).LabelInterval,
            (a, v) => ((ContourAnnotationDefinition)a).LabelInterval = Math.Max(0.0, v),
            "Distance along each contour between repeated labels. 0 places one label per contour curve.",
            min: 0.0, incrementalCommit: true,
            visibleWhen: a => ((ContourAnnotationDefinition)a).ShowLabels),
        AnnotationParam.Number(
            "LabelEveryNth", "Label Every",
            a => ((ContourAnnotationDefinition)a).LabelEveryNth,
            (a, v) => ((ContourAnnotationDefinition)a).LabelEveryNth = Math.Max(1, (int)Math.Round(v)),
            "How often a level is labelled: 5 labels every fifth contour level; 1 labels every level.",
            min: 1, decimalPlaces: 0, incrementalCommit: true,
            visibleWhen: a => ((ContourAnnotationDefinition)a).ShowLabels),
        AnnotationParam.Choice(
            "LabelFormat", "Label Decimals", null,
            a => ((ContourAnnotationDefinition)a).LabelFormat,
            (a, v) => ((ContourAnnotationDefinition)a).LabelFormat = v ?? "F2",
            "Number of decimal places shown in contour elevation labels.",
            incrementalCommit: true,
            visibleWhen: a => ((ContourAnnotationDefinition)a).ShowLabels,
            optionsFor: a => AnalysisFormatting.GetValueFormatOptions(((ContourAnnotationDefinition)a).LabelFormat)),
        AnnotationParameterCatalog.TextSize(a => ((ContourAnnotationDefinition)a).ShowLabels),
        // Design review UI-R4: appearance is set once and then left, so it sits closed below the labels.
        AnnotationParam.Section("appearance", "Appearance"),
        AnnotationParam.Color(
            "ColorArgb", "Color",
            a => ((ContourAnnotationDefinition)a).ColorArgb,
            (a, v) => ((ContourAnnotationDefinition)a).ColorArgb = v,
            "Explicit display and bake color for generated contour curves. Clear to take the colour from the layer its role routes to.",
            fallbackColor: (terrain, _) => AnalysisFormatting.ResolveLayerColorArgb(
                AnalysisFormatting.GetRoleLayerPath(terrain, LayerRole.Contours)),
            defaultText: (terrain, _) => AnalysisFormatting.GetRoleColorText(terrain, LayerRole.Contours),
            incrementalCommit: true),
        AnnotationParam.Bool(
            "SeparateMajorMinorLayers", "Separate Layers",
            a => ((ContourAnnotationDefinition)a).SeparateMajorMinorLayers,
            (a, v) => ((ContourAnnotationDefinition)a).SeparateMajorMinorLayers = v,
            "Send major and minor contours to separate Contours::Major and Contours::Minor sublayers so print width and linetype are controlled per layer in Rhino.",
            incrementalCommit: true),
    };
}

/// <summary>
/// Rows and wording shared by Spot Heights and Spot Slope (design review Steps 34-36): one full-width
/// Points / Curves / Grid choice, then the active placement's sources and spacing, then the label
/// settings closed below them.
/// </summary>
internal static class SpotLabelCatalog
{
    private static readonly IReadOnlyList<(string Key, string Label)> PlacementOptions = new[]
    {
        ("points", "Points"),
        ("curves", "Curves"),
        ("grid", "Grid"),
    };

    private static SpotLabelAnnotationDefinition Spot(AnnotationDefinition a) => (SpotLabelAnnotationDefinition)a;

    private static bool Is(AnnotationDefinition a, SpotPlacement placement) => Spot(a).Placement == placement;

    public static AnnotationParam[] PlacementRows(string measured, string pointsHelp) => new[]
    {
        AnnotationParam.Choice(
            "Placement", "Placement", PlacementOptions,
            a => PlacementOptions[(int)Spot(a).Placement].Key,
            (a, v) => Spot(a).Placement = v switch
            {
                "curves" => SpotPlacement.Curves,
                "grid" => SpotPlacement.Grid,
                _ => SpotPlacement.Points,
            },
            $"Where the {measured} labels go. Each placement keeps its own sources, so switching back finds them again.",
            optionHelp: new Dictionary<string, string>
            {
                ["points"] = "At picked points, and at the edit points of picked curves.",
                ["curves"] = "At regular stations along picked curves.",
                ["grid"] = "On a regular plan grid, inside closed boundaries or across the whole terrain.",
            },
            fullRow: true),
        AnnotationParam.Sources(
            "Sources", "Points",
            a => Spot(a).Sources,
            RhinoObjectType.Point | RhinoObjectType.Curve,
            pointsHelp,
            visibleWhen: a => Is(a, SpotPlacement.Points)),
        AnnotationParam.Sources(
            "CurveSources", "Curves",
            a => Spot(a).CurveSources,
            RhinoObjectType.Curve,
            $"Curves sampled at regular stations for {measured} labels.",
            visibleWhen: a => Is(a, SpotPlacement.Curves)),
        AnnotationParam.Number(
            "Interval", "Interval",
            a => Spot(a).Interval,
            (a, v) => Spot(a).Interval = Math.Max(double.Epsilon, v),
            "Distance along each curve between stations.",
            min: 0.0,
            visibleWhen: a => Is(a, SpotPlacement.Curves)),
        AnnotationParam.Sources(
            "Boundaries", "Boundaries",
            a => Spot(a).Boundaries,
            RhinoObjectType.Curve,
            "Closed plan curves limiting the grid. Leave empty to cover the whole terrain.",
            visibleWhen: a => Is(a, SpotPlacement.Grid)),
        AnnotationParam.Number(
            "GridSpacing", "Grid Spacing",
            a => Spot(a).GridSpacing,
            (a, v) => Spot(a).GridSpacing = Math.Max(double.Epsilon, v),
            "Distance between grid nodes. Smaller spacing gives more labels.",
            min: 0.0,
            visibleWhen: a => Is(a, SpotPlacement.Grid)),
    };

    /// <summary>The card's line before a build: what it reads, and how densely.</summary>
    public static string Placed(SpotLabelAnnotationDefinition spot) => spot.Placement switch
    {
        SpotPlacement.Curves => SummaryText.Join(SummaryText.Sources(spot.CurveSources), $"every {spot.Interval:G4}"),
        SpotPlacement.Grid => SummaryText.Join(
            spot.Boundaries.HasReferences ? SummaryText.Sources(spot.Boundaries) : "whole terrain",
            $"{spot.GridSpacing:G4} grid"),
        _ => SummaryText.Sources(spot.Sources),
    };

    /// <summary>The first Results row: what resolved, and how many labels it made.</summary>
    public static ResultRow SourcesRow(SpotLabelAnnotationDefinition spot, TerrainAnalysisSummary summary)
    {
        int sources = summary.SampleSourceCount;
        int labels = summary.GeneratedOutputCount;
        return spot.Placement switch
        {
            SpotPlacement.Curves => ResultRow.Of(
                "Curves / Labels", $"{sources} curve(s) -> {labels} label(s)",
                "Curves resolved and labels placed by the last build."),
            SpotPlacement.Grid => ResultRow.Of(
                "Grid / Labels",
                sources > 0 ? $"{sources} boundary(ies) -> {labels} label(s)" : $"Whole terrain -> {labels} label(s)",
                "Boundaries resolved and grid labels placed by the last build."),
            _ => ResultRow.Of(
                "Points / Labels", $"{sources} source(s) -> {labels} label(s)",
                "Points and curves resolved and labels placed by the last build."),
        };
    }

    public static AnnotationParam LabelSettings() => AnnotationParam.Section("labels", "Label Settings");
}

internal sealed class SpotHeightsAnnotationDescriptor : AnnotationTypeDescriptor
{
    public override string Kind => "spot-heights";
    public override Type DefinitionType => typeof(SpotHeightsAnnotationDefinition);
    public override string TypeLabel => "Spot Heights";
    public override string MenuLabel => "Spot Heights";
    public override string IconLabel => "Z";
    public override string? IconName => "AnProjElevation";
    public override int AccentArgb => unchecked((int)0xFF1565C0);
    public override string Subtitle => "Elevation labels at points, along curves or on a grid";
    public override int SortOrder => 1;
    public override AnnotationDefinition Create() => new SpotHeightsAnnotationDefinition();

    public override string Summarize(TerrainDefinition terrain, AnnotationDefinition definition, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        var spot = (SpotHeightsAnnotationDefinition)definition;
        return summary == null
            ? SpotLabelCatalog.Placed(spot)
            : summary.GeneratedOutputCount > 0
                ? $"{summary.GeneratedOutputCount} labels · {AnalysisFormatting.FormatValue(summary.SampleMinValue, spot.ValueFormat)} to {AnalysisFormatting.FormatValue(summary.SampleMaxValue, spot.ValueFormat)}"
                : "0 labels";
    }

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnnotationDefinition annotation) =>
        TerrainAnalysisAnnotationBuilder.BuildSpotHeightsSummary(c.Snapshot, c.CurrentMesh, (SpotHeightsAnnotationDefinition)annotation, c.Build, c.ShouldCancel, c.Snapshot.LayerRoles);

    public override IReadOnlyList<ResultRow> DescribeResult(AnnotationDefinition annotation, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return new[] { ResultRow.RebuildRequired("Rebuild the terrain to place the spot height labels.") };

        var spot = (SpotHeightsAnnotationDefinition)annotation;
        return new[]
        {
            SpotLabelCatalog.SourcesRow(spot, summary),
            ResultRow.Of(
                "Min / Max",
                summary.GeneratedOutputCount > 0
                    ? $"{AnalysisFormatting.FormatValue(summary.SampleMinValue, spot.ValueFormat)} / {AnalysisFormatting.FormatValue(summary.SampleMaxValue, spot.ValueFormat)}"
                    : "No samples",
                "Terrain elevations at the labels from the last build.")
        };
    }

    public override IReadOnlyList<AnnotationParam> Parameters { get; } =
        SpotLabelCatalog.PlacementRows(
                "elevation",
                "Points, and curves whose edit points are labelled, projected onto the terrain.")
            .Append(SpotLabelCatalog.LabelSettings())
            .Concat(AnnotationParameterCatalog.BlockAttributeTail<SpotHeightsAnnotationDefinition>(
                MarkerBlockTemplate.AnnotationElevation,
                "Number of decimal places shown in spot height labels."))
            .ToArray();
}

internal sealed class SpotSlopeAnnotationDescriptor : AnnotationTypeDescriptor
{
    public override string Kind => "spot-slope";
    public override Type DefinitionType => typeof(SpotSlopeAnnotationDefinition);
    public override string TypeLabel => "Spot Slope";
    public override string MenuLabel => "Spot Slope";
    public override string IconLabel => "%";
    public override string? IconName => "AnPointSlope";
    public override int AccentArgb => unchecked((int)0xFF0288D1);
    public override string Subtitle => "Slope labels and downhill arrows at points, along curves or on a grid";
    public override int SortOrder => 2;
    public override AnnotationDefinition Create() => new SpotSlopeAnnotationDefinition();

    public override string Summarize(TerrainDefinition terrain, AnnotationDefinition definition, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        var spot = (SpotSlopeAnnotationDefinition)definition;
        return summary == null
            ? SpotLabelCatalog.Placed(spot)
            : summary.GeneratedOutputCount > 0
                ? $"{summary.GeneratedOutputCount} labels · {AnalysisFormatting.FormatSlopeValue(summary.SampleAverageValue, spot.Unit)} avg"
                : "0 labels";
    }

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnnotationDefinition annotation) =>
        TerrainAnalysisAnnotationBuilder.BuildSpotSlopeSummary(c.Snapshot, c.CurrentMesh, (SpotSlopeAnnotationDefinition)annotation, c.Build, c.ShouldCancel, c.Snapshot.LayerRoles);

    public override IReadOnlyList<ResultRow> DescribeResult(AnnotationDefinition annotation, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return new[] { ResultRow.RebuildRequired("Rebuild the terrain to place the spot slope labels.") };

        var spot = (SpotSlopeAnnotationDefinition)annotation;
        return new[]
        {
            SpotLabelCatalog.SourcesRow(spot, summary),
            ResultRow.Of(
                "Min / Avg / Max",
                summary.GeneratedOutputCount > 0
                    ? $"{AnalysisFormatting.FormatSlopeValue(summary.SampleMinValue, spot.Unit)} / {AnalysisFormatting.FormatSlopeValue(summary.SampleAverageValue, spot.Unit)} / {AnalysisFormatting.FormatSlopeValue(summary.SampleMaxValue, spot.Unit)}"
                    : "No samples",
                "Terrain slope at the labels from the last build.")
        };
    }

    public override IReadOnlyList<AnnotationParam> Parameters { get; } =
        SpotLabelCatalog.PlacementRows(
                "slope",
                "Points, and curves whose edit points are labelled, projected onto the terrain before slope is read.")
            .Concat(new[]
            {
                AnnotationParameterCatalog.SlopeUnitChoice(
                    "Show slope labels as percent, promille, ratio, or degrees."),
                AnnotationParam.Bool(
                    "FlipDirection", "Flip Arrow",
                    a => ((SpotSlopeAnnotationDefinition)a).FlipDirection,
                    (a, v) => ((SpotSlopeAnnotationDefinition)a).FlipDirection = v,
                    "Turn the arrows 180 degrees, to point uphill, for offices that draw them that way."),
                SpotLabelCatalog.LabelSettings(),
            })
            .Concat(AnnotationParameterCatalog.BlockAttributeTail<SpotSlopeAnnotationDefinition>(
                MarkerBlockTemplate.AnnotationSlope,
                "Number of decimal places shown in spot slope labels."))
            .ToArray();
}

internal sealed class GradeBetweenPointsAnnotationDescriptor : AnnotationTypeDescriptor
{
    public override string Kind => "grade-callout";
    public override Type DefinitionType => typeof(GradeBetweenPointsAnnotationDefinition);
    public override string TypeLabel => "Grade Callout";
    public override string MenuLabel => "Grade Callout";
    public override string IconLabel => "1:n";
    public override string? IconName => "AnGradeCallout";
    public override int AccentArgb => unchecked((int)0xFF00838F);
    public override string Subtitle => "Grade between two points (1:n + %)";
    public override int SortOrder => 6;
    public override AnnotationDefinition Create() => new GradeBetweenPointsAnnotationDefinition();

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnnotationDefinition annotation) =>
        TerrainAnalysisAnnotationBuilder.BuildGradeCalloutSummary(c.Snapshot, c.CurrentMesh, (GradeBetweenPointsAnnotationDefinition)annotation, c.Build, c.ShouldCancel, c.Snapshot.LayerRoles);

    public override IReadOnlyList<ResultRow> DescribeResult(AnnotationDefinition annotation, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return new[] { ResultRow.RebuildRequired("Rebuild the terrain to generate grade callouts.") };

        var d = (GradeBetweenPointsAnnotationDefinition)annotation;
        return new[]
        {
            ResultRow.Of(
                "Lines / Callouts",
                $"{summary.SampleSourceCount} line(s) -> {summary.GeneratedOutputCount} callout(s)",
                "Source lines resolved and grade callouts emitted by the last build."),
            ResultRow.Of(
                "Min / Avg / Max %",
                summary.GeneratedOutputCount > 0
                    ? $"{AnalysisFormatting.FormatValue(summary.SampleMinValue, d.ValueFormat)} / {AnalysisFormatting.FormatValue(summary.SampleAverageValue, d.ValueFormat)} / {AnalysisFormatting.FormatValue(summary.SampleMaxValue, d.ValueFormat)}"
                    : "No samples",
                "Grade percentages computed for the source lines during the last build.")
        };
    }

    public override IReadOnlyList<AnnotationParam> Parameters { get; } = new[]
    {
        AnnotationParam.Sources(
            "Sources", "Curves",
            a => ((GradeBetweenPointsAnnotationDefinition)a).Sources,
            RhinoObjectType.Curve,
            "Curves whose two endpoints, projected onto the terrain, define the grade. Each curve gives one callout."),
        AnnotationParam.Choice(
            "ValueFormat", "Decimals", null,
            a => ((GradeBetweenPointsAnnotationDefinition)a).ValueFormat,
            (a, v) => ((GradeBetweenPointsAnnotationDefinition)a).ValueFormat = v ?? "F1",
            "Number of decimal places shown on the percentage part of the callout.",
            optionsFor: a => AnalysisFormatting.GetValueFormatOptions(((GradeBetweenPointsAnnotationDefinition)a).ValueFormat)),
        AnnotationParam.Text(
            "AttributePrefix", "Prefix",
            a => ((GradeBetweenPointsAnnotationDefinition)a).AttributePrefix,
            (a, v) => ((GradeBetweenPointsAnnotationDefinition)a).AttributePrefix = v ?? string.Empty,
            "Text prepended to the grade callout.",
            trim: false),
        AnnotationParam.Text(
            "AttributeSuffix", "Suffix",
            a => ((GradeBetweenPointsAnnotationDefinition)a).AttributeSuffix,
            (a, v) => ((GradeBetweenPointsAnnotationDefinition)a).AttributeSuffix = v ?? string.Empty,
            "Text appended to the grade callout.",
            trim: false),
        AnnotationParam.Color(
            "ColorArgb", "Color",
            a => ((GradeBetweenPointsAnnotationDefinition)a).ColorArgb,
            (a, v) => ((GradeBetweenPointsAnnotationDefinition)a).ColorArgb = v,
            "Explicit display and bake color for the callout. Clear to take the colour from the layer its role routes to.",
            fallbackColor: (terrain, _) => AnalysisFormatting.ResolveLayerColorArgb(
                AnalysisFormatting.GetRoleLayerPath(terrain, LayerRole.Labels)),
            defaultText: (terrain, _) => AnalysisFormatting.GetRoleColorText(terrain, LayerRole.Labels)),
    };
}

internal sealed class TerrainSectionAnnotationDescriptor : AnnotationTypeDescriptor
{
    public override string Kind => "terrain-section";

    public override string Summarize(TerrainDefinition terrain, AnnotationDefinition definition, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        var section = (TerrainSectionAnnotationDefinition)definition;
        return summary != null
            ? $"{summary.GeneratedOutputCount} objects · {summary.SampleSourceCount} cuts"
            : $"{SummaryText.Sources(section.Sources)} · profile";
    }
    public override Type DefinitionType => typeof(TerrainSectionAnnotationDefinition);
    public override string TypeLabel => "Section Cut";
    public override string MenuLabel => "Section Cut";
    public override string IconLabel => "TS";
    public override string? IconName => "AnTerrainSection";
    public override int AccentArgb => unchecked((int)0xFF7B1FA2);
    public override string Subtitle => "Profile at the cut line";
    public override int SortOrder => 7;
    public override AnnotationDefinition Create() => new TerrainSectionAnnotationDefinition();

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnnotationDefinition annotation) =>
        TerrainAnalysisAnnotationBuilder.BuildTerrainSectionSummary(c.Snapshot, c.CurrentMesh, (TerrainSectionAnnotationDefinition)annotation, c.Build, c.ShouldCancel, c.Snapshot.LayerRoles, c.FallbackBaseMesh);

    public override IReadOnlyList<ResultRow> DescribeResult(AnnotationDefinition annotation, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return new[] { ResultRow.RebuildRequired("Rebuild the terrain to generate the section profile.") };

        return new[]
        {
            ResultRow.Of(
                "Cuts / Terrains / C-F",
                $"{summary.SampleSourceCount} / {summary.SectionTerrainCount} / {summary.SectionCutRegionCount}-{summary.SectionFillRegionCount}",
                $"Cut curves, available terrain profiles, and cut-fill regions from the last build ({summary.GeneratedOutputCount} objects).")
        };
    }

    public override IReadOnlyList<AnnotationParam> Parameters { get; } = ParameterSections.Arrange(new AnnotationParam[]
    {
        AnnotationParam.Sources(
            "Sources", "Section Line",
            a => ((TerrainSectionAnnotationDefinitionBase)a).Sources,
            RhinoObjectType.Curve,
            "Curves the terrain is cut along. Each curve produces one section."),
        AnnotationParameterCatalog.SectionInsertionPoint(),
        AnnotationParameterCatalog.VerticalExaggeration(),
        AnnotationParam.Number(
            "StationTickInterval", "Tick Interval",
            a => ((TerrainSectionAnnotationDefinition)a).StationTickInterval,
            (a, v) => ((TerrainSectionAnnotationDefinition)a).StationTickInterval = Math.Max(0.0, v),
            "Spacing between station tick marks along the profile baseline. 0 disables ticks.",
            min: 0.0),
        AnnotationParam.Number(
            "ElevationGridInterval", "Elevation Interval",
            a => ((TerrainSectionAnnotationDefinition)a).ElevationGridInterval,
            (a, v) => ((TerrainSectionAnnotationDefinition)a).ElevationGridInterval = Math.Max(0.0, v),
            "Vertical spacing of horizontal grid lines drawn on the section. 0 = auto.",
            min: 0.0),
        AnnotationParam.Bool(
            "ShowStationTicks", "Tick Marks",
            a => ((TerrainSectionAnnotationDefinition)a).ShowStationTicks,
            (a, v) => ((TerrainSectionAnnotationDefinition)a).ShowStationTicks = v,
            "Draw tick marks at each station along the profile baseline."),
        AnnotationParam.Bool(
            "ShowElevationGrid", "Grid Lines",
            a => ((TerrainSectionAnnotationDefinition)a).ShowElevationGrid,
            (a, v) => ((TerrainSectionAnnotationDefinition)a).ShowElevationGrid = v,
            "Draw horizontal grid lines at each elevation increment."),
        AnnotationParam.Bool(
            "ShowStationLabels", "Distance Labels",
            a => ((TerrainSectionAnnotationDefinition)a).ShowStationLabels,
            (a, v) => ((TerrainSectionAnnotationDefinition)a).ShowStationLabels = v,
            "Print station distance text below each tick."),
    }.Concat(AnnotationParameterCatalog.SectionLabelling()).Append(AnnotationParameterCatalog.TextSize()).Concat(ComparisonParameters.Sections()),
        // Design review Steps 30-31: scale and Section Marks on the card, the drawing's labels closed below.
        new ParameterGroup(null, "", new[] { "Sources", "InsertionPoint", "VerticalExaggeration", "ShowPlanLabels" }),
        new ParameterGroup("sectionAnnotation", "Section Annotation", new[]
        {
            "ShowSectionTitle", "ShowStationLabels", "ShowStationTicks", "StationTickInterval",
            "ShowElevationLabels", "ShowElevationGrid", "ElevationGridInterval", AnnotationParameterCatalog.TextSizeKey,
        }));

    public override string? DescribeBlocker(TerrainDefinition terrain, AnnotationDefinition annotation)
    {
        var section = (TerrainSectionAnnotationDefinitionBase)annotation;
        if (!section.Sources.HasReferences)
            return "Needs a curve to cut along — set “Section Line” below.";

        // With no explicit reference a section shades against the terrain's initial triangulation, so the
        // only real gap is a terrain nothing has graded yet.
        if (section.ShowCutFillRegions
            && !section.HasCutFillReference
            && !AnalysisPrerequisites.HasElevationChangingModifier(terrain))
        {
            return AnalysisPrerequisites.NothingToCompareMessage;
        }

        return null;
    }

    public override string? DescribeBasis(TerrainDefinition terrain, AnnotationDefinition annotation)
    {
        var section = (TerrainSectionAnnotationDefinitionBase)annotation;
        return section.ShowCutFillRegions
            ? AnalysisPrerequisites.DescribeBasis(section.HasCutFillReference)
            : null;
    }

}

internal sealed class CrossSectionStationAnnotationDescriptor : AnnotationTypeDescriptor
{
    public override string Kind => "cross-section-station";

    public override string Summarize(TerrainDefinition terrain, AnnotationDefinition definition, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        var section = (CrossSectionStationAnnotationDefinition)definition;
        return summary != null
            ? $"{summary.GeneratedOutputCount} objects · {section.StationInterval:G4} every"
            : $"{SummaryText.Sources(section.Sources)} · {section.StationInterval:G4} stations";
    }
    public override Type DefinitionType => typeof(CrossSectionStationAnnotationDefinition);
    public override string TypeLabel => "Cross-Sections";
    public override string MenuLabel => "Cross-Sections";
    public override string IconLabel => "XS";
    public override string? IconName => "AnCrossSection";
    public override int AccentArgb => unchecked((int)0xFF8E24AA);
    public override string Subtitle => "Unrolled cuts at stations, in a grid";
    public override int SortOrder => 8;
    public override AnnotationDefinition Create() => new CrossSectionStationAnnotationDefinition();

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnnotationDefinition annotation) =>
        TerrainAnalysisAnnotationBuilder.BuildCrossSectionStationSummary(c.Snapshot, c.CurrentMesh, (CrossSectionStationAnnotationDefinition)annotation, c.Build, c.ShouldCancel, c.Snapshot.LayerRoles, c.FallbackBaseMesh);

    public override IReadOnlyList<ResultRow> DescribeResult(AnnotationDefinition annotation, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return new[] { ResultRow.RebuildRequired("Rebuild the terrain to generate cross-sections.") };

        return new[]
        {
            ResultRow.Of(
                "Alignments / Terrains / C-F",
                $"{summary.SampleSourceCount} / {summary.SectionTerrainCount} / {summary.SectionCutRegionCount}-{summary.SectionFillRegionCount}",
                $"Alignments, available terrain profiles, and cut-fill regions from the last build ({summary.GeneratedOutputCount} objects).")
        };
    }

    public override IReadOnlyList<AnnotationParam> Parameters { get; } = ParameterSections.Arrange(new AnnotationParam[]
    {
        AnnotationParam.Sources(
            "Sources", "Paths",
            a => ((TerrainSectionAnnotationDefinitionBase)a).Sources,
            RhinoObjectType.Curve,
            "Curves cut across at every Station Interval; Section Width is the total width of each cut."),
        AnnotationParameterCatalog.SectionInsertionPoint(),
        AnnotationParam.Number(
            "StationInterval", "Station Interval",
            a => ((CrossSectionStationAnnotationDefinition)a).StationInterval,
            (a, v) => ((CrossSectionStationAnnotationDefinition)a).StationInterval = Math.Max(double.Epsilon, v),
            "Distance between cross-section stations along the alignment.",
            min: 0.0),
        AnnotationParam.Number(
            "CrossSectionWidth", "Section Width",
            a => ((CrossSectionStationAnnotationDefinition)a).CrossSectionWidth,
            (a, v) => ((CrossSectionStationAnnotationDefinition)a).CrossSectionWidth = Math.Max(double.Epsilon, v),
            "Total perpendicular width of each cross-section cut, centered on the alignment.",
            min: 0.0),
        AnnotationParameterCatalog.VerticalExaggeration(),
        AnnotationParam.Number(
            "GridColumns", "Columns",
            a => ((CrossSectionStationAnnotationDefinition)a).GridColumns,
            (a, v) => ((CrossSectionStationAnnotationDefinition)a).GridColumns = Math.Max(1, (int)Math.Round(v)),
            "Number of columns in the unrolled cross-section grid layout.",
            min: 1, decimalPlaces: 0),
        AnnotationParam.Number(
            "GridCellWidth", "Cell Width",
            a => ((CrossSectionStationAnnotationDefinition)a).GridCellWidth,
            (a, v) => ((CrossSectionStationAnnotationDefinition)a).GridCellWidth = Math.Max(0.0, v),
            "Override cell width for the grid layout. 0 = auto.",
            min: 0.0),
        AnnotationParam.Number(
            "GridCellHeight", "Cell Height",
            a => ((CrossSectionStationAnnotationDefinition)a).GridCellHeight,
            (a, v) => ((CrossSectionStationAnnotationDefinition)a).GridCellHeight = Math.Max(0.0, v),
            "Override cell height for the grid layout. 0 = auto.",
            min: 0.0),
        AnnotationParam.Bool(
            "ShowCutLinesOnTerrain", "Cut Lines",
            a => ((CrossSectionStationAnnotationDefinition)a).ShowCutLinesOnTerrain,
            (a, v) => ((CrossSectionStationAnnotationDefinition)a).ShowCutLinesOnTerrain = v,
            "Draw the perpendicular cut polylines on the terrain at each station."),
        AnnotationParam.Bool(
            "LabelStations", "Distance Labels",
            a => ((CrossSectionStationAnnotationDefinition)a).LabelStations,
            (a, v) => ((CrossSectionStationAnnotationDefinition)a).LabelStations = v,
            "Print station distance text on each unrolled cross-section."),
        AnnotationParam.Bool(
            "ShowElevationGrid", "Grid Lines",
            a => ((CrossSectionStationAnnotationDefinition)a).ShowElevationGrid,
            (a, v) => ((CrossSectionStationAnnotationDefinition)a).ShowElevationGrid = v,
            "Draw horizontal grid lines on each unrolled cross-section."),
        AnnotationParam.Number(
            "ElevationGridInterval", "Elevation Interval",
            a => ((CrossSectionStationAnnotationDefinition)a).ElevationGridInterval,
            (a, v) => ((CrossSectionStationAnnotationDefinition)a).ElevationGridInterval = Math.Max(0.0, v),
            "Vertical spacing of grid lines on the unrolled cross-sections. 0 = auto.",
            min: 0.0),
    }.Concat(AnnotationParameterCatalog.SectionLabelling()).Append(AnnotationParameterCatalog.TextSize()).Concat(ComparisonParameters.Sections()),
        // Design review Steps 24-29: the cut on the card; what it marks in plan, what the drawing
        // carries and how the drawings are laid out each sit closed below.
        new ParameterGroup(null, "", new[] { "Sources", "InsertionPoint", "StationInterval", "CrossSectionWidth", "VerticalExaggeration" }),
        new ParameterGroup("planAnnotation", "Plan Annotation", new[] { "ShowCutLinesOnTerrain", "ShowPlanLabels" }),
        new ParameterGroup("sectionAnnotation", "Section Annotation", new[]
        {
            "ShowSectionTitle", "LabelStations", "ShowElevationLabels", "ShowElevationGrid", "ElevationGridInterval",
            AnnotationParameterCatalog.TextSizeKey,
        }),
        new ParameterGroup("layoutOverrides", "Layout Overrides", new[] { "GridColumns", "GridCellWidth", "GridCellHeight" }));

    public override string? DescribeBlocker(TerrainDefinition terrain, AnnotationDefinition annotation)
    {
        var section = (TerrainSectionAnnotationDefinitionBase)annotation;
        if (!section.Sources.HasReferences)
            return "Needs a curve to cut across — set “Paths” below.";

        // With no explicit reference a section shades against the terrain's initial triangulation, so the
        // only real gap is a terrain nothing has graded yet.
        if (section.ShowCutFillRegions
            && !section.HasCutFillReference
            && !AnalysisPrerequisites.HasElevationChangingModifier(terrain))
        {
            return AnalysisPrerequisites.NothingToCompareMessage;
        }

        return null;
    }

    public override string? DescribeBasis(TerrainDefinition terrain, AnnotationDefinition annotation)
    {
        var section = (TerrainSectionAnnotationDefinitionBase)annotation;
        return section.ShowCutFillRegions
            ? AnalysisPrerequisites.DescribeBasis(section.HasCutFillReference)
            : null;
    }

}

internal sealed class LongitudinalSectionAnnotationDescriptor : AnnotationTypeDescriptor
{
    public override string Kind => "longitudinal-section";

    public override string Summarize(TerrainDefinition terrain, AnnotationDefinition definition, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        var section = (LongitudinalSectionAnnotationDefinition)definition;
        return summary != null
            ? $"{summary.GeneratedOutputCount} objects · V exag {section.VerticalExaggeration:G3}"
            : $"{SummaryText.Sources(section.Sources)} · sample {(section.SampleInterval > 0.0 ? section.SampleInterval.ToString("G4") : "Auto")}";
    }
    public override Type DefinitionType => typeof(LongitudinalSectionAnnotationDefinition);
    public override string TypeLabel => "Section Along Curve";
    public override string MenuLabel => "Section Along Curve";
    public override string IconLabel => "LS";
    public override string? IconName => "AnLongSection";
    public override int AccentArgb => unchecked((int)0xFF5E35B1);
    public override string Subtitle => "Unrolled profile that follows a curve";
    public override int SortOrder => 9;
    public override AnnotationDefinition Create() => new LongitudinalSectionAnnotationDefinition();

    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnnotationDefinition annotation) =>
        TerrainAnalysisAnnotationBuilder.BuildLongitudinalSectionSummary(c.Snapshot, c.CurrentMesh, (LongitudinalSectionAnnotationDefinition)annotation, c.Build, c.ShouldCancel, c.Snapshot.LayerRoles, c.FallbackBaseMesh);

    public override IReadOnlyList<ResultRow> DescribeResult(AnnotationDefinition annotation, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        if (summary == null)
            return new[] { ResultRow.RebuildRequired("Rebuild the terrain to generate the longitudinal section.") };

        return new[]
        {
            ResultRow.Of(
                "Curves / Terrains / C-F",
                $"{summary.SampleSourceCount} / {summary.SectionTerrainCount} / {summary.SectionCutRegionCount}-{summary.SectionFillRegionCount}",
                $"Curves, available terrain profiles, and cut-fill regions from the last build ({summary.GeneratedOutputCount} objects).")
        };
    }

    /// <summary>The spacing a blank Sample Interval samples at: the terrain's Detail Size, as the build reads it.</summary>
    private static double AutoSampleInterval(TerrainDefinition terrain)
    {
        if (global::Rhino.RhinoDoc.ActiveDoc is not { } doc)
            return 0.0;

        try
        {
            double tolerance = doc.ModelAbsoluteTolerance;
            return Math.Max(
                TerrainTolerancePolicy.Create(terrain.GlobalTolerance, tolerance, doc.ModelUnitSystem).DetailSize,
                tolerance * 10.0);
        }
        catch (InvalidOperationException)
        {
            return 0.0;
        }
    }

    public override IReadOnlyList<AnnotationParam> Parameters { get; } = ParameterSections.Arrange(new AnnotationParam[]
    {
        AnnotationParam.Sources(
            "Sources", "Path",
            a => ((TerrainSectionAnnotationDefinitionBase)a).Sources,
            RhinoObjectType.Curve,
            "Curves the terrain is sampled along. Elevation is read at every triangle edge crossed and every Sample Interval."),
        AnnotationParameterCatalog.SectionInsertionPoint(),
        AnnotationParam.OptionalNumber(
            "SampleInterval", "Sample Interval",
            a => ((LongitudinalSectionAnnotationDefinition)a).SampleInterval,
            (a, v) => ((LongitudinalSectionAnnotationDefinition)a).SampleInterval = Math.Max(0.0, v),
            _ => 0.0,
            "Largest distance between elevation points along the curve. Every triangle edge the curve crosses is " +
            "always read too, so crests are never cut off. Leave blank to follow the terrain's Detail Size " +
            "(shown greyed); type a larger distance for a lighter drawing on curved paths.",
            inheritedValueFromTerrain: (terrain, _) => AutoSampleInterval(terrain)),
        AnnotationParameterCatalog.VerticalExaggeration(),
        AnnotationParam.Bool(
            "ShowBaseline", "Baseline",
            a => ((LongitudinalSectionAnnotationDefinition)a).ShowBaseline,
            (a, v) => ((LongitudinalSectionAnnotationDefinition)a).ShowBaseline = v,
            "Draw the horizontal baseline (zero elevation reference) under the profile."),
        AnnotationParam.Bool(
            "ShowElevationGrid", "Grid Lines",
            a => ((LongitudinalSectionAnnotationDefinition)a).ShowElevationGrid,
            (a, v) => ((LongitudinalSectionAnnotationDefinition)a).ShowElevationGrid = v,
            "Draw horizontal grid lines at each elevation increment."),
        AnnotationParam.Number(
            "ElevationGridInterval", "Elevation Interval",
            a => ((LongitudinalSectionAnnotationDefinition)a).ElevationGridInterval,
            (a, v) => ((LongitudinalSectionAnnotationDefinition)a).ElevationGridInterval = Math.Max(0.0, v),
            "Vertical spacing of horizontal grid lines. 0 = auto.",
            min: 0.0),
        AnnotationParam.Bool(
            "ShowStationLabels", "Distance Labels",
            a => ((LongitudinalSectionAnnotationDefinition)a).ShowStationLabels,
            (a, v) => ((LongitudinalSectionAnnotationDefinition)a).ShowStationLabels = v,
            "Print station distance text along the baseline."),
        AnnotationParam.Number(
            "StationLabelInterval", "Distance Interval",
            a => ((LongitudinalSectionAnnotationDefinition)a).StationLabelInterval,
            (a, v) => ((LongitudinalSectionAnnotationDefinition)a).StationLabelInterval = Math.Max(0.0, v),
            "Spacing between station labels. 0 = auto (~quarter of total length).",
            min: 0.0),
    }.Concat(AnnotationParameterCatalog.SectionLabelling()).Append(AnnotationParameterCatalog.TextSize()).Concat(ComparisonParameters.Sections()),
        // Design review Step 32: sampling, scale and Section Marks on the card, the drawing's labels closed below.
        new ParameterGroup(null, "", new[] { "Sources", "InsertionPoint", "SampleInterval", "VerticalExaggeration", "ShowPlanLabels" }),
        new ParameterGroup("sectionAnnotation", "Section Annotation", new[]
        {
            "ShowSectionTitle", "ShowBaseline", "ShowStationLabels", "StationLabelInterval",
            "ShowElevationLabels", "ShowElevationGrid", "ElevationGridInterval", AnnotationParameterCatalog.TextSizeKey,
        }));

    public override string? DescribeBlocker(TerrainDefinition terrain, AnnotationDefinition annotation)
    {
        var section = (TerrainSectionAnnotationDefinitionBase)annotation;
        if (!section.Sources.HasReferences)
            return "Needs a curve to sample along — set “Path” below.";

        // With no explicit reference a section shades against the terrain's initial triangulation, so the
        // only real gap is a terrain nothing has graded yet.
        if (section.ShowCutFillRegions
            && !section.HasCutFillReference
            && !AnalysisPrerequisites.HasElevationChangingModifier(terrain))
        {
            return AnalysisPrerequisites.NothingToCompareMessage;
        }

        return null;
    }

    public override string? DescribeBasis(TerrainDefinition terrain, AnnotationDefinition annotation)
    {
        var section = (TerrainSectionAnnotationDefinitionBase)annotation;
        return section.ShowCutFillRegions
            ? AnalysisPrerequisites.DescribeBasis(section.HasCutFillReference)
            : null;
    }

}

/// <summary>
/// The quantity summary drawn into the model — Civil 3D's inserted cut/fill table, as a live annotation.
///
/// It is the only annotation that draws nothing of its own: every figure comes from what the rest of the
/// build measured, which is also why it has no sources row. Its blocker says so plainly, because a card
/// that renders an empty table is indistinguishable from one whose terrain holds nothing.
/// </summary>
internal sealed class ReportTableAnnotationDescriptor : AnnotationTypeDescriptor
{
    public override string Kind => "report-table";

    public override string Summarize(TerrainDefinition terrain, AnnotationDefinition definition, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        return summary != null
            ? $"{summary.ReportTableCount} tables · {summary.ReportRowCount} rows"
            : "measured quantities";
    }
    public override Type DefinitionType => typeof(ReportTableAnnotationDefinition);
    public override string TypeLabel => "Report Table";
    public override string MenuLabel => "Report Table";
    public override string IconLabel => "RT";
    public override string? IconName => "AnReportTable";
    public override int AccentArgb => unchecked((int)0xFF37474F);
    public override string Subtitle => "Measured quantities, drawn as a table";
    public override int SortOrder => 10;
    public override AnnotationDefinition Create() => new ReportTableAnnotationDefinition();

    // The report table draws what every other stage measured, so it cannot run in the analysis pass: the
    // zone schedule does not exist until the zones stage has run. See TerrainBuildService.Report.cs.
    public override TerrainAnalysisSummary? Build(AnalysisBuildContext c, AnnotationDefinition annotation) => null;

    public override IReadOnlyList<ResultRow> DescribeResult(AnnotationDefinition annotation, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        // Only the "what was drawn" readout is data. The insertion-origin picker above it needs an
        // interactive GetPoint and stays in the panel (MoleHillPanel.Annotations.cs).
        if (summary == null)
            return new[] { ResultRow.RebuildRequired("Rebuild the terrain to draw the report table.") };

        return new[]
        {
            ResultRow.Of(
                "Drawn",
                summary.ReportRowCount > 0
                    ? $"{summary.ReportTableCount} table(s) · {summary.ReportRowCount} row(s)"
                    : "Nothing measured yet",
                "Tables and data rows drawn by the last build. A section that measured nothing is not drawn.")
        };
    }

    public override IReadOnlyList<AnnotationParam> Parameters { get; } = new[]
    {
        AnnotationParam.InsertionPoint(
            "InsertionPoint",
            a => (((ReportTableAnnotationDefinition)a).HasInsertionPlane, ((ReportTableAnnotationDefinition)a).InsertionOriginX,
                ((ReportTableAnnotationDefinition)a).InsertionOriginY, ((ReportTableAnnotationDefinition)a).InsertionOriginZ),
            (a, point) =>
            {
                var table = (ReportTableAnnotationDefinition)a;
                table.HasInsertionPlane = point.HasValue;
                if (point is { } p)
                    (table.InsertionOriginX, table.InsertionOriginY, table.InsertionOriginZ) = (p.X, p.Y, p.Z);
            },
            "Top-left corner of the drawn table. Pick it, or leave it to place itself beside the terrain."),
        AnnotationParam.Section("contents", "Contents", expanded: true),
        AnnotationParam.Bool(
            "IncludeOverview", "Terrain",
            a => ((ReportTableAnnotationDefinition)a).IncludeOverview,
            (a, v) => ((ReportTableAnnotationDefinition)a).IncludeOverview = v,
            "Terrain name, the date the figures were measured, surface area and elevation range."),
        AnnotationParam.Bool(
            "IncludeZones", "Zone Schedule",
            a => ((ReportTableAnnotationDefinition)a).IncludeZones,
            (a, v) => ((ReportTableAnnotationDefinition)a).IncludeZones = v,
            "Area, levels, slope and earthwork per zone, with a totals row.",
            appliesTo: t => t.Zones.Count > 0),
        AnnotationParam.Bool(
            "IncludeEarthworks", "Earthworks",
            a => ((ReportTableAnnotationDefinition)a).IncludeEarthworks,
            (a, v) => ((ReportTableAnnotationDefinition)a).IncludeEarthworks = v,
            "Cut, fill and net volume from each Earthworks analysis on this terrain.",
            appliesTo: t => t.Analyses.OfType<EarthworkAnalysisDefinition>().Any()),
        AnnotationParam.Bool(
            "IncludePonding", "Ponding",
            a => ((ReportTableAnnotationDefinition)a).IncludePonding,
            (a, v) => ((ReportTableAnnotationDefinition)a).IncludePonding = v,
            "Pond count, impounded volume, depth and water area from each Ponding analysis.",
            appliesTo: t => t.Analyses.OfType<PondingAnalysisDefinition>().Any()),
        AnnotationParam.Bool(
            "IncludeCatchments", "Catchments",
            a => ((ReportTableAnnotationDefinition)a).IncludeCatchments,
            (a, v) => ((ReportTableAnnotationDefinition)a).IncludeCatchments = v,
            "Basin and closed-depression counts from each Catchments analysis.",
            appliesTo: t => t.Analyses.OfType<CatchmentAnalysisDefinition>().Any()),
        AnnotationParam.Bool(
            "IncludeGradientCompliance", "Gradient Compliance",
            a => ((ReportTableAnnotationDefinition)a).IncludeGradientCompliance,
            (a, v) => ((ReportTableAnnotationDefinition)a).IncludeGradientCompliance = v,
            "Level area checked, the area over the limit and the steepest slope from each Gradient " +
            "Compliance analysis, with the standard it was checked against.",
            appliesTo: t => t.Analyses.OfType<GradientComplianceAnalysisDefinition>().Any()),
        AnnotationParam.Bool(
            "IncludeLandforms", "Landforms",
            a => ((ReportTableAnnotationDefinition)a).IncludeLandforms,
            (a, v) => ((ReportTableAnnotationDefinition)a).IncludeLandforms = v,
            "Plan area and share of each landform (ridge, valley, shoulder and the rest) from each " +
            "Curvature analysis, with the landform size it was measured at.",
            appliesTo: t => t.Analyses.OfType<CurvatureAnalysisDefinition>().Any()),
        AnnotationParam.Bool(
            "IncludePlanting", "Planting",
            a => ((ReportTableAnnotationDefinition)a).IncludePlanting,
            (a, v) => ((ReportTableAnnotationDefinition)a).IncludePlanting = v,
            "Placed block/species counts and actual percentages from each enabled Scatter card.",
            appliesTo: t => t.Objects.OfType<ScatterObjectDefinition>().Any()),
        AnnotationParam.Section("appearance", "Appearance"),
        AnnotationParameterCatalog.SlopeUnitChoice(
            "Unit the drawn slope columns are written in. This one belongs to the drawing, so it is " +
            "stored with the terrain — unlike the slope unit you type in, which is a per-user preference."),
        AnnotationParam.Bool(
            "ShowGridLines", "Rules",
            a => ((ReportTableAnnotationDefinition)a).ShowGridLines,
            (a, v) => ((ReportTableAnnotationDefinition)a).ShowGridLines = v,
            "Draw a rule under each heading row and below each table. Off leaves text only."),
        AnnotationParam.Number(
            "ColumnGap", "Column Gap",
            a => ((ReportTableAnnotationDefinition)a).ColumnGap,
            (a, v) => ((ReportTableAnnotationDefinition)a).ColumnGap = Math.Max(0.25, v),
            "Space between columns, as a multiple of the text height — so the table stays proportioned " +
            "when the annotation style is rescaled.",
            min: 0.25, decimalPlaces: 2),
        AnnotationParam.Number(
            "RowSpacing", "Row Spacing",
            a => ((ReportTableAnnotationDefinition)a).RowSpacing,
            (a, v) => ((ReportTableAnnotationDefinition)a).RowSpacing = Math.Max(1.0, v),
            "Line spacing, as a multiple of the text height.",
            min: 1.0, decimalPlaces: 2),
        AnnotationParam.Color(
            "ColorArgb", "Color",
            a => ((ReportTableAnnotationDefinition)a).ColorArgb,
            (a, v) => ((ReportTableAnnotationDefinition)a).ColorArgb = v,
            "Override colour for the table. Unset draws it in the Report Table layer's colour."),
        AnnotationParameterCatalog.TextSize(),
    };

    public override string? DescribeBlocker(TerrainDefinition terrain, AnnotationDefinition annotation)
    {
        var table = (ReportTableAnnotationDefinition)annotation;
        bool anythingSelected = table.IncludeOverview || table.IncludeZones ||
            table.IncludeEarthworks || table.IncludePonding || table.IncludeCatchments ||
            table.IncludeGradientCompliance || table.IncludeLandforms || table.IncludePlanting;
        if (!anythingSelected)
            return "Nothing is selected to report — switch on at least one section below. Sections appear " +
                "as this terrain gains what they report (zones, analyses, scatter).";

        // A report draws what other cards measured. Saying which card is missing is more use than an
        // empty table, which reads as "this terrain has no quantities".
        bool hasSource = terrain.Zones.Count > 0 || terrain.Analyses.Count > 0;
        return hasSource
            ? null
            : "Nothing measures this terrain yet — add a zone, or an Earthworks, Ponding or Catchments analysis.";
    }

    public override string? DescribeBasis(TerrainDefinition terrain, AnnotationDefinition annotation) =>
        "Figures come from the last build, in model units. mhExportTerrainReport writes the same report as CSV.";
}

/// <summary>
/// A key to the analysis colouring the terrain, drawn into the model — the plan's legend, as a live
/// annotation.
///
/// It has no analysis picker: it keys whatever colours the terrain, because that is the only colouring on
/// the drawing. Every row commits refresh-only — the legend is drawn with the preview colouring, not by
/// the build, so changing how it looks never re-runs the terrain.
/// </summary>
internal sealed class LegendAnnotationDescriptor : AnnotationTypeDescriptor
{
    private static readonly IReadOnlyList<(string Key, string Label)> LayoutOptions = new[]
    {
        ("vertical", "Vertical"),
        ("horizontal", "Horizontal"),
    };

    public override string Kind => "legend";

    public override string Summarize(TerrainDefinition terrain, AnnotationDefinition definition, TerrainAnalysisSummary? summary, ResultFormatter format)
    {
        return TerrainAnalysisPreviewBuilder.FindColoringAnalysis(terrain) is { } coloring
            && TerrainLegendBuilder.DescribeUnavailable(terrain) == null
                ? $"keys {coloring.Label}"
                : "nothing to key";
    }
    public override Type DefinitionType => typeof(LegendAnnotationDefinition);
    public override string TypeLabel => "Legend";
    public override string MenuLabel => "Legend";
    public override string IconLabel => "LG";
    public override string? IconName => "AnLegend";
    public override int AccentArgb => unchecked((int)0xFF5E35B1);
    public override string Subtitle => "Key to the colours on the terrain";
    public override int SortOrder => 11;
    public override AnnotationDefinition Create() => new LegendAnnotationDefinition();

    public override IReadOnlyList<AnnotationParam> Parameters { get; } = new[]
    {
        // Design review Step 39: which analysis the legend keys, as the preview colours it.
        AnnotationParam.ReadOnly(
            "Colouring", "Colouring",
            null,
            "The analysis currently colouring the terrain; the legend keys it. Turn on an analysis that " +
            "colours the terrain, or move one above the others, to key a different one.",
            getFromTerrain: (terrain, _) => TerrainAnalysisPreviewBuilder.FindColoringAnalysis(terrain)?.Label ?? "None"),
        AnnotationParam.Text(
            "Title", "Title",
            a => ((LegendAnnotationDefinition)a).Title,
            (a, v) => ((LegendAnnotationDefinition)a).Title = v ?? string.Empty,
            "Heading drawn above the key. Leave empty to use the analysis's name and unit, shown greyed here.",
            refreshOnly: true,
            // Design review Step 39: the automatic title, as the builder would draw it.
            placeholder: (terrain, _) =>
                TerrainAnalysisPreviewBuilder.FindColoringAnalysis(terrain) is { } coloring
                    ? TerrainLegendBuilder.DefaultTitle(coloring, global::Rhino.RhinoDoc.ActiveDoc?.ModelUnitSystem ?? global::Rhino.UnitSystem.Meters)
                    : null),
        AnnotationParam.Choice(
            "Layout", "Layout", LayoutOptions,
            a => ((LegendAnnotationDefinition)a).Horizontal ? "horizontal" : "vertical",
            (a, v) => ((LegendAnnotationDefinition)a).Horizontal = v == "horizontal",
            "Vertical stacks the key with the highest values at the top; horizontal runs it left to right, " +
            "for a key along the foot of a sheet.",
            refreshOnly: true),
        AnnotationParam.Section("appearance", "Appearance"),
        AnnotationParam.Number(
            "SwatchSize", "Swatch Size",
            a => ((LegendAnnotationDefinition)a).SwatchSize,
            (a, v) => ((LegendAnnotationDefinition)a).SwatchSize = Math.Max(0.5, v),
            "Size of each swatch, and the width of a gradient strip, as a multiple of the text height — so " +
            "the key stays proportioned when the annotation style is rescaled.",
            min: 0.5, decimalPlaces: 2, refreshOnly: true),
        AnnotationParam.Number(
            "GradientLength", "Strip Length",
            a => ((LegendAnnotationDefinition)a).GradientLength,
            (a, v) => ((LegendAnnotationDefinition)a).GradientLength = Math.Max(2.0, v),
            "Length of a gradient strip, as a multiple of the text height. Stepped and threshold " +
            "colourings draw one swatch per band instead.",
            min: 2.0, decimalPlaces: 1, refreshOnly: true),
        AnnotationParam.Color(
            "ColorArgb", "Color",
            a => ((LegendAnnotationDefinition)a).ColorArgb,
            (a, v) => ((LegendAnnotationDefinition)a).ColorArgb = v,
            "Override colour for the text and outlines. Unset draws them in the Legend layer's colour; the " +
            "swatches always show the analysis's own colours.",
            refreshOnly: true),
        AnnotationParameterCatalog.TextSize(),
        AnnotationParam.InsertionPoint(
            "InsertionPoint",
            a => (((LegendAnnotationDefinition)a).HasInsertionPlane, ((LegendAnnotationDefinition)a).InsertionOriginX,
                ((LegendAnnotationDefinition)a).InsertionOriginY, ((LegendAnnotationDefinition)a).InsertionOriginZ),
            (a, point) =>
            {
                var key = (LegendAnnotationDefinition)a;
                key.HasInsertionPlane = point.HasValue;
                if (point is { } p)
                    (key.InsertionOriginX, key.InsertionOriginY, key.InsertionOriginZ) = (p.X, p.Y, p.Z);
            },
            "Top-left corner of the drawn key. Pick it, or leave it to place itself beside the terrain, level with its foot.",
            refreshOnly: true),
    };

    public override string? DescribeBlocker(TerrainDefinition terrain, AnnotationDefinition annotation) =>
        Services.TerrainLegendBuilder.DescribeUnavailable(terrain);

    public override string? DescribeBasis(TerrainDefinition terrain, AnnotationDefinition annotation)
    {
        AnalysisDefinition? coloring = Services.TerrainAnalysisPreviewBuilder.FindColoringAnalysis(terrain);
        return coloring == null
            ? null
            : $"Keys “{coloring.Label}”, the analysis colouring the terrain, and follows its colour card: " +
              "edit the ramp there and the key redraws.";
    }
}
