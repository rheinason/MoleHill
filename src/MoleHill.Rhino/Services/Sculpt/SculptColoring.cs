using System.Text.Json;
using MoleHill.Core.Analysis;
using MoleHill.Rhino.Model;

namespace MoleHill.Rhino.Services;

/// <summary>
/// What the sculpt session's mesh is coloured by, in the terms the legend and the analysis card read. The
/// default value means it is drawn in the terrain's own colour.
/// </summary>
internal readonly record struct SculptColoring(Guid? Id, string? Label, AnalysisRange? Range, double[]? Distribution)
{
    /// <summary>
    /// Identifies the settings a colouring is made from. A session recolours its whole mesh only when this
    /// changes, so the rebuild after each stroke costs no colour pass while a card edit still shows at once.
    /// </summary>
    public static string Signature(TerrainDefinition terrain)
    {
        AnalysisDefinition? analysis = terrain.ShowAnalysisOutputs
            ? TerrainAnalysisPreviewBuilder.FindColoringAnalysis(terrain)
            : null;
        if (analysis == null)
            return string.Empty;

        // The mesh colours carry the terrain colour's opacity.
        int alpha = System.Drawing.Color.FromArgb(terrain.TerrainColorArgb).A;
        return $"{alpha}|{analysis.GetType().Name}|" +
            JsonSerializer.Serialize(analysis, analysis.GetType(), TerrainSerializer.SharedOptions);
    }
}
