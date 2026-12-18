using Eto.Forms;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using MoleHill.Shared;
using Rhino;

namespace MoleHill.Rhino.UI;

// Zones tab, Build-ups section: the document's library of build-ups (paving, bedding, sub-base...) that
// zones pick from. The library belongs to the document, so every terrain's Zones tab shows the same one.
public sealed partial class MoleHillPanel
{
    private void AddBuildUpSection(TerrainDefinition terrain)
    {
        RhinoDoc? doc = RhinoDoc.ActiveDoc;
        if (doc == null)
            return;

        bool unreadable = _controller.IsBuildUpLibraryUnreadable(doc);
        var addButton = MakeToolbarButton("Add Build-up", (_, _) => AddBuildUp(), "Add a build-up to this document's library.");
        addButton.Enabled = !unreadable;
        _zoneCards.Add(CreateSectionToolbar("BUILD-UPS", addButton));
        _zoneCards.AddNote(unreadable
            ? "This document's build-up library could not be read, so it cannot be edited."
            : "Shared by every terrain in this document. Pick one in a zone's Output section.");

        foreach (BuildUpDefinition buildUp in _controller.GetBuildUps(doc))
            _zoneCards.AddCard(buildUp.Id, CreateBuildUpCard(terrain, buildUp), UiTheme.ZoneStripColor);
    }

    private Panel CreateBuildUpCard(TerrainDefinition terrain, BuildUpDefinition buildUp)
    {
        Guid id = buildUp.Id;
        int users = CountBuildUpUsers(id);
        return CreateCard(new CardSpec
        {
            Stack = _zoneCards,
            Id = id,
            Name = buildUp.Name,
            NameHelp = "The build-up's name, as zones list it.",
            Rename = text => MutateBuildUp(id, item => item.Name = string.IsNullOrWhiteSpace(text) ? "Build-up" : text.Trim()),
            IsEnabled = true,
            SetEnabled = _ => { },
            HasEnable = false,
            TypeName = "Build-up",
            TypeIcon = UiControls.Label("BU", UiLabelRole.Meta),
            Summary = () => BuildUpParameterCatalog.Describe(buildUp, FormatZoneLength),
            Description = users == 1 ? "Used by 1 zone" : $"Used by {users} zones",
            HandleHelp = "Build-ups are listed in the order they were added.",
            Reorderable = false,
            Duplicate = (() => DuplicateBuildUp(id), "Duplicate this build-up."),
            Delete = (() => DeleteBuildUp(id), users == 0
                ? "Delete this build-up."
                : "Delete this build-up. Zones that use it are built without one until you pick another."),
            Body = () => CreateBuildUpBody(terrain, buildUp)
        });
    }

    private Control CreateBuildUpBody(TerrainDefinition terrain, BuildUpDefinition buildUp)
    {
        var layout = UiLayouts.CardBody();
        Guid buildUpId = buildUp.Id;
        for (int index = 0; index < buildUp.Layers.Count; index++)
        {
            BuildUpLayer layer = buildUp.Layers[index];
            Guid layerId = layer.Id;
            int position = index;

            var up = MakeInlineButton("Up", (_, _) => MoveBuildUpLayer(buildUpId, layerId, -1), "Move this layer up (towards the finished surface).");
            up.Enabled = position > 0;
            var down = MakeInlineButton("Down", (_, _) => MoveBuildUpLayer(buildUpId, layerId, 1), "Move this layer down (towards formation).");
            down.Enabled = position < buildUp.Layers.Count - 1;
            var remove = MakeInlineButton("Remove", (_, _) => MutateBuildUp(buildUpId, item => item.Layers.RemoveAll(entry => entry.Id == layerId)), "Remove this layer.");

            layout.AddRow(new StackLayout
            {
                Orientation = Orientation.Horizontal,
                Spacing = UiMetrics.SpaceMedium,
                VerticalContentAlignment = VerticalAlignment.Center,
                Items =
                {
                    new StackLayoutItem(UiControls.Label($"{position + 1}. {layer.Name}", UiLabelRole.Section), expand: true),
                    up,
                    down,
                    remove
                }
            });
            AddSchemaRows(layout, "buildup-layer", layer, BuildUpParameterCatalog.LayerRows, parameter =>
                BuildSchemaRow(terrain, layer, parameter, apply => MutateBuildUp(buildUpId, item =>
                {
                    BuildUpLayer? target = item.Layers.FirstOrDefault(entry => entry.Id == layerId);
                    if (target != null)
                        apply(target);
                })),
                terrain);
        }

        var addLayer = MakeInlineButton("Add Layer", (_, _) => MutateBuildUp(buildUpId, item => item.Layers.Add(new BuildUpLayer
        {
            Name = $"Layer {item.Layers.Count + 1}",
            Thickness = DefaultLayerThickness()
        })), "Add a layer at the bottom of the build-up.");
        layout.AddRow(addLayer);
        layout.AddRow(UiControls.Label(
            $"Formation {FormatZoneLength(buildUp.TotalThickness)} below the finished surface, measured straight down.",
            UiLabelRole.Meta));
        return layout;
    }

    private void AddBuildUp()
    {
        if (RhinoDoc.ActiveDoc is not { } doc)
            return;

        _controller.MutateBuildUps(doc, library =>
        {
            var buildUp = new BuildUpDefinition { Name = NextBuildUpName(library) };
            buildUp.Layers.Add(new BuildUpLayer { Name = "Surface", Thickness = DefaultLayerThickness() });
            library.Add(buildUp);
        }, undoDescription: "Add MoleHill Build-up");
    }

    private void DuplicateBuildUp(Guid id)
    {
        if (RhinoDoc.ActiveDoc is not { } doc)
            return;

        _controller.MutateBuildUps(doc, library =>
        {
            int index = library.FindIndex(item => item.Id == id);
            if (index < 0)
                return;

            BuildUpDefinition copy = Services.BuildUpLibrarySerializer.Clone(library[index]);
            copy.Id = Guid.NewGuid();
            copy.Name = $"{library[index].Name} copy";
            foreach (BuildUpLayer layer in copy.Layers)
                layer.Id = Guid.NewGuid();
            library.Insert(index + 1, copy);
        }, undoDescription: "Duplicate MoleHill Build-up");
    }

    private void DeleteBuildUp(Guid id)
    {
        if (RhinoDoc.ActiveDoc is not { } doc)
            return;

        // Zones keep the id, so the deletion reads as "missing" on them and one undo restores everything.
        _controller.MutateBuildUps(doc, library => library.RemoveAll(item => item.Id == id), undoDescription: "Delete MoleHill Build-up");
    }

    private void MoveBuildUpLayer(Guid buildUpId, Guid layerId, int direction) =>
        MutateBuildUp(buildUpId, item =>
        {
            int index = item.Layers.FindIndex(layer => layer.Id == layerId);
            int target = index + direction;
            if (index < 0 || target < 0 || target >= item.Layers.Count)
                return;

            (item.Layers[index], item.Layers[target]) = (item.Layers[target], item.Layers[index]);
        });

    private void MutateBuildUp(Guid id, Action<BuildUpDefinition> apply)
    {
        if (RhinoDoc.ActiveDoc is not { } doc)
            return;

        _controller.MutateBuildUps(doc, library =>
        {
            BuildUpDefinition? buildUp = library.FirstOrDefault(item => item.Id == id);
            if (buildUp != null)
                apply(buildUp);
        });
    }

    /// <summary>How many zones, across every terrain in the document, use the build-up.</summary>
    private int CountBuildUpUsers(Guid id)
    {
        RhinoDoc? doc = RhinoDoc.ActiveDoc;
        return doc == null
            ? 0
            : _controller.GetTerrains(doc).Sum(terrain => terrain.Zones.Count(zone => zone.BuildUpId == id));
    }

    private static string NextBuildUpName(IReadOnlyList<BuildUpDefinition> library)
    {
        for (int n = library.Count + 1; ; n++)
        {
            string name = $"Build-up {n}";
            if (library.All(item => !string.Equals(item.Name, name, StringComparison.OrdinalIgnoreCase)))
                return name;
        }
    }

    /// <summary>10 cm in the document's units: a plausible first value, edited at once anyway.</summary>
    private static double DefaultLayerThickness()
    {
        ModelUnitContext unitContext = ModelUnitContext.FromDocument(RhinoDoc.ActiveDoc);
        return unitContext.IsSupported ? unitContext.FromMeters(0.1) : 0.1;
    }
}
