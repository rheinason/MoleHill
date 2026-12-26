namespace MoleHill.Core.Analysis;

/// <summary>
/// Reads a number typed with a unit into a field that has one: "100mm" in a field showing metres is 0.1, the
/// way Rhino reads a length. A bare number is in the field's own unit. A unit that does not belong in the field
/// ("100kg", "5%" in a length) refuses the whole text; the unit used to be ignored, so "100mm" in a metre
/// document became 100 m. Slopes have their own reader, <see cref="SlopeInput"/>.
/// </summary>
public static class UnitInput
{
    /// <summary>The length units people type, in metres. Read without regard to case, so MM is millimetres.</summary>
    private static readonly Dictionary<string, double> Lengths = new(StringComparer.OrdinalIgnoreCase)
    {
        ["mm"] = 1e-3, ["millimeter"] = 1e-3, ["millimeters"] = 1e-3, ["millimetre"] = 1e-3, ["millimetres"] = 1e-3,
        ["cm"] = 1e-2, ["centimeter"] = 1e-2, ["centimeters"] = 1e-2, ["centimetre"] = 1e-2, ["centimetres"] = 1e-2,
        ["dm"] = 1e-1, ["decimeter"] = 1e-1, ["decimeters"] = 1e-1, ["decimetre"] = 1e-1, ["decimetres"] = 1e-1,
        ["m"] = 1.0, ["meter"] = 1.0, ["meters"] = 1.0, ["metre"] = 1.0, ["metres"] = 1.0,
        ["km"] = 1e3, ["kilometer"] = 1e3, ["kilometers"] = 1e3, ["kilometre"] = 1e3, ["kilometres"] = 1e3,
        ["in"] = 0.0254, ["inch"] = 0.0254, ["inches"] = 0.0254, ["\""] = 0.0254, ["″"] = 0.0254,
        ["ft"] = 0.3048, ["foot"] = 0.3048, ["feet"] = 0.3048, ["'"] = 0.3048, ["′"] = 0.3048,
        ["yd"] = 0.9144, ["yard"] = 0.9144, ["yards"] = 0.9144,
        ["mi"] = 1609.344, ["mile"] = 1609.344, ["miles"] = 1609.344,
    };

    /// <summary>
    /// Reads <paramref name="text"/> into <paramref name="fieldUnit"/>, the unit the field shows ("m", "m²",
    /// "%", null for a plain number). <paramref name="metersPerUnit"/> is the size of the field's length unit
    /// (of the metre in "m²"), or NaN when the field is not a length or an area; then only its own unit is read.
    /// </summary>
    public static bool TryParse(string? text, string? fieldUnit, double metersPerUnit, out double value)
    {
        if (!UserNumber.TryParseLeading(text, out value, out string typedUnit))
            return false;

        // The field's own unit first, and by exact case: it may be a custom unit that shares a name with one
        // of ours (a survey foot called "ft"), or Mm beside mm.
        if (typedUnit.Length == 0 || string.Equals(typedUnit, fieldUnit, StringComparison.Ordinal))
            return true;

        if (fieldUnit != null)
        {
            (string typedLength, int typedPower) = SplitPower(typedUnit);
            (_, int fieldPower) = SplitPower(fieldUnit);
            if (metersPerUnit > 0.0 && double.IsFinite(metersPerUnit) &&
                typedPower == fieldPower && Lengths.TryGetValue(typedLength, out double typedMeters))
            {
                // Divide rather than multiply by a ratio: 100 mm in metres is then exactly the 0.1 a user types.
                for (int i = 0; i < fieldPower; i++)
                    value = typedMeters < metersPerUnit
                        ? value / (metersPerUnit / typedMeters)
                        : value * (typedMeters / metersPerUnit);
                return double.IsFinite(value);
            }

            if (string.Equals(typedUnit, fieldUnit, StringComparison.OrdinalIgnoreCase) || IsSpelling(typedUnit, fieldUnit))
                return true;
        }

        value = 0.0;
        return false;
    }

    /// <summary>The size in metres of a length unit by name, or NaN when it is not one people type.</summary>
    public static double MetersPer(string? unit) =>
        unit != null && Lengths.TryGetValue(unit, out double meters) ? meters : double.NaN;

    /// <summary>A unit without its exponent, and the exponent: "m²", "m2" and "m^2" are all ("m", 2).</summary>
    public static (string Unit, int Power) SplitPower(string unit)
    {
        if (unit.Length < 2 || unit[^1] is not ('²' or '2' or '³' or '3'))
            return (unit, 1);

        return (unit[..^1].TrimEnd('^').TrimEnd(), unit[^1] is '²' or '2' ? 2 : 3);
    }

    /// <summary>The keyboard spellings of the symbols a field may show.</summary>
    private static bool IsSpelling(string typed, string fieldUnit) => fieldUnit switch
    {
        "°" => typed.ToLowerInvariant() is "deg" or "degree" or "degrees",
        "%" => typed.ToLowerInvariant() is "pct" or "percent",
        _ => false
    };
}
