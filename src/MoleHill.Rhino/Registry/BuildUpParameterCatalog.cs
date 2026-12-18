using MoleHill.Rhino.Model;
using MoleHill.Rhino.Services;
using BuildUpParam = MoleHill.Rhino.Registry.ParameterDescriptor<MoleHill.Rhino.Model.BuildUpLayer>;

namespace MoleHill.Rhino.Registry;

/// <summary>
/// The rows of one layer in a build-up card. A build-up is a document library entry, not a terrain card, but
/// its layers are still declared rows. A layer is one compact line (<see cref="LineRows"/>: colour, name and
/// thickness, edited in place) with its <see cref="DetailRows"/> (material, section pattern) folded under it
/// and rendered by the shared schema builder.
/// </summary>
internal static class BuildUpParameterCatalog
{
    /// <summary>Every layer row: the line's, then the details'.</summary>
    public static IReadOnlyList<BuildUpParam> LayerRows => LineRows.Concat(DetailRows).ToArray();

    /// <summary>The layer's line: name, thickness and section colour, in that order.</summary>
    public static IReadOnlyList<BuildUpParam> LineRows { get; } = new[]
    {
        BuildUpParam.Text(
            "name",
            "Name",
            layer => layer.Name,
            (layer, value) => layer.Name = string.IsNullOrWhiteSpace(value) ? "Layer" : value!,
            "What the layer is, for example Paving, Bedding or Sub-base. Shown in zone results and sections."),
        BuildUpParam.Number(
            "thickness",
            "Thickness",
            layer => layer.Thickness,
            (layer, value) => layer.Thickness = value,
            "The layer's thickness, measured straight down. A zone's formation level is its finished surface " +
            "minus the sum of its layers.",
            min: 0,
            decimalPlaces: 3,
            unit: ParameterUnit.ModelLength),
        BuildUpParam.Color(
            "sectionColor",
            "Section Colour",
            layer => layer.SectionColorArgb,
            (layer, value) => layer.SectionColorArgb = value ?? BuildUpLayer.DefaultSectionColorArgb,
            "The colour of the layer's band in sections. Click to change it."),
    };

    /// <summary>The rows folded under a layer's line.</summary>
    public static IReadOnlyList<BuildUpParam> DetailRows { get; } = new[]
    {
        BuildUpParam.Choice(
            "material",
            "Material",
            options: null,
            layer => layer.MaterialName ?? ZoneParameterCatalog.DefaultKey,
            (layer, value) => layer.MaterialName = string.IsNullOrWhiteSpace(value) ? null : value,
            "The Rhino render material the layer is made of. It names the layer's material in zone results.",
            optionsFor: layer => ZoneParameterCatalog.MaterialOptions(layer.MaterialName, "None")),
        BuildUpParam.Choice(
            "sectionPattern",
            "Section Pattern",
            options: null,
            layer => HatchPatternService.ResolvePatternName(layer.SectionHatchPatternName, HatchPatternService.SolidPatternName),
            (layer, value) => layer.SectionHatchPatternName = string.IsNullOrWhiteSpace(value) ? null : value,
            "The hatch pattern the layer's band is drawn with in sections.",
            optionsFor: layer => ZoneParameterCatalog.HatchPatternOptions(layer.SectionHatchPatternName)),
    };

    /// <summary>One line for a closed layer's details: what is set in them.</summary>
    public static string DescribeDetails(BuildUpLayer layer) =>
        SummaryText.Join(
            layer.MaterialName,
            HatchPatternService.ResolvePatternName(layer.SectionHatchPatternName, HatchPatternService.SolidPatternName));

    /// <summary>One line for a collapsed build-up card: its depth and layer names.</summary>
    public static string Describe(BuildUpDefinition buildUp, Func<double, string> formatLength) =>
        SummaryText.Join(
            formatLength(buildUp.TotalThickness),
            buildUp.Layers.Count == 1 ? "1 layer" : $"{buildUp.Layers.Count} layers",
            string.Join(", ", buildUp.Layers.Select(layer => layer.Name)));
}
