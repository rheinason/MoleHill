namespace MoleHill.Rhino.Model;

/// <summary>Runtime summary of the resolved mesh output for one named zone.</summary>
public sealed class ZoneAnalysisSummary
{
    public Guid ZoneId { get; set; }

    public double PlanArea { get; set; }

    public double SurfaceArea { get; set; }

    public double ElevationMinZ { get; set; }

    public double ElevationAverageZ { get; set; }

    public double ElevationMaxZ { get; set; }

    public double SlopeMinPercent { get; set; }

    public double SlopeAveragePercent { get; set; }

    public double SlopeMaxPercent { get; set; }

    public int TriangleCount { get; set; }

    public int OutputCount { get; set; }

    public bool HasEarthwork { get; set; }

    public bool EarthworkIsEstimated { get; set; }

    public double CutVolume { get; set; }

    public double FillVolume { get; set; }

    public double NetVolume => CutVolume - FillVolume;

    /// <summary>True when the zone's cut and fill were measured at its formation level.</summary>
    public bool EarthworkMeasuredToFormation { get; set; }

    /// <summary>The zone's build-up, or null for none.</summary>
    public string? BuildUpName { get; set; }

    /// <summary>The build-up's total thickness: finished surface to formation.</summary>
    public double FormationDepth { get; set; }

    /// <summary>Each build-up layer's quantity, top first.</summary>
    public List<ZoneBuildUpLayerQuantity> BuildUpLayers { get; set; } = new();
}

/// <summary>One build-up layer under a zone: its thickness and volume (plan area times thickness, since
/// thickness is measured straight down).</summary>
public sealed record ZoneBuildUpLayerQuantity(string Name, string? MaterialName, double Thickness, double Volume);
