using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using Xunit;

namespace MoleHill.Rhino.Tests;

/// <summary>
/// The zone card's declared layout: document things are picked with library fields, not drop-downs, the
/// on/off settings are one-line checkboxes, and the hatch's switch is its section's heading.
/// </summary>
public sealed class ZoneCardRowsTests
{
    private static ParameterDescriptor<CollageZoneDefinition> Row(string key) =>
        ZoneParameterCatalog.Rows.Single(row => row.Key == key);

    [Fact]
    public void Rows_AreInTheCardsOrder()
    {
        Assert.Equal(
            new[]
            {
                "boundaries", "priorityByElevation", "material", "buildUp", "drawOutline",
                "hatch", "hatchPattern", "hatchScale", "hatchRotation",
                "output", "outputLayer", "meshPerBoundary",
            },
            ZoneParameterCatalog.Rows.Select(row => row.Key));
    }

    [Fact]
    public void DocumentChoices_ArePickers()
    {
        Assert.Equal(ChoicePicker.MaterialSwatch, Row("material").Picker);
        Assert.Equal(ChoicePicker.Plain, Row("buildUp").Picker);
        Assert.Equal(ChoicePicker.PatternSwatch, Row("hatchPattern").Picker);
        Assert.Equal(ChoicePicker.LayerSwatch, Row("outputLayer").Picker);
    }

    [Theory]
    [InlineData("priorityByElevation")]
    [InlineData("drawOutline")]
    [InlineData("meshPerBoundary")]
    [InlineData("hatchScale")]
    [InlineData("hatchRotation")]
    public void SwitchesAndHatchNumbers_StayOnOneLine(string key) =>
        Assert.True(Row(key).Inline);

    [Fact]
    public void HatchScale_BlankMeansAutomatic() =>
        // It read "0.00", which looked like a scale of nothing.
        Assert.Equal(ParameterKind.OptionalNumber, Row("hatchScale").Kind);

    [Fact]
    public void HatchSection_HeadingSwitchesTheZonesHatch()
    {
        ParameterDescriptor<CollageZoneDefinition> section = Row("hatch");
        var zone = new CollageZoneDefinition { DrawHatch = false };

        Assert.True(section.HasHeaderToggle);
        section.SetBool!(zone, true);
        Assert.True(section.GetBool!(zone));
        Assert.True(zone.DrawHatch);
    }

    [Fact]
    public void HatchSettings_StayVisibleWhileTheHatchIsOff()
    {
        // The section greys them instead, so a closed-off hatch still says what it would draw.
        Assert.All(new[] { "hatchPattern", "hatchScale", "hatchRotation" }, key => Assert.Null(Row(key).VisibleWhen));
    }

    [Fact]
    public void OnlyTheHatchSectionHasAHeadingSwitch() =>
        Assert.Equal(new[] { "hatch" }, ZoneParameterCatalog.Rows.Where(row => row.HasHeaderToggle).Select(row => row.Key));
}
