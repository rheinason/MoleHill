using MoleHill.Rhino.Model;
using MoleHill.Rhino.UI;
using Rhino;
using Rhino.Commands;
using Rhino.Input.Custom;

namespace MoleHill.Rhino.Services;

internal static class LayerTemplateCommandService
{
    public static Result RunApplyLayerTemplate(RhinoDoc doc)
    {
        if (!TryChooseTemplate(doc, "Choose layer template", out LayerTemplateDefinition? template, out Result result))
            return result;

        var tables = TablesFor(doc, template!);
        if (tables.Count == 0)
        {
            RhinoApp.WriteLine(
                $"Layer template '{template!.Name}' has a layer root per terrain, and this document has no terrain yet. Create one first.");
            return Result.Nothing;
        }

        ApplyTables(doc, tables);
        return Result.Success;
    }

    /// <summary>
    /// Creates the template's layers and puts its appearance back on the ones that exist. Shared by the
    /// command, for every terrain, and the panel's Apply, for the selected one, so the two cannot differ.
    /// </summary>
    public static void ApplyTables(RhinoDoc doc, IReadOnlyList<LayerRoleTable> tables)
    {
        var (created, restyled) = LayerCreationService.ApplyTemplateToDocument(doc, tables);
        doc.Views.Redraw();
        RhinoApp.WriteLine(created + restyled == 0
            ? $"Layer template '{tables[0].TemplateName}': every layer already matches."
            : $"Applied layer template '{tables[0].TemplateName}' ({created} layer(s) created, {restyled} restyled).");
    }

    public static Result RunEditLayerTemplates(RhinoDoc doc)
    {
        bool saved = LayerTemplateEditorDialog.ShowDialog(doc, MoleHillRhinoPlugin.Instance.LayerTemplateStore);
        return saved ? Result.Success : Result.Cancel;
    }

    /// <summary>
    /// One table per terrain: a template's paths carry the terrain's name, so applying it means
    /// applying it once for each terrain in the document.
    /// </summary>
    private static List<LayerRoleTable> TablesFor(RhinoDoc doc, LayerTemplateDefinition template)
    {
        var tables = TerrainController.Instance.GetTerrains(doc)
            .Select(terrain => LayerRoleTable.Build(template, terrain.Name))
            .ToList();

        // A template with its own literal layout has no token to fill, so it applies without terrains.
        if (tables.Count == 0 && !template.Entries.Any(entry => TerrainLayerNaming.ContainsToken(entry.Path)))
            tables.Add(LayerRoleTable.Build(template));

        return tables;
    }

    private static bool TryChooseTemplate(
        RhinoDoc doc,
        string prompt,
        out LayerTemplateDefinition? template,
        out Result result)
    {
        template = null;
        result = Result.Nothing;

        // The document's own copies win over this machine's templates of the same name, as they do when a
        // terrain is drawn: otherwise this would restyle layers to colours the document does not use.
        var templates = (LayerTemplateDocumentStore.Load(doc)?.Templates ?? new List<EmbeddedLayerTemplate>())
            .Select(embedded => embedded.Template)
            .Concat(MoleHillRhinoPlugin.Instance.LayerTemplateStore.LoadTemplates())
            .DistinctBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (templates.Count == 0)
        {
            RhinoApp.WriteLine("No layer templates are available.");
            return false;
        }

        if (templates.Count == 1)
        {
            template = templates[0];
            return true;
        }

        var getOption = new GetOption();
        getOption.SetCommandPrompt(prompt);
        var optionMap = new Dictionary<int, LayerTemplateDefinition>();
        foreach (var item in templates)
            optionMap[getOption.AddOption(item.Name.Replace(" ", string.Empty))] = item;

        if (getOption.Get() != global::Rhino.Input.GetResult.Option)
        {
            result = getOption.CommandResult();
            return false;
        }

        if (!optionMap.TryGetValue(getOption.OptionIndex(), out template))
        {
            result = Result.Cancel;
            return false;
        }

        return true;
    }
}
