using MoleHill.Rhino.Model;
using MoleHill.Rhino.Services;
using Rhino;
using RhinoObjectType = Rhino.DocObjects.ObjectType;
using ZoneParam = MoleHill.Rhino.Registry.ParameterDescriptor<MoleHill.Rhino.Model.CollageZoneDefinition>;

namespace MoleHill.Rhino.Registry;

/// <summary>
/// The zone card's rows. Zones are one type, not a family, so they have no descriptor registry; they
/// still declare their rows here and render through the shared schema builder like every other card.
/// </summary>
internal static class ZoneParameterCatalog
{
    /// <summary>The choice key for "no picked layer" and "no material".</summary>
    public const string DefaultKey = "";

    public static IReadOnlyList<ZoneParam> Rows { get; } = new[]
    {
        ZoneParam.Sources(
            "boundaries",
            "Zone Area",
            zone => zone.Boundaries,
            RhinoObjectType.Curve | RhinoObjectType.Hatch,
            "Assign the closed curves, hatches and layers that define this zone's area."),
        ZoneParam.Bool(
            "priorityByElevation",
            "Priority by elevation",
            zone => zone.UseInputElevationForPriority,
            (zone, value) => zone.UseInputElevationForPriority = value,
            "When on, zones with higher source geometry win where two zones overlap. Useful when compositing " +
            "objects at different elevations (e.g. a raised platform on flat terrain). When off, the zone " +
            "lower in the list wins."),

        ZoneParam.Section("output", "Output", summary: DescribeOutput),
        ZoneParam.Choice(
            "outputLayer",
            "Layer",
            options: null,
            zone => zone.LayerName ?? DefaultKey,
            (zone, value) => zone.LayerName = string.IsNullOrWhiteSpace(value) ? null : value,
            "The layer the zone's meshes go on. By default they go under the terrain's Zones layer, on a " +
            "layer named after the zone's input layer. A picked layer also colours the zone unless it has " +
            "a colour override.",
            optionsFor: zone => LayerOptions(zone.LayerName)),
        ZoneParam.Choice(
            "material",
            "Material",
            options: null,
            zone => zone.MaterialName ?? DefaultKey,
            (zone, value) => zone.MaterialName = string.IsNullOrWhiteSpace(value) ? null : value,
            "The Rhino render material on the zone's meshes, shown in Rendered views and kept when baked. " +
            "Its texture mapping and scale are set in Rhino's material editor.",
            optionsFor: zone => MaterialOptions(zone.MaterialName)),
        ZoneParam.Bool(
            "meshPerBoundary",
            "Mesh per boundary",
            zone => zone.SplitToSeparateMesh,
            (zone, value) => zone.SplitToSeparateMesh = value,
            "On: each closed boundary's area is its own mesh. Off: the zone's areas on one layer are joined " +
            "into one mesh."),

        ZoneParam.Section("planDrawing", "Plan Drawing", summary: DescribePlanDrawing),
        ZoneParam.Bool(
            "drawOutline",
            "Outline",
            zone => zone.DrawOutline,
            (zone, value) => zone.DrawOutline = value,
            "Draw the zone's outline as curves on the terrain, after overlaps are resolved. Outlines go on " +
            "the terrain's Zones Outlines layers."),
        ZoneParam.Bool(
            "drawHatch",
            "Hatch",
            zone => zone.DrawHatch,
            (zone, value) => zone.DrawHatch = value,
            "Draw the zone as a flat hatch in the zone's colour, just above the zone's highest point, for " +
            "plan drawings in Top view. Hatches go on the terrain's Zones Hatches layers, so they can be " +
            "turned off for 3D views. The Hatches switch in the tab's toolbar stops every zone's hatch " +
            "being built, which saves time while you work."),
        ZoneParam.Choice(
            "hatchPattern",
            "Pattern",
            options: null,
            zone => HatchPatternService.ResolvePatternName(zone.HatchPatternName, HatchPatternService.SolidPatternName),
            (zone, value) => zone.HatchPatternName = string.IsNullOrWhiteSpace(value) ? null : value,
            "The hatch pattern. Patterns in the document are listed, as well as Rhino's built-in ones.",
            visibleWhen: zone => zone.DrawHatch,
            optionsFor: zone => HatchPatternOptions(zone.HatchPatternName)),
        ZoneParam.Number(
            "hatchScale",
            "Pattern Scale",
            zone => zone.HatchScale,
            (zone, value) => zone.HatchScale = value,
            "Scale of the hatch pattern. 0 picks a scale from the annotation text height, so the pattern " +
            "reads at the drawing's scale.",
            min: 0,
            decimalPlaces: 2,
            visibleWhen: zone => zone.DrawHatch),
        ZoneParam.Number(
            "hatchRotation",
            "Pattern Rotation",
            zone => zone.HatchRotationDegrees,
            (zone, value) => zone.HatchRotationDegrees = value,
            "Rotation of the hatch pattern, for example to line paving up with a building.",
            min: -360,
            max: 360,
            decimalPlaces: 1,
            unit: ParameterUnit.Degrees,
            visibleWhen: zone => zone.DrawHatch),
    };

    private static string? DescribeOutput(CollageZoneDefinition zone) =>
        SummaryText.Join(
            string.IsNullOrWhiteSpace(zone.LayerName) ? null : AnalysisFormatting.GetLeafLayerName(zone.LayerName!),
            string.IsNullOrWhiteSpace(zone.MaterialName) ? null : zone.MaterialName);

    private static string? DescribePlanDrawing(CollageZoneDefinition zone) =>
        SummaryText.Join(
            zone.DrawOutline ? "Outline" : null,
            zone.DrawHatch ? "Hatch" : null);

    /// <summary>Every document layer by full path, after the default.</summary>
    private static IReadOnlyList<(string Key, string Label)> LayerOptions(string? current)
    {
        var doc = RhinoDoc.ActiveDoc;
        return LayerOptions(
            doc == null
                ? Array.Empty<string>()
                : doc.Layers.Where(layer => layer != null && !layer.IsDeleted && !layer.IsReference).Select(layer => layer.FullPath),
            current);
    }

    /// <summary>The default, then <paramref name="layerPaths"/>. A picked layer that no longer exists stays
    /// listed, so the row still says what the zone asks for.</summary>
    internal static IReadOnlyList<(string Key, string Label)> LayerOptions(IEnumerable<string> layerPaths, string? current)
    {
        var options = new List<(string Key, string Label)> { (DefaultKey, "Zones layer (default)") };
        options.AddRange(layerPaths.Select(path => (path, path)));
        return WithCurrent(options, current);
    }

    private static IReadOnlyList<(string Key, string Label)> MaterialOptions(string? current)
    {
        var doc = RhinoDoc.ActiveDoc;
        return MaterialOptions(
            doc == null
                ? Array.Empty<string>()
                : doc.RenderMaterials.Select(material => material?.DisplayName ?? material?.Name ?? string.Empty),
            current);
    }

    /// <summary>The default, then the material names in order, without the display materials MoleHill makes
    /// for itself (named <c>__MoleHill...</c>).</summary>
    internal static IReadOnlyList<(string Key, string Label)> MaterialOptions(IEnumerable<string> materialNames, string? current)
    {
        var names = new SortedSet<string>(
            materialNames.Where(name => !string.IsNullOrWhiteSpace(name) && !name.StartsWith("__MoleHill", StringComparison.Ordinal)),
            StringComparer.OrdinalIgnoreCase);
        var options = new List<(string Key, string Label)> { (DefaultKey, "Layer material (default)") };
        options.AddRange(names.Select(name => (name, name)));
        return WithCurrent(options, current);
    }

    private static IReadOnlyList<(string Key, string Label)> HatchPatternOptions(string? current)
    {
        var doc = RhinoDoc.ActiveDoc;
        return HatchPatternOptions(
            doc == null
                ? Array.Empty<string>()
                : doc.HatchPatterns.Where(pattern => pattern != null && !pattern.IsDeleted).Select(pattern => pattern.Name),
            current);
    }

    /// <summary>Rhino's built-in patterns, which MoleHill adds to the document on use, and the document's own.</summary>
    internal static IReadOnlyList<(string Key, string Label)> HatchPatternOptions(IEnumerable<string> documentPatterns, string? current)
    {
        var names = new SortedSet<string>(HatchPatternService.BuiltInPatternNames, StringComparer.OrdinalIgnoreCase);
        foreach (string name in documentPatterns.Where(name => !string.IsNullOrWhiteSpace(name)))
            names.Add(name);

        var options = names.Select(name => (name, name)).ToList();
        return WithCurrent(options, HatchPatternService.ResolvePatternName(current, HatchPatternService.SolidPatternName));
    }

    private static IReadOnlyList<(string Key, string Label)> WithCurrent(
        List<(string Key, string Label)> options,
        string? current)
    {
        if (!string.IsNullOrWhiteSpace(current) &&
            !options.Any(option => string.Equals(option.Key, current, StringComparison.OrdinalIgnoreCase)))
            options.Add((current!, $"{current} (missing)"));

        return options;
    }
}
