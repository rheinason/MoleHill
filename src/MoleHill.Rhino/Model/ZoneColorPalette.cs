namespace MoleHill.Rhino.Model;

/// <summary>
/// Starting colours for new zones whose source layer cannot colour them.
///
/// A zone without a colour override takes its source layer's colour, and Rhino's Default layer, like
/// most layers people draw on, is black: every zone then previewed black (backlog H18). A layer colour
/// is still preferred when it says something; this palette fills in when it does not.
/// </summary>
public static class ZoneColorPalette
{
    // Landscape-material hues, distinct from each other in both light and dark viewports.
    private static readonly int[] Colors =
    {
        unchecked((int)0xFF78B464), // lawn green
        unchecked((int)0xFFB0A898), // paving stone
        unchecked((int)0xFF9C6B45), // bed soil
        unchecked((int)0xFF6FA8C8), // water blue
        unchecked((int)0xFFD8B865), // gravel sand
        unchecked((int)0xFF4F7F52), // shrub green
        unchecked((int)0xFFB86F5C), // brick
        unchecked((int)0xFF8A8F99), // asphalt grey
    };

    /// <summary>The first palette colour no zone uses yet; once all are used, cycles by zone count.</summary>
    public static int Next(IReadOnlyCollection<CollageZoneDefinition> existing)
    {
        var used = existing.Where(zone => zone.UseColorOverride).Select(zone => zone.ColorArgb).ToHashSet();
        foreach (int color in Colors)
        {
            if (!used.Contains(color))
                return color;
        }

        return Colors[existing.Count % Colors.Length];
    }

    /// <summary>
    /// Whether a layer colour is too dark to identify a zone. Black is Rhino's default layer colour, so it
    /// usually means "never set" rather than a choice.
    /// </summary>
    public static bool IsUnusableLayerColor(int? argb)
    {
        if (argb is not int value)
            return true;

        int r = (value >> 16) & 0xFF, g = (value >> 8) & 0xFF, b = value & 0xFF;
        return Math.Max(r, Math.Max(g, b)) < 40;
    }

    /// <summary>
    /// Creates a zone coloured by <paramref name="sourceLayerColorArgb"/> when that colour is usable, and by
    /// the next palette colour otherwise.
    /// </summary>
    public static CollageZoneDefinition CreateZone(
        string name,
        IReadOnlyCollection<CollageZoneDefinition> existing,
        string? sourceLayerPath = null,
        int? sourceLayerColorArgb = null)
    {
        var zone = new CollageZoneDefinition { Name = name };
        if (!string.IsNullOrWhiteSpace(sourceLayerPath))
            zone.Boundaries = new SourceReferenceSet { LayerPaths = new List<string> { sourceLayerPath! } };

        if (string.IsNullOrWhiteSpace(sourceLayerPath) || IsUnusableLayerColor(sourceLayerColorArgb))
        {
            zone.UseColorOverride = true;
            zone.ColorArgb = Next(existing);
        }

        return zone;
    }
}
