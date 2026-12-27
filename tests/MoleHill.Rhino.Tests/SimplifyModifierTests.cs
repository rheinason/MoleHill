using MoleHill.Core.Engine;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using MoleHill.Rhino.Services;
using Rhino;
using Xunit;

namespace MoleHill.Rhino.Tests;

public sealed class SimplifyModifierTests
{
    [Fact]
    public void Descriptor_DeclaresModelLengthBoundAndPhysicalDefault()
    {
        ModifierTypeDescriptor descriptor = Assert.Single(
            TerrainTypeRegistry.Modifiers, item => item.DefinitionType == typeof(SimplifyModifierDefinition));
        var definition = Assert.IsType<SimplifyModifierDefinition>(descriptor.Create(UnitSystem.Millimeters));

        Assert.Equal("simplify", descriptor.Kind);
        Assert.Equal(50.0, definition.MaximumDeviation, 9);
        ParameterDescriptor<ModifierDefinition> parameter = Assert.Single(
            descriptor.Parameters, item => item.Key == "MaximumDeviation");
        Assert.Equal("MaximumDeviation", parameter.Key);
        Assert.Equal(ParameterUnit.ModelLength, parameter.Unit);
        Assert.Equal(ParameterUnit.None, Assert.Single(
            descriptor.Parameters, item => item.Key == "TargetVertexCount").Unit);
        Assert.Equal(ParameterUnit.Percent, Assert.Single(
            descriptor.Parameters, item => item.Key == "RetainPercentage").Unit);
    }

    [Fact]
    public void Serialize_RoundTrip_PreservesMaximumDeviation()
    {
        var modifier = new SimplifyModifierDefinition
        {
            Mode = SimplifyModifierDefinition.RetainPercentageMode,
            MaximumDeviation = 0.125,
            TargetVertexCount = 12_345,
            RetainPercentage = 37.5
        };

        string json = TerrainSerializer.Serialize([new TerrainDefinition { Modifiers = [modifier] }]);
        var restored = Assert.Single(
            Assert.Single(TerrainSerializer.Deserialize(json)).Modifiers.OfType<SimplifyModifierDefinition>());

        Assert.Equal(0.125, restored.MaximumDeviation, 10);
        Assert.Equal(SimplifyModifierDefinition.RetainPercentageMode, restored.Mode);
        Assert.Equal(12_345, restored.TargetVertexCount);
        Assert.Equal(37.5, restored.RetainPercentage, 10);
    }

    [Fact]
    public void UnitScaler_ScalesMaximumDeviationAsLength()
    {
        var modifier = new SimplifyModifierDefinition { MaximumDeviation = 2.5 };

        TerrainUnitScaler.Scale(modifier, 1000.0);

        Assert.Equal(2500.0, modifier.MaximumDeviation, 9);
    }

    [Theory]
    [InlineData(101, 50.0, 50)]
    [InlineData(101, 100.0, 101)]
    [InlineData(101, 0.0, 0)]
    public void PercentageTarget_UsesDocumentedFloorRounding(int used, double percentage, int expected)
    {
        bool success = SimplifyStage.TryResolvePercentageTarget(
            used, percentage, out int target, out string? failure);

        Assert.True(success, failure);
        Assert.Equal(expected, target);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(100.01)]
    [InlineData(double.NaN)]
    public void PercentageTarget_RejectsOutOfRangeValues(double percentage)
    {
        Assert.False(SimplifyStage.TryResolvePercentageTarget(
            100, percentage, out _, out string? failure));
        Assert.NotNull(failure);
    }
}
