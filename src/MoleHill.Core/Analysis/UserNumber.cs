using System.Globalization;

namespace MoleHill.Core.Analysis;

/// <summary>
/// The one reading and writing of a number a user types or sees, everywhere in MoleHill: panel fields,
/// command prompts, slope fields, labels. Numbers are written with a point, as Rhino writes them whatever
/// the Windows locale. Typed text is read the same way, but a decimal comma ("3,5") is understood on every
/// machine, so a comma-decimal habit, or the numpad decimal key on a fo-FO or de-DE keyboard, is never
/// silently misread.
///
/// Neither reading allows thousands separators. With them, "1.000" (a value this class wrote) would read
/// back as one thousand in a locale whose group separator is the point, and "3.5" as 35.
/// </summary>
public static class UserNumber
{
    private const NumberStyles Styles = NumberStyles.Float;

    /// <summary>Reads a whole string as a number: point decimal first, then the locale's decimal.</summary>
    public static bool TryParse(string? text, out double value)
    {
        value = 0.0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        string trimmed = text.Trim();
        return (double.TryParse(trimmed, Styles, CultureInfo.InvariantCulture, out value) ||
                double.TryParse(trimmed, Styles, CultureInfo.CurrentCulture, out value) ||
                double.TryParse(DecimalComma(trimmed), Styles, CultureInfo.InvariantCulture, out value)) &&
               double.IsFinite(value);
    }

    /// <summary>
    /// A lone comma with no point is a decimal comma on any machine: "3,5" is 3.5 even where Windows writes
    /// a point, because that is what a comma-decimal hand (or a numpad decimal key on such a keyboard)
    /// types. Anything else is left alone, so "1,2,3" is still not a number.
    /// </summary>
    private static string DecimalComma(string text)
    {
        int comma = text.IndexOf(',');
        return comma >= 0 && comma == text.LastIndexOf(',') && !text.Contains('.')
            ? text.Replace(',', '.')
            : text;
    }

    /// <summary>
    /// Reads the number at the start of <paramref name="text"/> and ignores what follows, so a field that
    /// shows its unit ("2.5 m") reads back as 2.5 whether or not the user kept the unit.
    /// </summary>
    public static bool TryParseLeading(string? text, out double value) => TryParseLeading(text, out value, out _);

    /// <summary>As above, also giving what followed the number, trimmed: the unit typed, for <see cref="UnitInput"/>.</summary>
    public static bool TryParseLeading(string? text, out double value, out string rest)
    {
        value = 0.0;
        rest = string.Empty;
        string trimmed = (text ?? string.Empty).Trim();

        // The number is the leading run of number characters; whatever follows is the unit. A run that mixes
        // a comma with a point, or has two commas, is a thousands-separated number ("1,234.5"): refused, not
        // shortened until some prefix ("1,234") happens to parse as 1.234.
        int end = 0;
        while (end < trimmed.Length && (char.IsDigit(trimmed[end]) || trimmed[end] is '.' or ',' or '-' or '+' or 'e' or 'E'))
            end++;
        string token = trimmed[..end];
        int commas = token.Count(c => c == ',');
        if (commas > 1 || (commas == 1 && token.Contains('.')))
            return false;

        // Shorten only within the token, so a dangling exponent ("2.5e") still reads as 2.5.
        for (int length = token.Length; length > 0; length--)
        {
            if (TryParse(token[..length], out value))
            {
                rest = trimmed[length..].Trim();
                return true;
            }
        }

        return false;
    }

    /// <summary>Writes <paramref name="value"/> with a point decimal, using a .NET numeric format.</summary>
    public static string Format(double value, string format) =>
        value.ToString(format, CultureInfo.InvariantCulture);

    /// <summary>Writes <paramref name="value"/> with up to <paramref name="decimals"/> decimals, trailing zeros dropped.</summary>
    public static string Format(double value, int decimals) =>
        Format(value, decimals <= 0 ? "0" : "0." + new string('#', decimals));

    /// <summary>
    /// Writes <paramref name="value"/> with <paramref name="decimals"/> decimals, and up to three more when
    /// that rounding would change a small value visibly: 0.0025 at three decimals is "0.0025", not "0.003",
    /// which reads as a different thickness from the one typed.
    /// </summary>
    public static string FormatLegible(double value, int decimals)
    {
        const double VisibleChange = 0.005;
        for (int places = decimals; double.IsFinite(value) && places <= decimals + 3 && places <= 15; places++)
        {
            double shown = Math.Round(value, places);
            if (shown != 0.0 && Math.Abs(shown - value) <= VisibleChange * Math.Abs(value))
                return Format(value, "F" + places.ToString(CultureInfo.InvariantCulture));
        }

        return Format(value, "F" + decimals.ToString(CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// Appends a unit the way it is written after a number: a symbol unit (%, ‰, °) touches the number
    /// ("25%"), a word or abbreviation is spaced ("2.5 m").
    /// </summary>
    public static string WithUnit(string number, string? unit)
    {
        if (string.IsNullOrEmpty(unit))
            return number;

        return IsSymbolUnit(unit) ? number + unit : number + " " + unit;
    }

    private static bool IsSymbolUnit(string unit) => unit is "%" or "‰" or "°";
}
