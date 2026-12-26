using MoleHill.Core.Analysis;
using Xunit;

namespace MoleHill.Core.Tests;

public class UnitInputTests
{
    [Theory]
    [InlineData("0.1", 0.1)]
    [InlineData("0.1 m", 0.1)]
    [InlineData("100mm", 0.1)]
    [InlineData("100 mm", 0.1)]
    [InlineData("100 MM", 0.1)]
    [InlineData("10 cm", 0.1)]
    [InlineData("12,5 cm", 0.125)]
    [InlineData("-50mm", -0.05)]
    [InlineData("1e2mm", 0.1)]
    [InlineData("4in", 0.1016)]
    [InlineData("4\"", 0.1016)]
    [InlineData("2ft", 0.6096)]
    [InlineData("2'", 0.6096)]
    [InlineData("1 km", 1000.0)]
    public void TryParse_MetreField_ConvertsTheTypedUnit(string text, double expected)
    {
        Assert.True(UnitInput.TryParse(text, "m", 1.0, out double value));
        Assert.Equal(expected, value, 12);
    }

    [Theory]
    [InlineData("100kg")]
    [InlineData("5%")]
    [InlineData("3 m²")]
    [InlineData("1:3")]
    [InlineData("1/2 in")]
    [InlineData("5'6\"")]
    [InlineData("1 000")]
    [InlineData("mm")]
    [InlineData("")]
    public void TryParse_TextThatIsNotALength_IsRefused(string text) =>
        Assert.False(UnitInput.TryParse(text, "m", 1.0, out _));

    [Theory]
    [InlineData("0.1m", 100.0)]
    [InlineData("100", 100.0)]
    [InlineData("10cm", 100.0)]
    [InlineData("1in", 25.4)]
    public void TryParse_MillimetreField_ConvertsTheTypedUnit(string text, double expected)
    {
        Assert.True(UnitInput.TryParse(text, "mm", 0.001, out double value));
        Assert.Equal(expected, value, 9);
    }

    [Fact]
    public void TryParse_CustomUnitNamedLikeAKnownOne_IsTheFieldsOwn()
    {
        const double SurveyFoot = 1200.0 / 3937.0;
        Assert.True(UnitInput.TryParse("5 ft", "ft", SurveyFoot, out double value));
        Assert.Equal(5.0, value);
        Assert.True(UnitInput.TryParse("1 m", "ft", SurveyFoot, out value));
        Assert.Equal(1.0 / SurveyFoot, value, 12);
    }

    [Theory]
    [InlineData("5 m²", 5.0)]
    [InlineData("5 m2", 5.0)]
    [InlineData("50000 cm^2", 5.0)]
    public void TryParse_AreaField_ConvertsBySquare(string text, double expected)
    {
        Assert.True(UnitInput.TryParse(text, "m²", 1.0, out double value));
        Assert.Equal(expected, value, 9);
    }

    [Fact]
    public void TryParse_AreaField_RefusesALength() =>
        Assert.False(UnitInput.TryParse("5 m", "m²", 1.0, out _));

    [Theory]
    [InlineData("30°", "°", true)]
    [InlineData("30 deg", "°", true)]
    [InlineData("30 mm", "°", false)]
    [InlineData("30%", "%", true)]
    [InlineData("30 plants/m²", "plants/m²", true)]
    [InlineData("30", null, true)]
    [InlineData("30mm", null, false)]
    [InlineData("30mm", "units", false)]
    public void TryParse_OtherFields_ReadOnlyTheirOwnUnit(string text, string? unit, bool reads) =>
        Assert.Equal(reads, UnitInput.TryParse(text, unit, double.NaN, out _));
}
