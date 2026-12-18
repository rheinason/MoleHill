using System.Globalization;
using Eto.Drawing;
using Eto.Forms;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using MoleHill.Shared;
using MoleHill.Rhino.Services;
using Rhino;
using Rhino.UI;
using BuildUpParam = MoleHill.Rhino.Registry.ParameterDescriptor<MoleHill.Rhino.Model.BuildUpLayer>;

namespace MoleHill.Rhino.UI;

// Zones tab, Build-ups section: the document's library of build-ups (paving, bedding, sub-base...) that
// zones pick from. The library belongs to the document, so every terrain's Zones tab shows the same one.
public sealed partial class MoleHillPanel
{
    private const string BuildUpCardKind = "buildup";
    private const string BuildUpLibrarySectionKey = "library";

    /// <summary>Layers whose details (material, section pattern) are open. Session only, like a card's open state.</summary>
    private readonly HashSet<Guid> _openBuildUpLayers = new();

    /// <summary>
    /// The library: a heading that folds it away (closed by default, so it never pushes the zones apart)
    /// and, when open, one card per build-up.
    /// </summary>
    private void AddBuildUpSection(TerrainDefinition terrain)
    {
        RhinoDoc? doc = RhinoDoc.ActiveDoc;
        if (doc == null)
            return;

        IReadOnlyList<BuildUpDefinition> library = _controller.GetBuildUps(doc);
        bool unreadable = _controller.IsBuildUpLibraryUnreadable(doc);
        bool open = SectionExpansionPreference.IsExpanded(BuildUpCardKind, BuildUpLibrarySectionKey, expandedByDefault: false);

        var addButton = MakeToolbarButton("Add Build-up", (_, _) => AddBuildUp(), "Add a build-up to this document's library.");
        addButton.Enabled = !unreadable;

        var arrow = new DisclosureArrow(open);
        var title = new Panel
        {
            Cursor = Cursors.Pointer,
            Content = new StackLayout
            {
                Orientation = Orientation.Horizontal,
                Spacing = UiMetrics.SpaceSmall,
                VerticalContentAlignment = VerticalAlignment.Center,
                Items =
                {
                    arrow,
                    UiControls.Label("BUILD-UPS", UiLabelRole.Section),
                    UiControls.Label(library.Count == 0 ? "none yet" : library.Count.ToString(CultureInfo.InvariantCulture), UiLabelRole.Meta)
                }
            }
        };
        ApplyHelp(title, "Show or hide the build-ups: the layers under a zone's finished surface. Shared by every terrain in this document.");
        void Toggle()
        {
            SectionExpansionPreference.SetExpanded(BuildUpCardKind, BuildUpLibrarySectionKey, !open);
            RebuildZonesLayout(_controller.GetSelectedTerrain(doc));
        }
        title.MouseDown += (_, e) =>
        {
            if (e.Buttons != MouseButtons.Primary)
                return;

            e.Handled = true;
            Toggle();
        };
        arrow.Activated += (_, _) => Toggle();

        _zoneCards.Add(CreateSectionToolbar("BUILD-UPS", addButton, titleControl: title));
        if (unreadable)
            _zoneCards.AddNote("This document's build-up library could not be read, so it cannot be edited.");
        if (!open)
            return;

        _zoneCards.AddNote(library.Count == 0
            ? "A build-up is the layers under a zone's finished surface. Add one here, or pick New build-up in a zone's Build-up row."
            : "Shared by every terrain in this document. Pick one in a zone's Build-up row.");
        foreach (BuildUpDefinition buildUp in library)
            _zoneCards.AddCard(buildUp.Id, CreateBuildUpCard(terrain, buildUp), UiTheme.BuildUpStripColor);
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
            TypeIcon = CreateBuildUpStackIcon(buildUp),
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

    /// <summary>The card's icon: the build-up in miniature, its layers' section colours stacked to their thickness.</summary>
    private static Control CreateBuildUpStackIcon(BuildUpDefinition buildUp)
    {
        const int height = UiMetrics.IconSize;
        var stack = new StackLayout { Orientation = Orientation.Vertical, Spacing = 0, Width = UiMetrics.CardTypeIconSize };
        List<BuildUpLayer> layers = buildUp.Layers.Where(layer => layer.Thickness > 0).ToList();
        double total = layers.Sum(layer => layer.Thickness);
        if (layers.Count == 0 || total <= 0)
        {
            stack.Items.Add(new Panel { Height = height, Width = UiMetrics.CardTypeIconSize, BackgroundColor = UiTheme.SwatchPlaceholder });
        }
        else
        {
            int used = 0;
            for (int index = 0; index < layers.Count; index++)
            {
                int remaining = height - used;
                int band = index == layers.Count - 1
                    ? remaining
                    : Math.Clamp((int)Math.Round(height * layers[index].Thickness / total), 1, Math.Max(1, remaining - (layers.Count - 1 - index)));
                used += band;
                stack.Items.Add(new Panel
                {
                    Height = band,
                    Width = UiMetrics.CardTypeIconSize,
                    BackgroundColor = ToEtoColor(System.Drawing.Color.FromArgb(layers[index].SectionColorArgb))
                });
            }
        }

        return new Panel
        {
            Padding = new Padding(UiMetrics.SpaceHairline),
            BackgroundColor = UiTheme.MutedText,
            Content = stack
        };
    }

    private Control CreateBuildUpBody(TerrainDefinition terrain, BuildUpDefinition buildUp)
    {
        var layout = UiLayouts.CardBody();
        Guid buildUpId = buildUp.Id;

        var addLayer = MakeIconButton(PanelButtonIcon.Add, (_, _) => MutateBuildUp(buildUpId, item => item.Layers.Add(new BuildUpLayer
        {
            Name = $"Layer {item.Layers.Count + 1}",
            Thickness = DefaultLayerThickness()
        })), "Add a layer at the bottom of the build-up.");
        layout.AddRow(new StackLayout
        {
            Orientation = Orientation.Horizontal,
            Spacing = UiMetrics.SpaceSmall,
            VerticalContentAlignment = VerticalAlignment.Center,
            Items =
            {
                new StackLayoutItem(UiControls.Label("Layers, top first", UiLabelRole.Meta), expand: true),
                addLayer
            }
        });

        for (int index = 0; index < buildUp.Layers.Count; index++)
            layout.AddRow(CreateBuildUpLayerLine(terrain, buildUp, index));

        layout.AddRow(UiControls.Label(
            $"Formation {FormatZoneLength(buildUp.TotalThickness)} below the finished surface, measured straight down.",
            UiLabelRole.Meta,
            WrapMode.Word));
        return layout;
    }

    /// <summary>
    /// One layer as one line (open/close, colour, name, thickness, a menu), its material and section pattern
    /// folded underneath. A three-layer build-up is then five rows, not twenty.
    /// </summary>
    private Control CreateBuildUpLayerLine(TerrainDefinition terrain, BuildUpDefinition buildUp, int position)
    {
        BuildUpLayer layer = buildUp.Layers[position];
        Guid buildUpId = buildUp.Id;
        Guid layerId = layer.Id;
        int count = buildUp.Layers.Count;

        void Edit(Action<BuildUpLayer> apply) => MutateBuildUp(buildUpId, item =>
        {
            BuildUpLayer? target = item.Layers.FirstOrDefault(entry => entry.Id == layerId);
            if (target != null)
                apply(target);
        });

        BuildUpParam Row(string key) => BuildUpParameterCatalog.LineRows.Single(row => row.Key == key);
        BuildUpParam nameRow = Row("name"), thicknessRow = Row("thickness"), colorRow = Row("sectionColor");

        // Colour: a swatch that opens the colour picker.
        int colorArgb = colorRow.GetColor!(layer) ?? BuildUpLayer.DefaultSectionColorArgb;
        var swatch = new Panel
        {
            Width = UiMetrics.IconSize,
            Height = UiMetrics.IconSize,
            BackgroundColor = ToEtoColor(System.Drawing.Color.FromArgb(colorArgb)),
            Cursor = Cursors.Pointer
        };
        var swatchFrame = new Panel { Padding = new Padding(UiMetrics.SpaceHairline), BackgroundColor = UiTheme.MutedText, Content = swatch };
        ApplyHelp(swatchFrame, colorRow.Help ?? string.Empty);
        swatch.MouseDown += (_, e) =>
        {
            if (e.Buttons != MouseButtons.Primary || RhinoDoc.ActiveDoc is not { } doc)
                return;

            var dialog = new ColorDialog { Color = ToEtoColor(System.Drawing.Color.FromArgb(colorArgb)) };
            if (dialog.ShowDialog(RhinoEtoApp.MainWindowForDocument(doc)) == DialogResult.Ok)
                Edit(item => colorRow.SetColor!(item, ToArgb(dialog.Color)));
        };

        // Name, committed on Enter or leaving the field.
        var name = new TextBox { Text = nameRow.GetText!(layer) ?? string.Empty, Width = UiMetrics.FillFieldMin };
        StyleTextBox(name);
        ApplyHelp(name, nameRow.Help ?? string.Empty);
        BindCommittedText(name, () => layer.Name, text => Edit(item => nameRow.SetText!(item, text)));

        // Thickness, with the model unit inside the field like every length row.
        var thickness = new NumberField
        {
            DecimalPlaces = thicknessRow.DecimalPlaces,
            Unit = ResolveUnitSuffix(ParameterUnits.Effective(thicknessRow, typeof(BuildUpLayer))),
            MinValue = thicknessRow.Min ?? 0,
            Increment = DefaultLayerThickness() / 10,
            Value = thicknessRow.GetNumber!(layer),
            Width = UiMetrics.NumericField
        };
        ApplyHelp(thickness.TextBox, thicknessRow.Help ?? string.Empty);
        double committed = thickness.Value;
        thickness.ValueChanged += (_, _) =>
        {
            if (_isRefreshing || !TerrainCommitGuard.HasMeaningfulNumericChange(committed, thickness.Value))
                return;

            committed = thickness.Value;
            double value = committed;
            Edit(item => thicknessRow.SetNumber!(item, value));
        };

        // Move and remove live in one menu: three buttons on every line would squeeze the name out of a
        // narrow panel.
        IconButton? menuButton = null;
        menuButton = MakeIconButton(PanelButtonIcon.More, (_, _) =>
        {
            var menu = new ContextMenu();
            var up = new ButtonMenuItem { Text = "Move Up", Enabled = position > 0 };
            up.Click += (_, _) => MoveBuildUpLayer(buildUpId, layerId, -1);
            var down = new ButtonMenuItem { Text = "Move Down", Enabled = position < count - 1 };
            down.Click += (_, _) => MoveBuildUpLayer(buildUpId, layerId, 1);
            var remove = new ButtonMenuItem { Text = "Remove Layer" };
            remove.Click += (_, _) =>
            {
                _openBuildUpLayers.Remove(layerId);
                MutateBuildUp(buildUpId, item => item.Layers.RemoveAll(entry => entry.Id == layerId));
            };
            menu.Items.Add(up);
            menu.Items.Add(down);
            menu.Items.Add(new SeparatorMenuItem());
            menu.Items.Add(remove);
            menu.Show(menuButton!);
        }, "Move this layer up or down, or remove it.");

        // Details: material and section pattern, declared rows through the shared builder, folded in place.
        var details = UiLayouts.CardBody();
        details.Padding = new Padding(UiMetrics.DisclosureSize + UiMetrics.SpaceSmall, 0, 0, UiMetrics.SpaceSmall);
        AddSchemaRows(details, "buildup-layer", layer, BuildUpParameterCatalog.DetailRows, parameter =>
            BuildSchemaRow(terrain, layer, parameter, Edit), terrain);
        bool open = _openBuildUpLayers.Contains(layerId);
        details.Visible = open;

        var arrow = new DisclosureArrow(open);
        ApplyHelp(arrow, $"Show or hide this layer's material and section pattern ({BuildUpParameterCatalog.DescribeDetails(layer)}).");
        void Toggle()
        {
            bool nowOpen = !details.Visible;
            details.Visible = nowOpen;
            arrow.Expanded = nowOpen;
            if (nowOpen)
                _openBuildUpLayers.Add(layerId);
            else
                _openBuildUpLayers.Remove(layerId);
        }
        arrow.MouseDown += (_, e) =>
        {
            if (e.Buttons != MouseButtons.Primary)
                return;

            e.Handled = true;
            Toggle();
        };
        arrow.Activated += (_, _) => Toggle();

        var line = new StackLayout
        {
            Orientation = Orientation.Horizontal,
            Spacing = UiMetrics.SpaceSmall,
            VerticalContentAlignment = VerticalAlignment.Center,
            Items =
            {
                arrow,
                swatchFrame,
                new StackLayoutItem(name, expand: true),
                thickness,
                menuButton
            }
        };

        return new StackLayout
        {
            Orientation = Orientation.Vertical,
            Spacing = 0,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Items = { line, details }
        };
    }

    /// <summary>
    /// The zone card's Build-up row: the declared row's drop-down, whose last choice makes a build-up named after
    /// the zone, assigns it, and opens the library on it (one undo step).
    /// </summary>
    private Control CreateZoneBuildUpRow(
        CollageZoneDefinition zone,
        ParameterDescriptor<CollageZoneDefinition> parameter,
        Action<Action<CollageZoneDefinition>> commit)
    {
        Guid zoneId = zone.ZoneId;
        string zoneName = zone.Name;
        return CreateDropDownEditor(
            parameter.LabelFor?.Invoke(zone) ?? parameter.Label,
            parameter.ChoiceOptionsFor!(zone),
            parameter.GetText!(zone) ?? string.Empty,
            value =>
            {
                if (value != ZoneParameterCatalog.NewBuildUpKey)
                {
                    commit(item => parameter.SetText!(item, value));
                    return;
                }

                if (RhinoDoc.ActiveDoc is not { } doc || _controller.GetSelectedTerrain(doc) is not { } selected)
                    return;

                var buildUp = new BuildUpDefinition { Name = UniqueBuildUpName(_controller.GetBuildUps(doc), string.IsNullOrWhiteSpace(zoneName) ? "Build-up" : zoneName) };
                buildUp.Layers.Add(new BuildUpLayer { Name = "Surface", Thickness = DefaultLayerThickness() });
                SectionExpansionPreference.SetExpanded(BuildUpCardKind, BuildUpLibrarySectionKey, true);
                _controller.AddBuildUpForZone(doc, selected.TerrainId, zoneId, buildUp);
            },
            parameter.Help ?? string.Empty);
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

            BuildUpDefinition copy = BuildUpLibrarySerializer.Clone(library[index]);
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

    /// <summary><paramref name="name"/>, or "name 2", "name 3"... when the library already has it.</summary>
    private static string UniqueBuildUpName(IReadOnlyList<BuildUpDefinition> library, string name)
    {
        string candidate = name;
        for (int n = 2; library.Any(item => string.Equals(item.Name, candidate, StringComparison.OrdinalIgnoreCase)); n++)
            candidate = $"{name} {n}";
        return candidate;
    }

    /// <summary>10 cm in the document's units: a plausible first value, edited at once anyway.</summary>
    private static double DefaultLayerThickness()
    {
        ModelUnitContext unitContext = ModelUnitContext.FromDocument(RhinoDoc.ActiveDoc);
        return unitContext.IsSupported ? unitContext.FromMeters(0.1) : 0.1;
    }
}
