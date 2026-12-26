namespace MoleHill.Rhino.Model;

/// <summary>
/// Starting section colours for new build-up layers. They all started the same grey, so a new build-up was
/// one grey block in the panel and in every section until each layer had been given a colour by hand.
/// </summary>
public static class BuildUpLayerPalette
{
    // From the surface down: neighbours contrast, and the order suits a paving build-up.
    private static readonly int[] Colors =
    {
        unchecked((int)0xFF7D8791), // paving
        unchecked((int)0xFFE0C67E), // bedding sand
        unchecked((int)0xFFA39684), // base
        unchecked((int)0xFFCDB991), // sub-base
        unchecked((int)0xFF8A6446), // soil
        unchecked((int)0xFF5F6F62), // geotextile, drainage
    };

    /// <summary>The first palette colour the build-up does not use yet; once all are used, cycles by layer count.</summary>
    public static int Next(IReadOnlyCollection<BuildUpLayer> existing)
    {
        var used = existing.Select(layer => layer.SectionColorArgb).ToHashSet();
        foreach (int color in Colors)
        {
            if (!used.Contains(color))
                return color;
        }

        return Colors[existing.Count % Colors.Length];
    }
}
