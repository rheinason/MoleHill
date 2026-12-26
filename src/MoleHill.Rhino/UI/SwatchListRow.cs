namespace MoleHill.Rhino.UI;

/// <summary>One row of a <see cref="SwatchList"/>: its colour (and, for a section fill, its hatch pattern), its name and a short value on the right.</summary>
internal sealed record SwatchListRow(int Argb, string Name, string Value, string? PatternName = null);
