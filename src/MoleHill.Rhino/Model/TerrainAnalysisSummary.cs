namespace MoleHill.Rhino.Model;

/// <summary>
/// What one analysis or annotation measured on the last build, for the panel to read back without
/// recomputing. Runtime display state: it is a flat bag of per-family fields rather than a hierarchy,
/// because the stage runner treats every family alike and only the owning card reads its own fields.
/// </summary>
public sealed class TerrainAnalysisSummary
{
    public Guid AnalysisId { get; set; }

    [ModelArea]
    public double SurfaceArea { get; set; }

    [UnitFree("A percentage; unitless.")]
    public double SlopeMinPercent { get; set; }

    [UnitFree("A percentage; unitless.")]
    public double SlopeMaxPercent { get; set; }

    [UnitFree("A percentage; unitless.")]
    public double SlopeAveragePercent { get; set; }

    [UnitFree("A percentage; unitless.")]
    public double SlopeDisplayLowPercent { get; set; }

    [UnitFree("A percentage; unitless.")]
    public double SlopeDisplayHighPercent { get; set; }

    /// <summary>Faces an aspect analysis found too flat to have a direction.</summary>
    public int AspectFlatFaceCount { get; set; }

    /// <summary>Total faces the aspect analysis looked at, so the flat count can be read as a share.</summary>
    public int AspectFaceCount { get; set; }

    /// <summary>
    /// Plan-area-weighted circular mean bearing, in degrees clockwise from the document's north, or null
    /// when there is no mean direction — every face flat, or a symmetric mound whose aspects cancel.
    ///
    /// Nullable, not NaN. This type is persisted with the terrain, and <c>System.Text.Json</c> refuses to
    /// write a non-finite double: a NaN default here stopped *every* terrain carrying *any* analysis
    /// summary from saving, because each summary carries this field whether or not it measured aspect.
    /// Nothing on this type may default to a non-finite value —
    /// <c>TerrainSummarySerializationTests</c> pins that.
    /// </summary>
    [UnitFree("A bearing in degrees.")]
    public double? AspectDominantBearing { get; set; }

    /// <summary>
    /// Low end of the range currently mapped across the palette, in the analysis's own display unit
    /// (percent/degrees/ratio for slope, model length for elevation and cut/fill). Null before the first
    /// preview colouring. Refreshed whenever the preview mesh is recoloured — including colour-setting
    /// edits that deliberately skip a rebuild — so the legend never describes a stale range.
    /// </summary>
    [ModelLength(OwnerDependent = true)]
    public double? DisplayRangeLow { get; set; }

    /// <summary>High end of the mapped range. See <see cref="DisplayRangeLow"/>.</summary>
    [ModelLength(OwnerDependent = true)]
    public double? DisplayRangeHigh { get; set; }

    /// <summary>
    /// The analysed values' distribution across the mapped range, as bars scaled so the tallest is 1.0.
    /// Drawn behind the ramp on the analysis card, which is what turns dragging Min/Max from guesswork
    /// into aiming at the data. Null for analyses that produce no per-face field (contours, waterflow,
    /// sections) — those cards simply draw no histogram.
    /// </summary>
    public double[]? DistributionBins { get; set; }

    [ModelLength]
    public double ElevationMinZ { get; set; }

    [ModelLength]
    public double ElevationMaxZ { get; set; }

    [ModelLength]
    public double CutFillDisplayAbsMax { get; set; }

    [ModelVolume]
    public double CutVolume { get; set; }

    [ModelVolume]
    public double FillVolume { get; set; }

    [ModelVolume]
    public double NetVolume { get; set; }

    public bool EarthworkIsEstimated { get; set; } = true;

    /// <summary>True when Earthworks measured zones with a build-up at formation level. Null (not false)
    /// for every other analysis, and for an Earthworks that had no build-up to measure to.</summary>
    public bool? EarthworkMeasuredToFormation { get; set; }

    public int ContourCurveCount { get; set; }

    public int ContourLevelCount { get; set; }

    [ModelLength]
    public double ContourFirstLevel { get; set; }

    [ModelLength]
    public double ContourLastLevel { get; set; }

    public int GeneratedOutputCount { get; set; }

    public int SampleSourceCount { get; set; }

    public int SectionTerrainCount { get; set; }

    public int SectionCutRegionCount { get; set; }

    public int SectionFillRegionCount { get; set; }

    public int WaterflowBoundaryCount { get; set; }

    public int WaterflowSinkCount { get; set; }

    public int WaterflowRejectedCount { get; set; }

    /// <summary>Catchments the drainage routing resolved, after any sliver merging.</summary>
    public int CatchmentBasinCount { get; set; }

    /// <summary>
    /// Catchments with no outlet — closed depressions. Reported here so the catchment card can say that
    /// the terrain holds water somewhere even before a ponding card exists to measure it.
    /// </summary>
    public int CatchmentSinkCount { get; set; }

    /// <summary>
    /// Plan area of the largest catchment, or null when nothing was routed.
    ///
    /// Nullable rather than zero: an empty terrain and a terrain whose largest catchment is genuinely
    /// tiny are different facts, and a zero here would read as the latter. Nullable rather than NaN for
    /// the reason at <see cref="AspectDominantBearing"/> — a non-finite default stops the whole document
    /// saving.
    /// </summary>
    [ModelArea]
    public double? CatchmentLargestArea { get; set; }

    /// <summary>Faces the routing treated as level ground, so the flat threshold can be judged.</summary>
    public int CatchmentFlatFaceCount { get; set; }

    /// <summary>Depressions deep enough to report on the last build.</summary>
    public int PondCount { get; set; }

    /// <summary>
    /// Total impounded volume across every reported pond, or null when none was measured.
    ///
    /// Nullable, not zero: "no depression was found" and "a depression was found that holds nothing" are
    /// different answers, and only one of them is reassuring. Nullable rather than NaN for the reason at
    /// <see cref="AspectDominantBearing"/>.
    /// </summary>
    [ModelVolume]
    public double? PondTotalVolume { get; set; }

    /// <summary>Deepest standing water anywhere, or null when nothing was reported.</summary>
    [ModelLength]
    public double? PondMaxDepth { get; set; }

    /// <summary>Total water-surface plan area, or null when nothing was reported.</summary>
    [ModelArea]
    public double? PondTotalArea { get; set; }

    /// <summary>
    /// Plan area of level-area ground a gradient compliance card checked, or null when it checked none.
    ///
    /// Nullable, not zero, for the reason at <see cref="PondTotalVolume"/>: a card with no level areas set
    /// and a card whose areas all pass are different answers, and only one is reassuring.
    /// </summary>
    [ModelArea]
    public double? LevelAreaCheckedArea { get; set; }

    /// <summary>Plan area of checked level-area ground over the limit, or null when none was checked.</summary>
    [ModelArea]
    public double? LevelAreaExceedingArea { get; set; }

    /// <summary>
    /// The steepest averaged gradient found in any level area, in degrees like every stored slope, or null
    /// when none was checked.
    /// </summary>
    [UnitFree("An angle in degrees; angles do not change with model units.")]
    public double? LevelAreaSteepestSlopeDegrees { get; set; }

    /// <summary>Plan area of route corridor a gradient compliance card checked, or null when it checked none.</summary>
    [ModelArea]
    public double? RouteCheckedArea { get; set; }

    /// <summary>Checked route area in the ramp band (allowed, but a ramp), or null when none was checked.</summary>
    [ModelArea]
    public double? RouteRampArea { get; set; }

    /// <summary>Checked route area steeper than the ramp limit, or null when none was checked.</summary>
    [ModelArea]
    public double? RouteRunningExceedingArea { get; set; }

    /// <summary>Checked route area with too much cross slope, or null when none was checked.</summary>
    [ModelArea]
    public double? RouteCrossExceedingArea { get; set; }

    /// <summary>Steepest averaged running slope on any route, in degrees, or null when none was checked.</summary>
    [UnitFree("An angle in degrees; angles do not change with model units.")]
    public double? RouteSteepestRunningDegrees { get; set; }

    /// <summary>Steepest averaged cross slope on any route, in degrees, or null when none was checked.</summary>
    [UnitFree("An angle in degrees; angles do not change with model units.")]
    public double? RouteSteepestCrossDegrees { get; set; }

    /// <summary>Walk and ramp runs found between detected landings, or null when no route was followed.</summary>
    public int? RouteRunCount { get; set; }

    /// <summary>Runs that climb too far or run too long between landings, or null when none was followed.</summary>
    public int? RouteFailedRunCount { get; set; }

    /// <summary>Landings detected along the routes, or null when no route was followed.</summary>
    public int? RouteLandingCount { get; set; }

    /// <summary>The largest rise of any walk or ramp run, in model units, or null when there was none.</summary>
    [ModelLength]
    public double? RouteLargestRunRise { get; set; }

    /// <summary>
    /// Plan area a curvature card could measure (and so classify), or null when it measured none.
    ///
    /// Nullable, not zero, for the reason at <see cref="PondTotalVolume"/>: "nothing was measured" and
    /// "every face was measured and the shares below cover it" are different answers.
    /// </summary>
    [ModelArea]
    public double? LandformMeasuredArea { get; set; }

    /// <summary>
    /// The landform size the card measured at, in model units: the typed size, or what Auto resolved to.
    /// Null when nothing was measured. Nullable, never NaN, so the document stays serializable.
    /// </summary>
    [ModelLength]
    public double? LandformSize { get; set; }

    /// <summary>
    /// Each landform class's share of <see cref="LandformMeasuredArea"/>, indexed by Core's
    /// <c>LandformClass</c> (Convex, Planar, Concave), or null when
    /// nothing was measured. Shares rather than areas so the array is unit-free: the unit scaler scales
    /// declared double properties, and an area array would silently keep its old units.
    /// </summary>
    public double[]? LandformClassShares { get; set; }

    /// <summary>Delta contour curves the cut/fill analysis drew on its last build.</summary>
    public int CutFillDeltaContourCount { get; set; }

    /// <summary>Balance-line curves — the zero crossing of the cut/fill delta — drawn on the last build.</summary>
    public int CutFillBalanceCurveCount { get; set; }

    /// <summary>Data rows the report table drew on the last build, headings and titles excluded.</summary>
    public int ReportRowCount { get; set; }

    /// <summary>Tables the report table drew — a section that measured nothing is not drawn at all.</summary>
    public int ReportTableCount { get; set; }

    [ModelLength(OwnerDependent = true)]
    public double SampleMinValue { get; set; }

    [ModelLength(OwnerDependent = true)]
    public double SampleMaxValue { get; set; }

    [ModelLength(OwnerDependent = true)]
    public double SampleAverageValue { get; set; }
}
