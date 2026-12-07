using System.Text.Json.Serialization;

namespace MoleHill.Rhino.Model;

public sealed class RetainingWallModifierDefinition : ModifierDefinition
{
    private double _maxWallWidth = 1.0;
    private bool _maxWallWidthWasSet;

    /// <summary>Breaklines only — the historical behaviour, and still the default.</summary>
    public const string BreaklineOnlyMode = "breaklines";

    /// <summary>Insert the rails as breaklines, then batter the terrain away from each rail.</summary>
    public const string GradeMode = "grade";

    public SourceReferenceSet WallCurves { get; set; } = new();

    /// <summary>
    /// Wall tops for freestanding walls: 3D curves drawn over the walls, whose height is the wall top's
    /// elevation wherever they lie over a wall in plan. Any makes the card freestanding, as a Wall Height does;
    /// a wall with no top drawn over it stands by the Wall Height. Empty in every document saved before them.
    /// </summary>
    public SourceReferenceSet WallTops { get; set; } = new();

    /// <summary>
    /// Defaults to the breakline-only behaviour, so a document saved before grading existed
    /// deserializes with no <c>mode</c> key and keeps exactly the result it had.
    /// </summary>
    public string Mode { get; set; } = BreaklineOnlyMode;

    /// <summary>Main (fill) batter slope in degrees for the graded mode.</summary>
    [UnitFree("A slope angle; only the reach scales.")]
    public double SlopeAngle { get; set; } = 33.0;

    /// <summary>Cut-side batter slope override in degrees. 0 = inherit <see cref="SlopeAngle"/>.</summary>
    [UnitFree("A slope angle; only the reach scales.")]
    public double CutSlopeAngle { get; set; }

    /// <summary>Opt-in switch for different batters on the toe and top sides.</summary>
    public bool UseAsymmetricSides { get; set; }

    /// <summary>Toe-side (lower rail) overrides in degrees. 0 = inherit the shared pair.</summary>
    [UnitFree("A slope angle; only the reach scales.")]
    public double ToeCutSlopeAngle { get; set; }

    [UnitFree("A slope angle; only the reach scales.")]
    public double ToeFillSlopeAngle { get; set; }

    /// <summary>Top-side (upper rail) overrides in degrees. 0 = inherit the shared pair.</summary>
    [UnitFree("A slope angle; only the reach scales.")]
    public double TopCutSlopeAngle { get; set; }

    [UnitFree("A slope angle; only the reach scales.")]
    public double TopFillSlopeAngle { get; set; }

    [ModelLength]
    public double MaxDistance { get; set; }

    /// <summary>
    /// Freestanding wall height above the ground. 0 (the default, and every document saved before it existed)
    /// uses the curves' own elevations. A height drapes both curves onto the incoming terrain, where they stay
    /// as breaklines without changing the ground, and stands the solid this high above the higher of the two,
    /// so two curves sketched anywhere make a wall.
    /// </summary>
    [ModelLength]
    public double WallHeight { get; set; }

    /// <summary>
    /// A freestanding wall: a Wall Height or any wall top. Derived, so it is never written to the document.
    /// </summary>
    [JsonIgnore]
    public bool IsFreestanding => WallHeight > 0.0 || WallTops.HasReferences;

    /// <summary>
    /// Derived from <see cref="Mode"/>, so it is never written to the document. A freestanding wall
    /// (<see cref="IsFreestanding"/>) never grades: its rails lie on the ground, so grading from them could
    /// only nudge the ground it is meant to leave alone.
    /// </summary>
    [JsonIgnore]
    public bool GradesTerrain =>
        !IsFreestanding && string.Equals(Mode, GradeMode, StringComparison.OrdinalIgnoreCase);

    [ModelLength]
    public double MaxWallWidth
    {
        get => _maxWallWidth;
        set
        {
            _maxWallWidth = value;
            _maxWallWidthWasSet = true;
        }
    }

    [JsonPropertyName("tolerance")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    [UnitFree("Migration shim: reads as zero and only seeds MaxWallWidth when an old document is loaded.")]
    public double LegacyTolerance
    {
        get => 0.0;
        set
        {
            if (!_maxWallWidthWasSet && value > 0.0)
                _maxWallWidth = value;
        }
    }

    /// <summary>
    /// Pre-schema-30 output layer, kept only so <c>MigrateLayerRouting</c> can carry a customised
    /// path into the document's own layer template. Routing comes from the card's role now.
    /// </summary>
    [JsonPropertyName("outputLayerPath")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? LegacyOutputLayerPath { get; set; }

    public RetainingWallModifierDefinition()
    {
        Label = "Retaining Wall";
    }

    public override IEnumerable<SourceReferenceSet> EnumerateSourceSets()
    {
        yield return WallCurves;
        yield return WallTops;
    }
}
