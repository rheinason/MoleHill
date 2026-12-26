namespace MoleHill.Rhino.Model;

/// <summary>
/// The closed set of destinations MoleHill generates output for.
///
/// A role is the stable answer to "where does this kind of output go, and what does it look like" —
/// the layer path and the appearance both hang off it, and both are declared once in
/// <see cref="MoleHill.Rhino.Registry.LayerRoleRegistry"/> and bound to real layers by the active
/// layer template. Nothing in the build pipeline may hardcode or plumb a layer path.
///
/// Public because <see cref="LayerTemplateEntry.Roles"/> serializes the id, not this enum: renaming a
/// member here is safe, but renaming its registry id breaks every saved template.
/// </summary>
public enum LayerRole
{
    // ── Roots ────────────────────────────────────────────────────────────────
    Terrain,
    Auxiliary,
    Annotation,

    /// <summary>Zone meshes. A prefix role: the zone's input layer path is appended to it.</summary>
    Zones,

    /// <summary>Zone outline curves. A prefix role like <see cref="Zones"/>.</summary>
    ZoneOutlines,

    /// <summary>Flat plan hatches of the zones. A prefix role like <see cref="Zones"/>.</summary>
    ZoneHatches,
    ZoneFormation,

    /// <summary>Build-up layers as closed solids. A prefix role: the build-up's and layer's names are appended.</summary>
    ZoneLayerSolids,

    Scatter,

    // ── Auxiliary family ─────────────────────────────────────────────────────
    Walls,
    GradingAuxiliary,

    // ── Drawing families under Annotation ────────────────────────────────────
    Contours,
    ContoursMajor,
    ContoursMinor,

    /// <summary>Contours of a cut/fill delta — depths, not elevations.</summary>
    CutFillContours,

    /// <summary>Where the cut/fill delta crosses zero: the line cut and fill balance along.</summary>
    BalanceLine,

    Waterflow,

    /// <summary>Catchment boundary polygons — the divides between drainage basins.</summary>
    Catchments,

    /// <summary>A catchment's longest downhill flow path, from its high point to its outlet.</summary>
    CatchmentFlowPaths,

    /// <summary>Shorelines of closed depressions, at the level each overflows at.</summary>
    Ponding,

    /// <summary>Markers where a depression overflows.</summary>
    PondingSpillPoints,

    /// <summary>The drawn quantity-summary table: its rules and its text.</summary>
    ReportTable,

    /// <summary>The drawn key to the analysis colouring the terrain: its swatches, outlines and text.</summary>
    Legend,

    Labels,

    /// <summary>Marker block instances.</summary>
    Markers,

    /// <summary>Marker value text. Shares the marker layer unless bound separately.</summary>
    MarkerLabels,

    // ── Section drawing family ───────────────────────────────────────────────
    /// <summary>The proposed profile — the subject of a section drawing.</summary>
    Sections,
    SectionsExisting,
    SectionsCuts,
    SectionsGrid,
    SectionsTicks,
    SectionsLabels,
    SectionsCutFill,
    SectionsCutFillCut,
    SectionsCutFillFill,
    SectionsBuildUps
}
