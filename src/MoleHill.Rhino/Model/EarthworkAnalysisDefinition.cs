namespace MoleHill.Rhino.Model;

public sealed class EarthworkAnalysisDefinition : ReferenceComparisonAnalysisDefinition
{
    public EarthworkAnalysisDefinition()
    {
        Label = "Earthworks";
    }

    /// <summary>Formation (default) measures zones with a build-up at the build-up's underside.</summary>
    public EarthworkSurface MeasureTo { get; set; } = EarthworkSurface.Formation;
}
