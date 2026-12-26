using MoleHill.Rhino.Model;
using MoleHill.Rhino.Services;
using BuildUpParam = MoleHill.Rhino.Registry.ParameterDescriptor<MoleHill.Rhino.Model.BuildUpLayer>;

namespace MoleHill.Rhino.Registry;

/// <summary>
/// The rows of one layer in a build-up. A build-up is a document library entry, not a terrain card, but its
/// layers are still declared rows. The layers are a list (colour, name and thickness per row, the
/// <see cref="LineRows"/>), and the selected layer is edited under it: its line rows, then its
/// <see cref="DetailRows"/> (material, section pattern) as pickers through the shared schema builder.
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

    /// <summary>The selected layer's pickers, under its name, thickness and colour.</summary>
    public static IReadOnlyList<BuildUpParam> DetailRows { get; } = new[]
    {
        BuildUpParam.Choice(
            "material",
            "Material",
            options: null,
            layer => layer.MaterialName ?? ZoneParameterCatalog.DefaultKey,
            (layer, value) => layer.MaterialName = string.IsNullOrWhiteSpace(value) ? null : value,
            "The Rhino render material the layer is made of. It names the layer's material in zone results.",
            optionsFor: layer => ZoneParameterCatalog.MaterialOptions(layer.MaterialName, "None"),
            picker: ChoicePicker.MaterialSwatch),
        BuildUpParam.Choice(
            "sectionPattern",
            "Pattern",
            options: null,
            layer => HatchPatternService.ResolvePatternName(layer.SectionHatchPatternName, HatchPatternService.SolidPatternName),
            (layer, value) => layer.SectionHatchPatternName = string.IsNullOrWhiteSpace(value) ? null : value,
            "The hatch pattern the layer's band is drawn with in sections.",
            optionsFor: layer => ZoneParameterCatalog.HatchPatternOptions(layer.SectionHatchPatternName),
            picker: ChoicePicker.PatternSwatch),
    };

    /// <summary>One line for a build-up card: its depth, its layers and how many zones an edit reaches. The
    /// layer names were here too, and never fitted.</summary>
    public static string Describe(BuildUpDefinition buildUp, int users, Func<double, string> formatLength) =>
        SummaryText.Join(
            formatLength(buildUp.TotalThickness),
            buildUp.Layers.Count == 1 ? "1 layer" : $"{buildUp.Layers.Count} layers",
            users switch { 0 => "Not used", 1 => "1 zone", _ => $"{users} zones" });
}
