namespace MoleHill.Rhino.Services;

/// <summary>
/// Decides, at bake, which zone layers carry a zone's material on the layer instead of on each object.
/// A layer takes it when every zone mesh baked onto it has the same material, and putting the material
/// there changes nothing already drawn: the layer has it already, or it is the terrain's own zone layer
/// and nothing on it takes its material from the layer. A layer the user picked is never given a
/// material, because that would restyle their own objects; it is used only when it already has the
/// material. Everything else keeps the material on the object, as before.
/// </summary>
internal static class ZoneMaterialBakePlan
{
    /// <param name="objects">The layer path and material of every zone mesh about to be baked.</param>
    /// <param name="isTerrainLayer">Whether a layer is one of the terrain's own zone layers.</param>
    /// <param name="layerHasMaterial">Whether a layer already has the named material.</param>
    /// <param name="layerHasLayerMaterialObjects">Whether anything on a layer takes its material from it.</param>
    /// <returns>Layer path to material, for the layers that carry it; a layer to give it to is marked
    /// <c>Assign</c>.</returns>
    public static IReadOnlyDictionary<string, (string Material, bool Assign)> Plan(
        IEnumerable<(string LayerPath, string? Material)> objects,
        Func<string, bool> isTerrainLayer,
        Func<string, string, bool> layerHasMaterial,
        Func<string, bool> layerHasLayerMaterialObjects)
    {
        var plan = new Dictionary<string, (string Material, bool Assign)>(StringComparer.OrdinalIgnoreCase);
        foreach (IGrouping<string, (string LayerPath, string? Material)> layer in objects
                     .GroupBy(item => item.LayerPath, StringComparer.OrdinalIgnoreCase))
        {
            List<string?> materials = layer
                .Select(item => string.IsNullOrWhiteSpace(item.Material) ? null : item.Material!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            if (materials.Count != 1 || materials[0] is not string material)
                continue;

            if (layerHasMaterial(layer.Key, material))
                plan[layer.Key] = (material, false);
            else if (isTerrainLayer(layer.Key) && !layerHasLayerMaterialObjects(layer.Key))
                plan[layer.Key] = (material, true);
        }

        return plan;
    }

    /// <summary>Whether a path is the given layer or below it.</summary>
    public static bool IsAtOrBelow(string path, string root) =>
        string.Equals(path, root, StringComparison.OrdinalIgnoreCase) ||
        path.StartsWith(root + "::", StringComparison.OrdinalIgnoreCase);
}
