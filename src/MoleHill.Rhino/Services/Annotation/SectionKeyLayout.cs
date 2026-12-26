namespace MoleHill.Rhino.Services;

/// <summary>
/// Where the build-up rows of a section's key go. The key sits under the section, line samples first; eight
/// or ten build-up layers stacked under those made the key taller than the drawing. They are set in columns
/// to the right of the line samples instead, in as few rows as fit the section's width. Where that does not
/// fit, they stack under the line samples.
///
/// <para>All lengths are in text heights. Text widths are estimated on the generous side, because the
/// annotation style, not the build, decides the font.</para>
/// </summary>
internal static class SectionKeyLayout
{
    /// <summary>Sample box and gap before a row's text.</summary>
    public const double TextOffset = 2.5;

    private const double ColumnGap = 1.5;
    private const double WidthPerCharacter = 0.75;

    /// <summary>One entry's place: its row, counted from the key's first, and the offset of its left edge.</summary>
    public readonly record struct Place(int Row, double Offset);

    /// <param name="lineTexts">The line samples' texts, one row each from the top.</param>
    /// <param name="layerTexts">The build-up layers' names, in key order.</param>
    /// <param name="width">The section's width.</param>
    /// <returns>A place per layer, and how many rows the whole key takes.</returns>
    public static (IReadOnlyList<Place> Places, int Rows) Arrange(
        IReadOnlyList<string> lineTexts,
        IReadOnlyList<string> layerTexts,
        double width)
    {
        if (layerTexts.Count == 0)
            return (Array.Empty<Place>(), lineTexts.Count);

        double start = lineTexts.Count == 0 ? 0.0 : ColumnWidth(lineTexts) + ColumnGap;
        for (int rows = Math.Max(1, lineTexts.Count); ; rows++)
        {
            var places = new List<Place>(layerTexts.Count);
            double left = start, right = start;
            for (int first = 0; first < layerTexts.Count; first += rows)
            {
                List<string> column = layerTexts.Skip(first).Take(rows).ToList();
                for (int row = 0; row < column.Count; row++)
                    places.Add(new Place(row, left));
                right = left + ColumnWidth(column);
                left = right + ColumnGap;
            }

            if (right <= width)
                return (places, rows);
            if (rows >= layerTexts.Count)
                break;
        }

        return (
            Enumerable.Range(0, layerTexts.Count).Select(index => new Place(lineTexts.Count + index, 0.0)).ToList(),
            lineTexts.Count + layerTexts.Count);
    }

    private static double ColumnWidth(IEnumerable<string> texts) =>
        TextOffset + (WidthPerCharacter * texts.Max(text => text.Length));
}
