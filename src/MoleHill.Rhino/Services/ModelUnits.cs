using System.Globalization;
using MoleHill.Core.Analysis;
using MoleHill.Shared;
using Rhino;

namespace MoleHill.Rhino.Services;

internal static class ModelUnits
{
    public static string Abbreviation(UnitSystem unitSystem) =>
        ModelUnitContext.GetAbbreviation(unitSystem);

    public static string FormatLength(double value, UnitSystem unitSystem, string format = "F2") =>
        $"{value.ToString(format, CultureInfo.InvariantCulture)} {Abbreviation(unitSystem)}";

    public static string FormatArea(double value, UnitSystem unitSystem, string format = "F2") =>
        $"{value.ToString(format, CultureInfo.InvariantCulture)} {Abbreviation(unitSystem)}\u00b2";

    public static string FormatVolume(double value, UnitSystem unitSystem, string format = "F2") =>
        $"{value.ToString(format, CultureInfo.InvariantCulture)} {Abbreviation(unitSystem)}\u00b3";

    /// <summary>
    /// Reads a number typed into a field showing <paramref name="fieldUnit"/>, converting a typed length unit
    /// ("100mm") to it; see <see cref="UnitInput"/>. The document sizes its own unit, which may be a custom one.
    /// </summary>
    public static bool TryParseTyped(string? text, string? fieldUnit, out double value) =>
        TryParseTyped(text, fieldUnit, ModelUnitContext.FromDocument(RhinoDoc.ActiveDoc), out value);

    internal static bool TryParseTyped(string? text, string? fieldUnit, ModelUnitContext document, out double value)
    {
        double meters = double.NaN;
        if (fieldUnit != null)
        {
            string length = UnitInput.SplitPower(fieldUnit).Unit;
            meters = document.IsSupported && (length == document.Abbreviation || length == Abbreviation(document.UnitSystem))
                ? document.MetersPerModelUnit
                : UnitInput.MetersPer(length);
        }

        return UnitInput.TryParse(text, fieldUnit, meters, out value);
    }

    public static double FromMeters(double meters, UnitSystem unitSystem)
    {
        ModelUnitContext context = ModelUnitContext.FromUnitSystem(unitSystem);
        return context.IsSupported ? context.FromMeters(meters) : meters;
    }

    public static double FromMeters(double meters, ModelUnitContext context) =>
        context.IsSupported ? context.FromMeters(meters) : meters;

    public static double ModelDistanceOrDefault(double value, double defaultMeters, UnitSystem unitSystem)
    {
        if (double.IsFinite(value) && value > 0.0)
            return value;

        return FromMeters(defaultMeters, unitSystem);
    }
}
