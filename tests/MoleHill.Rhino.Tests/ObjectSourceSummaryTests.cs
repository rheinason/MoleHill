using System;
using MoleHill.Core.Scattering;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using Xunit;

namespace MoleHill.Rhino.Tests;

/// <summary>
/// The source counts heading an Objects card's collapsed summary. Scatter keeps its geometry in
/// Boundaries (Region) or Paths (Curve), not the base Sources set, and its card used to read
/// "0 objects · 0 layers" over a scatter that had placed a hundred blocks.
/// </summary>
public sealed class ObjectSourceSummaryTests
{
    private static SourceReferenceSet Refs(int objects, int layers = 0)
    {
        var set = new SourceReferenceSet();
        for (int i = 0; i < objects; i++) set.ObjectIds.Add(Guid.NewGuid());
        for (int i = 0; i < layers; i++) set.LayerPaths.Add($"Layer {i}");
        return set;
    }

    private static string SourceSummary(TerrainObjectDefinition definition) =>
        ObjectTypeRegistry.ForType(definition.GetType())!.SourceSummary(definition);

    [Fact]
    public void SourceSummary_RegionScatter_CountsBoundaries()
    {
        var scatter = new ScatterObjectDefinition
        {
            SourceMode = ScatterSourceMode.Region,
            Boundaries = Refs(2, 1),
            Paths = Refs(5),
        };

        Assert.Equal("2 objects · 1 layer", SourceSummary(scatter));
    }

    [Fact]
    public void SourceSummary_CurveScatter_CountsPaths()
    {
        var scatter = new ScatterObjectDefinition
        {
            SourceMode = ScatterSourceMode.Curve,
            Boundaries = Refs(2),
            Paths = Refs(1),
        };

        Assert.Equal("1 object · 0 layers", SourceSummary(scatter));
    }

    [Fact]
    public void SourceSummary_PointPlacedType_CountsSources()
    {
        var definition = new LowestPointObjectDefinition { Sources = Refs(3) };

        Assert.Equal("3 objects · 0 layers", SourceSummary(definition));
    }
}
