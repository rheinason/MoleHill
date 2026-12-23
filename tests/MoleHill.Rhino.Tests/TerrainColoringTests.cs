using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using MoleHill.Rhino.Services;
using Xunit;

namespace MoleHill.Rhino.Tests;

public class TerrainColoringTests
{
    public static IEnumerable<object[]> ColoringKinds() => AnalysisTypeRegistry.Analyses
        .Where(item => TerrainAnalysisPreviewBuilder.SupportsTerrainPreview(item.Create()))
        .Select(item => new object[] { item.Kind });

    [Theory]
    [MemberData(nameof(ColoringKinds))]
    public void CardOf_AnyColoringAnalysis_KeepsTheSettingsWhileTheCardIsEdited(string kind)
    {
        AnalysisDefinition analysis = AnalysisTypeRegistry.Create(kind)!;
        analysis.AutoColorRange = false;
        analysis.RangeLow = 1.25;
        analysis.RangeHigh = 7.5;
        var terrain = new TerrainDefinition { TerrainColorArgb = unchecked((int)0x80123456) };
        terrain.Analyses.Add(analysis);
        string before = TerrainColoring.KeyOf(terrain, 12.0, 0.01);

        TerrainDefinition card = TerrainColoring.CardOf(terrain);
        analysis.RangeHigh = 9.0;

        Assert.Equal(before, TerrainColoring.KeyOf(card, 12.0, 0.01));
        Assert.NotEqual(before, TerrainColoring.KeyOf(terrain, 12.0, 0.01));
        Assert.Equal(analysis.Id, card.Analyses.Single().Id);
    }

    [Theory]
    [MemberData(nameof(ColoringKinds))]
    public void ReadsOtherGeometry_AgreesWithTheSourcesOfTheCard(string kind)
    {
        var terrain = new TerrainDefinition();
        terrain.Analyses.Add(AnalysisTypeRegistry.Create(kind)!);

        // The worker is handed only what a card lists, and only when it says it reads something.
        Assert.Equal(terrain.Analyses[0].EnumerateSourceSets().Any(), TerrainColoring.ReadsOtherGeometry(terrain));
    }

    [Fact]
    public void HasColors_HiddenAnalyses_IsPlain()
    {
        var terrain = new TerrainDefinition { ShowAnalysisOutputs = false };
        terrain.Analyses.Add(new SlopeAnalysisDefinition());

        Assert.False(TerrainColoring.HasColors(terrain));
    }
}
