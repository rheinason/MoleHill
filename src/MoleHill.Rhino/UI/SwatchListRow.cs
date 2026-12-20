namespace MoleHill.Rhino.UI;

/// <summary>One row of a <see cref="SwatchList"/>: its colour, its name and a short value on the right.</summary>
internal sealed record SwatchListRow(int Argb, string Name, string Value);
