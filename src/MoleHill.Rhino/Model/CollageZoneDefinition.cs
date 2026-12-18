namespace MoleHill.Rhino.Model;

public sealed class CollageZoneDefinition
{
    public Guid ZoneId { get; set; } = Guid.NewGuid();

    public bool IsEnabled { get; set; } = true;

    public string Name { get; set; } = "Zone";

    public SourceReferenceSet Boundaries { get; set; } = new();

    public int ColorArgb { get; set; } = unchecked((int)0xFF78B464);

    /// <summary>When true, <see cref="ColorArgb"/> overrides the source-layer color for this zone's
    /// output. When false the zone is coloured by its source layer. A new zone whose source layer has no
    /// usable colour (none yet, or black) starts with an override from <see cref="ZoneColorPalette"/>,
    /// because a black zone is indistinguishable from every other black zone.</summary>
    public bool UseColorOverride { get; set; }

    /// <summary>Full path of the document layer the zone's meshes go on. Null (the default) mirrors the
    /// zone's input layer under the terrain's Zones layer.</summary>
    public string? LayerName { get; set; }

    /// <summary>Name of the Rhino render material on the zone's meshes, or null for the layer's material.
    /// Texture mapping and scale belong to the material, set in Rhino.</summary>
    public string? MaterialName { get; set; }

    public bool UseInputElevationForPriority { get; set; } = true;

    /// <summary>True: each separate piece of the zone is its own mesh. False: the pieces on one layer are
    /// joined into one mesh.</summary>
    public bool SplitToSeparateMesh { get; set; } = true;

    /// <summary>The document build-up under this zone's finished surface (<see cref="BuildUpDefinition"/>);
    /// null for none. An id the library no longer holds is reported and treated as none.</summary>
    public Guid? BuildUpId { get; set; }

    /// <summary>Draws the zone's resolved outline as curves draped on the terrain.</summary>
    public bool DrawOutline { get; set; }

    /// <summary>Draws the zone as a flat hatch just above the zone's highest point, for plan drawings.</summary>
    public bool DrawHatch { get; set; }

    /// <summary>The hatch pattern by name; null is Solid.</summary>
    public string? HatchPatternName { get; set; }

    /// <summary>Pattern scale. 0 (the default) derives one from the annotation text height, as section
    /// fills do, because a pattern's native spacing is arbitrary.</summary>
    [UnitFree("A multiple or ratio; unitless.")]
    public double HatchScale { get; set; }

    [UnitFree("An angle in degrees; angles do not change with model units.")]
    public double HatchRotationDegrees { get; set; }
}
