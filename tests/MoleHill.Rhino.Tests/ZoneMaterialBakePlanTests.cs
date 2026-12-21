using MoleHill.Rhino.Services;
using Xunit;

namespace MoleHill.Rhino.Tests;

public class ZoneMaterialBakePlanTests
{
    private const string Root = "MoleHill Site::Zones";

    private static IReadOnlyDictionary<string, (string Material, bool Assign)> Plan(
        (string LayerPath, string? Material)[] objects,
        Func<string, string, bool>? layerHasMaterial = null,
        Func<string, bool>? layerHasLayerMaterialObjects = null) =>
        ZoneMaterialBakePlan.Plan(
            objects,
            path => ZoneMaterialBakePlan.IsAtOrBelow(path, Root),
            layerHasMaterial ?? ((_, _) => false),
            layerHasLayerMaterialObjects ?? (_ => false));

    [Fact]
    public void Plan_OneMaterialOnATerrainLayer_GoesOnTheLayer()
    {
        var plan = Plan(new[] { ($"{Root}::Paving", (string?)"Concrete"), ($"{Root}::Paving", "concrete") });

        Assert.Equal(("Concrete", true), plan[$"{Root}::Paving"]);
    }

    [Fact]
    public void Plan_MixedMaterials_StayOnTheObjects()
    {
        var plan = Plan(new[] { ($"{Root}::Paving", (string?)"Concrete"), ($"{Root}::Paving", "Grass") });

        Assert.Empty(plan);
    }

    [Fact]
    public void Plan_AMeshWithoutAMaterial_KeepsTheLayerAsItIs()
    {
        var plan = Plan(new[] { ($"{Root}::Paving", (string?)"Concrete"), ($"{Root}::Paving", null) });

        Assert.Empty(plan);
    }

    [Fact]
    public void Plan_SomethingAlreadyRendersByTheLayer_StaysOnTheObjects()
    {
        var plan = Plan(new[] { ($"{Root}::Paving", (string?)"Concrete") }, layerHasLayerMaterialObjects: _ => true);

        Assert.Empty(plan);
    }

    [Fact]
    public void Plan_APickedLayer_IsNeverGivenAMaterial()
    {
        var plan = Plan(new[] { ("Site::Hard landscape", (string?)"Concrete") });

        Assert.Empty(plan);
    }

    [Fact]
    public void Plan_ALayerThatHasTheMaterial_IsUsedWithoutChangingIt()
    {
        var plan = Plan(
            new[] { ("Site::Hard landscape", (string?)"Concrete") },
            layerHasMaterial: (path, material) => path == "Site::Hard landscape" && material == "Concrete",
            layerHasLayerMaterialObjects: _ => true);

        Assert.Equal(("Concrete", false), plan["Site::Hard landscape"]);
    }

    [Theory]
    [InlineData(Root, true)]
    [InlineData(Root + "::Paving", true)]
    [InlineData(Root + " old::Paving", false)]
    [InlineData("Site", false)]
    public void IsAtOrBelow_MatchesWholeLayerNames(string path, bool expected)
    {
        Assert.Equal(expected, ZoneMaterialBakePlan.IsAtOrBelow(path, Root));
    }
}
