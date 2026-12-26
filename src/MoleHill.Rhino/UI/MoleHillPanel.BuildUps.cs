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
// A zone picks a build-up or makes a new one in the builder; editing one afterwards happens here only.
public sealed partial class MoleHillPanel
{
    private const string BuildUpCardKind = "buildup";
    private const string BuildUpLibrarySectionKey = "library";

    /// <summary>The layer each build-up's list has selected, by build-up. Session only, like a card's open state.</summary>
    private readonly Dictionary<Guid, Guid> _selectedBuildUpLayers = new();

    private const string NewBuildUpKey = "new";
    private const string NewBuildUpFromKey = "newFrom";

    /// <summary>The open builder, if any: asking for another build-up replaces it.</summary>
    private BuildUpBuilder? _buildUpBuilder;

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

        var addButton = MakeToolbarButton("Add Build-up", (_, _) => { }, "Make a build-up for this document's zones to pick.");
        addButton.Click += (_, _) => OpenBuildUpBuilder(addButton, NewBuildUp(NextBuildUpName(library)), "Add the build-up to this document.", AddBuildUp);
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
            ? "A build-up is the layers under a zone's finished surface. Add one here, or choose New in a zone's Build-up."
            : "Shared by every terrain in this document. An edit here changes every zone that uses the build-up.");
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
            Summary = () => BuildUpParameterCatalog.Describe(buildUp, users, FormatZoneLength),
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
                body.AddRow(CreateBuildUpEditor(terrain, buildUp, apply => MutateBuildUp(id, apply)));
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
    /// is the library card's body, where <paramref name="edit"/> changes the document, and the builder's,
    /// where it changes a draft.
    /// </summary>
    private Control CreateBuildUpEditor(TerrainDefinition terrain, BuildUpDefinition buildUp, Action<Action<BuildUpDefinition>> edit)
    {
        Guid buildUpId = buildUp.Id;
        int selected = SelectedBuildUpLayerIndex(buildUp);
        var rows = buildUp.Layers
            .Select(layer => new SwatchListRow(layer.SectionColorArgb, layer.Name, FormatZoneLength(layer.Thickness), layer.SectionHatchPatternName))
            .ToList();
        var list = new SwatchList(rows, selected, "No layers");
        ApplyHelp(list, "The build-up's layers, top first. Select one to edit it below.");

        Guid? SelectedLayerId() =>
            list.SelectedIndex >= 0 && list.SelectedIndex < buildUp.Layers.Count ? buildUp.Layers[list.SelectedIndex].Id : null;

        var add = MakeIconButton(PanelButtonIcon.Add, (_, _) =>
        {
            var layer = new BuildUpLayer
            {
                Name = $"Layer {buildUp.Layers.Count + 1}",
                Thickness = DefaultLayerThickness(),
                SectionColorArgb = BuildUpLayerPalette.Next(buildUp.Layers)
            };
            _selectedBuildUpLayers[buildUpId] = layer.Id;
            edit(item => item.Layers.Add(layer));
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
            edit(item => item.Layers.RemoveAll(entry => entry.Id == layerId));
        }, "Remove the selected layer.");
        var up = MakeIconButton(PanelButtonIcon.ChevronUp, (_, _) =>
        {
            if (SelectedLayerId() is Guid layerId)
                edit(item => MoveBuildUpLayer(item, layerId, -1));
        }, "Move the selected layer up.");
        var down = MakeIconButton(PanelButtonIcon.ChevronDown, (_, _) =>
        {
            if (SelectedLayerId() is Guid layerId)
                edit(item => MoveBuildUpLayer(item, layerId, 1));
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
                detail.Content = CreateBuildUpLayerDetail(terrain, buildUp.Layers[list.SelectedIndex], edit);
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

        var layout = new StackLayout
        {
            Orientation = Orientation.Vertical,
            Spacing = UiMetrics.StackGap,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Items =
            {
                listRow,
                detail,
                UiControls.Label(
                    $"Formation {FormatZoneLength(buildUp.TotalThickness)} below the finished surface, measured straight down.",
                    UiLabelRole.Meta,
                    WrapMode.Word)
            }
        };
        return layout;
    }

    /// <summary>The selected layer's settings: name, thickness and colour, then its material and pattern pickers.</summary>
    private Control CreateBuildUpLayerDetail(TerrainDefinition terrain, BuildUpLayer layer, Action<Action<BuildUpDefinition>> edit)
    {
        Guid layerId = layer.Id;

        void Edit(Action<BuildUpLayer> apply) => edit(item =>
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
            // Over the builder when the swatch is in one, or the picker would open behind it.
            Window parent = swatch.ParentWindow is BuildUpBuilder builder ? builder : RhinoEtoApp.MainWindowForDocument(doc);
            if (dialog.ShowDialog(parent) == DialogResult.Ok)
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
    /// The zone card's Build-up row: a picker of the document's build-ups whose list can also make a new one,
    /// from nothing or from the one in use, in the builder. Under it the chosen build-up is drawn, not edited:
    /// it is shared, so its layers are changed on its card in the Build-ups section, which a click opens.
    /// </summary>
    private Control CreateZoneBuildUpRow(
        TerrainDefinition terrain,
        CollageZoneDefinition zone,
        ParameterDescriptor<CollageZoneDefinition> parameter,
        Action<Action<CollageZoneDefinition>> commit)
    {
        Guid terrainId = terrain.TerrainId, zoneId = zone.ZoneId;
        string zoneName = zone.Name;
        RhinoDoc? doc = RhinoDoc.ActiveDoc;
        IReadOnlyList<BuildUpDefinition> library = doc == null ? Array.Empty<BuildUpDefinition>() : _controller.GetBuildUps(doc);
        BuildUpDefinition? current = zone.BuildUpId is Guid id ? library.FirstOrDefault(item => item.Id == id) : null;
        string help = parameter.Help ?? string.Empty;

        List<(string Key, string Label)> options = parameter.ChoiceOptionsFor!(zone).ToList();
        if (doc != null && !_controller.IsBuildUpLibraryUnreadable(doc))
        {
            // Right after None, so a long library does not push them out of sight.
            options.Insert(1, (NewBuildUpKey, "New build-up…"));
            if (current != null)
                options.Insert(2, (NewBuildUpFromKey, $"New from {current.Name}…"));
        }

        var anchor = new Panel();
        void Build(BuildUpDefinition draft) => OpenBuildUpBuilder(anchor, draft, "Add the build-up to this document and use it for this zone.",
            (target, buildUp) => _controller.AddBuildUpForZone(target, terrainId, zoneId, buildUp));
        void Choose(string value)
        {
            if (value == NewBuildUpKey)
                Build(NewBuildUp(UniqueBuildUpName(library, string.IsNullOrWhiteSpace(zoneName) ? "Build-up" : zoneName)));
            else if (value == NewBuildUpFromKey && current != null)
                Build(CopyBuildUp(current, library));
            else
                commit(item => parameter.SetText!(item, value));
        }

        anchor.Content = CreatePickerEditor(
            parameter.Label,
            options,
            parameter.GetText!(zone) ?? ZoneParameterCatalog.DefaultKey,
            Choose,
            help,
            parameter.Picker,
            swatchFor: key => Guid.TryParse(key, out Guid buildUpId) && library.FirstOrDefault(item => item.Id == buildUpId) is { } item
                ? BuildUpStackImage(item)
                : null);
        if (current == null)
            return anchor;

        int users = CountBuildUpUsers(current.Id);
        var view = new BuildUpSectionView(current.Layers, FormatZoneLength);
        ApplyHelp(view, "The build-up's layers to scale, filled as sections draw them. Click to edit them under Build-ups.");
        view.Activated += (_, _) => RevealBuildUp(current.Id);
        return new StackLayout
        {
            Orientation = Orientation.Vertical,
            Spacing = UiMetrics.StackGap,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Items =
            {
                anchor,
                new StackLayout
                {
                    Orientation = Orientation.Vertical,
                    Padding = new Padding(UiMetrics.SpaceLarge, 0, 0, 0),
                    Spacing = UiMetrics.SpaceXSmall,
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    Items =
                    {
                        view,
                        UiControls.Label(
                            SummaryText.Join(
                                $"{FormatZoneLength(current.TotalThickness)} deep",
                                users > 1 ? $"Shared by {users} zones" : string.Empty),
                            UiLabelRole.Meta)
                    }
                }
            }
        };
    }

    /// <summary>Opens the Build-ups section at one build-up's card, unfolding both, and scrolls to it.</summary>
    private void RevealBuildUp(Guid id)
    {
        SectionExpansionPreference.SetExpanded(BuildUpCardKind, BuildUpLibrarySectionKey, true);
        if (_zoneCards.IsCollapsed(id))
            _zoneCards.ToggleCollapsed(id, all: false);
        else
            RebuildZonesLayout(SelectedTerrainOrNull());

        // Once the rebuilt stack is on screen and laid out: before that every card is at the top.
        Application.Instance.AsyncInvoke(() =>
        {
            if (_tabScrollables is not { } scrollables)
                return;

            Scrollable tab = scrollables[_selectedTabIndex];
            tab.UpdateLayout();
            if (_zoneCards.TopOf(id) is int top)
                tab.ScrollPosition = new Point(0, top);
        });
    }

    /// <summary>Opens the builder on a draft. <paramref name="create"/> gets the document it was opened for.</summary>
    private void OpenBuildUpBuilder(Control anchor, BuildUpDefinition draft, string createHelp, Action<RhinoDoc, BuildUpDefinition> create)
    {
        if (RhinoDoc.ActiveDoc is not { } doc || _controller.GetSelectedTerrain(doc) is not { } terrain)
            return;

        _buildUpBuilder?.Close();
        var builder = new BuildUpBuilder(
            doc,
            createHelp,
            draft,
            (buildUp, edit) => CreateBuildUpEditor(terrain, buildUp, edit),
            buildUp => create(doc, buildUp));
        builder.Closed += (_, _) =>
        {
            if (ReferenceEquals(_buildUpBuilder, builder))
                _buildUpBuilder = null;
        };
        _buildUpBuilder = builder;
        builder.ShowUnder(anchor);
    }

    private static BuildUpDefinition NewBuildUp(string name)
    {
        var buildUp = new BuildUpDefinition { Name = name };
        buildUp.Layers.Add(CreateSurfaceLayer());
        return buildUp;
    }

    /// <summary>The one layer a new build-up starts with.</summary>
    private static BuildUpLayer CreateSurfaceLayer() => new()
    {
        Name = "Surface",
        Thickness = DefaultLayerThickness(),
        SectionColorArgb = BuildUpLayerPalette.Next(Array.Empty<BuildUpLayer>())
    };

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

    private void AddBuildUp(RhinoDoc doc, BuildUpDefinition buildUp)
    {
        // Show what was made: the section may still be folded.
        SectionExpansionPreference.SetExpanded(BuildUpCardKind, BuildUpLibrarySectionKey, true);
        _controller.MutateBuildUps(doc, library => library.Add(buildUp), undoDescription: "Add MoleHill Build-up");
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

    private static void MoveBuildUpLayer(BuildUpDefinition buildUp, Guid layerId, int direction)
    {
        int index = buildUp.Layers.FindIndex(layer => layer.Id == layerId);
        int target = index + direction;
        if (index < 0 || target < 0 || target >= buildUp.Layers.Count)
            return;

        (buildUp.Layers[index], buildUp.Layers[target]) = (buildUp.Layers[target], buildUp.Layers[index]);
    }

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
