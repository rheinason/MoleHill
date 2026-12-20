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

    /// <summary>The layer each build-up's list has selected, by build-up. Session only, like a card's open state.</summary>
    private readonly Dictionary<Guid, Guid> _selectedBuildUpLayers = new();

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
            ? "A build-up is the layers under a zone's finished surface. Add one here, or press + beside a zone's Build-up."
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
            Body = () =>
            {
                // The card body's own padding, which the zone card's editor gets from the zone's body.
                var body = UiLayouts.CardBody();
                body.AddRow(CreateBuildUpEditor(terrain, buildUp));
                return body;
            }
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

    /// <summary>
    /// A build-up's layers, edited the Blender way: a list (colour, name, thickness per layer) with add,
    /// remove and move buttons beside it, and the selected layer's settings once, under it. The same editor
    /// is the library card's body and sits under a zone's Build-up picker.
    /// </summary>
    private Control CreateBuildUpEditor(TerrainDefinition terrain, BuildUpDefinition buildUp)
    {
        Guid buildUpId = buildUp.Id;
        int selected = SelectedBuildUpLayerIndex(buildUp);
        var rows = buildUp.Layers
            .Select(layer => new SwatchListRow(layer.SectionColorArgb, layer.Name, FormatZoneLength(layer.Thickness)))
            .ToList();
        var list = new SwatchList(rows, selected, "No layers");
        ApplyHelp(list, "The build-up's layers, top first. Select one to edit it below.");

        Guid? SelectedLayerId() =>
            list.SelectedIndex >= 0 && list.SelectedIndex < buildUp.Layers.Count ? buildUp.Layers[list.SelectedIndex].Id : null;

        var add = MakeIconButton(PanelButtonIcon.Add, (_, _) =>
        {
            var layer = new BuildUpLayer { Name = $"Layer {buildUp.Layers.Count + 1}", Thickness = DefaultLayerThickness() };
            _selectedBuildUpLayers[buildUpId] = layer.Id;
            MutateBuildUp(buildUpId, item => item.Layers.Add(layer));
        }, "Add a layer at the bottom of the build-up.");
        var remove = MakeIconButton(PanelButtonIcon.Remove, (_, _) =>
        {
            if (SelectedLayerId() is not Guid layerId)
                return;

            int index = list.SelectedIndex;
            Guid? next = index + 1 < buildUp.Layers.Count ? buildUp.Layers[index + 1].Id : index > 0 ? buildUp.Layers[index - 1].Id : null;
            if (next is Guid nextId)
                _selectedBuildUpLayers[buildUpId] = nextId;
            else
                _selectedBuildUpLayers.Remove(buildUpId);
            MutateBuildUp(buildUpId, item => item.Layers.RemoveAll(entry => entry.Id == layerId));
        }, "Remove the selected layer.");
        var up = MakeIconButton(PanelButtonIcon.ChevronUp, (_, _) =>
        {
            if (SelectedLayerId() is Guid layerId)
                MoveBuildUpLayer(buildUpId, layerId, -1);
        }, "Move the selected layer up.");
        var down = MakeIconButton(PanelButtonIcon.ChevronDown, (_, _) =>
        {
            if (SelectedLayerId() is Guid layerId)
                MoveBuildUpLayer(buildUpId, layerId, 1);
        }, "Move the selected layer down.");

        void UpdateButtons()
        {
            remove.Enabled = list.SelectedIndex >= 0;
            up.Enabled = list.SelectedIndex > 0;
            down.Enabled = list.SelectedIndex >= 0 && list.SelectedIndex < buildUp.Layers.Count - 1;
        }

        var detail = new Panel();
        void ShowSelected()
        {
            UpdateButtons();
            if (SelectedLayerId() is Guid layerId)
            {
                _selectedBuildUpLayers[buildUpId] = layerId;
                detail.Content = CreateBuildUpLayerDetail(terrain, buildUp, buildUp.Layers[list.SelectedIndex]);
            }
            else
            {
                detail.Content = null;
            }
        }

        list.SelectedIndexChanged += (_, _) => ShowSelected();
        ShowSelected();

        var buttons = new StackLayout
        {
            Orientation = Orientation.Vertical,
            Spacing = 0,
            Items = { add, remove, up, down }
        };
        var listRow = new StackLayout
        {
            Orientation = Orientation.Horizontal,
            Spacing = UiMetrics.SpaceSmall,
            VerticalContentAlignment = VerticalAlignment.Top,
            Items = { new StackLayoutItem(list, expand: true), buttons }
        };

        var formation = UiControls.Label(
            $"Formation {FormatZoneLength(buildUp.TotalThickness)} below the finished surface, measured straight down.",
            UiLabelRole.Meta,
            WrapMode.Word);

        return new StackLayout
        {
            Orientation = Orientation.Vertical,
            Spacing = UiMetrics.StackGap,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Items = { listRow, detail, formation }
        };
    }

    /// <summary>The selected layer's settings: name, thickness and colour, then its material and pattern pickers.</summary>
    private Control CreateBuildUpLayerDetail(TerrainDefinition terrain, BuildUpDefinition buildUp, BuildUpLayer layer)
    {
        Guid buildUpId = buildUp.Id;
        Guid layerId = layer.Id;

        void Edit(Action<BuildUpLayer> apply) => MutateBuildUp(buildUpId, item =>
        {
            BuildUpLayer? target = item.Layers.FirstOrDefault(entry => entry.Id == layerId);
            if (target != null)
                apply(target);
        });

        BuildUpParam Row(string key) => BuildUpParameterCatalog.LineRows.Single(row => row.Key == key);
        BuildUpParam nameRow = Row("name"), thicknessRow = Row("thickness"), colorRow = Row("sectionColor");

        var name = new TextBox { Text = nameRow.GetText!(layer) ?? string.Empty, Width = UiMetrics.FillFieldMin };
        StyleTextBox(name);
        ApplyHelp(name, nameRow.Help ?? string.Empty);
        BindCommittedText(name, () => layer.Name, text => Edit(item => nameRow.SetText!(item, text)));

        var thickness = new NumberField
        {
            DecimalPlaces = thicknessRow.DecimalPlaces,
            Unit = ResolveUnitSuffix(ParameterUnits.Effective(thicknessRow, typeof(BuildUpLayer))),
            MinValue = thicknessRow.Min ?? 0,
            Increment = DefaultLayerThickness() / 10,
            Value = thicknessRow.GetNumber!(layer),
            Width = UiMetrics.FillFieldMin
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

        // The layer's section colour: a swatch that opens the colour picker, on the thickness line.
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

        var layout = new StackLayout
        {
            Orientation = Orientation.Vertical,
            Spacing = UiMetrics.StackGap,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Items =
            {
                CreateInlineRow(nameRow.Label, nameRow.Help ?? string.Empty, name),
                CreateInlineRow(thicknessRow.Label, thicknessRow.Help ?? string.Empty, thickness, swatchFrame),
            }
        };
        foreach (BuildUpParam detailRow in BuildUpParameterCatalog.DetailRows)
            layout.Items.Add(BuildSchemaRow(terrain, layer, detailRow, Edit));
        return layout;
    }

    /// <summary>The list row a build-up shows selected: the one last selected, else the top layer.</summary>
    private int SelectedBuildUpLayerIndex(BuildUpDefinition buildUp)
    {
        if (_selectedBuildUpLayers.TryGetValue(buildUp.Id, out Guid layerId))
        {
            int index = buildUp.Layers.FindIndex(layer => layer.Id == layerId);
            if (index >= 0)
                return index;
        }

        return 0;
    }

    /// <summary>
    /// The zone card's Build-up row, Blender's material slot: a picker of the document's build-ups, + to
    /// make one for this zone (or Copy, to give this zone its own copy of the one it uses), x to use none;
    /// and the chosen build-up's layers under it, edited right there.
    /// </summary>
    private Control CreateZoneBuildUpRow(
        TerrainDefinition terrain,
        CollageZoneDefinition zone,
        ParameterDescriptor<CollageZoneDefinition> parameter,
        Action<Action<CollageZoneDefinition>> commit)
    {
        Guid zoneId = zone.ZoneId;
        string zoneName = zone.Name;
        RhinoDoc? doc = RhinoDoc.ActiveDoc;
        IReadOnlyList<BuildUpDefinition> library = doc == null ? Array.Empty<BuildUpDefinition>() : _controller.GetBuildUps(doc);
        BuildUpDefinition? current = zone.BuildUpId is Guid id ? library.FirstOrDefault(item => item.Id == id) : null;
        string help = parameter.Help ?? string.Empty;

        void Assign(BuildUpDefinition buildUp)
        {
            if (RhinoDoc.ActiveDoc is { } activeDoc && _controller.GetSelectedTerrain(activeDoc) is { } selected)
                _controller.AddBuildUpForZone(activeDoc, selected.TerrainId, zoneId, buildUp);
        }

        IconButton make;
        if (current == null)
        {
            make = MakeIconButton(PanelButtonIcon.Add, (_, _) =>
            {
                var buildUp = new BuildUpDefinition { Name = UniqueBuildUpName(library, string.IsNullOrWhiteSpace(zoneName) ? "Build-up" : zoneName) };
                buildUp.Layers.Add(new BuildUpLayer { Name = "Surface", Thickness = DefaultLayerThickness() });
                Assign(buildUp);
            }, "New build-up for this zone, named after it.");
        }
        else
        {
            make = MakeIconButton(PanelButtonIcon.Duplicate, (_, _) => Assign(CopyBuildUp(current, library)),
                "Copy this build-up and use the copy here, so this zone's layers can change without changing other zones'.");
        }

        Control picker = CreatePickerEditor(
            parameter.Label,
            parameter.ChoiceOptionsFor!(zone),
            parameter.GetText!(zone) ?? ZoneParameterCatalog.DefaultKey,
            value => commit(item => parameter.SetText!(item, value)),
            help,
            parameter.Picker,
            swatchFor: key => Guid.TryParse(key, out Guid buildUpId) && library.FirstOrDefault(item => item.Id == buildUpId) is { } item
                ? BuildUpStackImage(item)
                : null,
            make);
        if (current == null)
            return picker;

        return new StackLayout
        {
            Orientation = Orientation.Vertical,
            Spacing = UiMetrics.StackGap,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Items =
            {
                picker,
                new Panel { Padding = new Padding(UiMetrics.SpaceLarge, 0, 0, 0), Content = CreateBuildUpEditor(terrain, current) }
            }
        };
    }

    /// <summary>A build-up as a picker swatch: its layers' colours stacked to their thickness.</summary>
    private static Image BuildUpStackImage(BuildUpDefinition buildUp)
    {
        int size = UiMetrics.IconSize;
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppRgba);
        using var g = new Graphics(bitmap);
        g.FillRectangle(UiTheme.MutedText, 0, 0, size, size);
        List<BuildUpLayer> layers = buildUp.Layers.Where(layer => layer.Thickness > 0).ToList();
        double total = layers.Sum(layer => layer.Thickness);
        int inner = size - 2;
        if (layers.Count == 0 || total <= 0)
        {
            g.FillRectangle(UiTheme.SwatchPlaceholder, 1, 1, inner, inner);
            return bitmap;
        }

        double top = 0;
        foreach (BuildUpLayer layer in layers)
        {
            double band = inner * layer.Thickness / total;
            g.FillRectangle(ToEtoColor(System.Drawing.Color.FromArgb(layer.SectionColorArgb)), 1, 1 + (float)top, inner, (float)Math.Max(1, band));
            top += band;
        }

        return bitmap;
    }

    /// <summary>A copy of <paramref name="source"/> with new ids, named "name copy" (or "name copy 2"...).</summary>
    private static BuildUpDefinition CopyBuildUp(BuildUpDefinition source, IReadOnlyList<BuildUpDefinition> library)
    {
        BuildUpDefinition copy = BuildUpLibrarySerializer.Clone(source);
        copy.Id = Guid.NewGuid();
        copy.Name = UniqueBuildUpName(library, $"{source.Name} copy");
        foreach (BuildUpLayer layer in copy.Layers)
            layer.Id = Guid.NewGuid();
        return copy;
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

            library.Insert(index + 1, CopyBuildUp(library[index], library));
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
