using Eto.Drawing;
using Eto.Forms;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using MoleHill.Rhino.Services;
using Rhino;

namespace MoleHill.Rhino.UI;

// Tab strip and tab layouts: the five tabs, lazy rebuild of only the tab on screen, scroll restore, and
// each tab's add toolbar.
public sealed partial class MoleHillPanel : Panel
{
    /// <summary>The five-tab strip, with eye toggles on Zones and Analysis, above the selected tab's scrollable.</summary>
    private Control BuildTabs()
    {
        // ── Custom tab strip with eye toggles on Zones and Analysis ──────
        var tabScrollables = new[]
        {
            BuildScrollable(_modifierCards.Layout),
            BuildScrollable(_objectCards.Layout),
            BuildScrollable(_zoneCards.Layout),
            BuildScrollable(_analysisCards.Layout),
            BuildScrollable(_annotationCards.Layout)
        };

        _tabScrollables = tabScrollables;
        _tabContentPanel = new Panel { Content = tabScrollables[Math.Clamp(_selectedTabIndex, 0, tabScrollables.Length - 1)] };

        void SelectTab(int index)
        {
            _selectedTabIndex = Math.Clamp(index, 0, tabScrollables.Length - 1);
            _tabContentPanel.Content = tabScrollables[_selectedTabIndex];
            RebuildVisibleTabLayout();
        }

        _tabChipMap.Clear();
        _tabChipLabelMap.Clear();

        void UpdateTabSelectionStyles()
        {
            foreach (var (tabIndex, panel) in _tabChipMap)
                panel.BackgroundColor = tabIndex == _selectedTabIndex ? UiTheme.ListSelectionBackground : UiTheme.ToolbarBackground;

            foreach (var (tabIndex, label) in _tabChipLabelMap)
                label.TextColor = tabIndex == _selectedTabIndex ? UiTheme.PrimaryText : UiTheme.MutedText;
        }

        // The tab's view toggle: the panel's visibility eye, meaning "show this tab's results in the
        // viewport" — the same eye as the terrain's own visibility button. The refresh sets its state.
        IconButton MakeTabToggleLabel(string toolTip, Action onClick) =>
            MakeIconButton(PanelButtonIcon.HideOff, (_, _) => onClick(), toolTip);

        // What each tab needs with its label showing, so the strip can tell whether all five fit.
        var tabLabelWidths = new List<float>();

        // Each header's parts, so the strip can switch the tabs between labelled and compact (icons only).
        var tabParts = new List<(Control Header, Panel Main, Panel? Toggle)>();

        Control MakeTabHeader(string text, string purpose, string iconName, int tabIndex, IconButton? toggleLabel = null)
        {
            var textLabel = UiControls.Label(text);
            float textWidth = (textLabel.Font ?? SystemFonts.Default()).MeasureString(text).Width;
            tabLabelWidths.Add(
                2 * UiMetrics.SpaceLarge + UiMetrics.IconSize + UiMetrics.SpaceSmall + textWidth + 2 * UiMetrics.SpaceHairline +
                (toggleLabel == null ? 0 : UiMetrics.SpaceHairline + UiMetrics.SpaceMedium + UiMetrics.Chs(2) + UiMetrics.SpaceLarge));
            var mainRow = new StackLayout
            {
                Orientation = Orientation.Horizontal,
                Spacing = UiMetrics.SpaceSmall,
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Stretch
            };

            var icon = PanelIcons.Load(iconName);
            ImageView? iconView = null;
            if (icon != null)
            {
                iconView = new ImageView
                {
                    Image = icon,
                    Width = UiMetrics.IconSize,
                    Height = UiMetrics.IconSize,
                    Size = new Size(UiMetrics.IconSize, UiMetrics.IconSize)
                };
                mainRow.Items.Add(iconView);
            }

            mainRow.Items.Add(textLabel);
            var mainCentre = new StackLayout
            {
                Orientation = Orientation.Vertical,
                HorizontalContentAlignment = HorizontalAlignment.Center,
                Items = { mainRow }
            };
            var mainPanel = new Panel
            {
                Padding = toggleLabel == null
                    ? new Padding(UiMetrics.SpaceLarge, UiMetrics.SpaceMedium)
                    : new Padding(UiMetrics.SpaceLarge, UiMetrics.SpaceMedium, UiMetrics.SpaceMedium, UiMetrics.SpaceMedium),
                // Centred in the tab (design review Step 79): an icon-only tab wider than its icon left the icon
                // hugging its left edge.
                Content = mainCentre
            };

            var row = new StackLayout
            {
                Orientation = Orientation.Horizontal,
                Spacing = 0,
                VerticalContentAlignment = VerticalAlignment.Center,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                Items =
                {
                    new StackLayoutItem(mainPanel, expand: true)
                }
            };

            Panel? togglePanelPart = null;
            if (toggleLabel != null)
            {
                var divider = new Panel
                {
                    Width = 1,
                    BackgroundColor = UiTheme.MutedText
                };
                var togglePanel = new Panel
                {
                    // Less vertical padding than the tab's label: the view button is taller than the icon and
                    // label beside it, and with the same padding these two tabs stood taller than the rest.
                    Padding = new Padding(UiMetrics.SpaceMedium, UiMetrics.SpaceXSmall, UiMetrics.SpaceLarge, UiMetrics.SpaceXSmall),
                    Content = toggleLabel
                };

                row.Items.Add(divider);
                row.Items.Add(togglePanel);
                togglePanelPart = togglePanel;
            }

            var inner = new Panel
            {
                Content = row
            };
            var outer = new Panel
            {
                BackgroundColor = UiTheme.HeaderBackground,
                Padding = new Padding(UiMetrics.SpaceHairline),
                Content = inner
            };
            // The name stays reachable when the strip is icons only (design review UI-R1).
            mainPanel.ToolTip = $"{text}: {purpose}";

            void SelectThisTab()
            {
                SelectTab(tabIndex);
                UpdateTabSelectionStyles();
            }

            mainPanel.MouseDown += (_, e) =>
            {
                if (e.Buttons == MouseButtons.Primary)
                    SelectThisTab();
            };
            mainRow.MouseDown += (_, e) =>
            {
                if (e.Buttons == MouseButtons.Primary)
                    SelectThisTab();
            };
            mainCentre.MouseDown += (_, e) =>
            {
                if (e.Buttons == MouseButtons.Primary)
                    SelectThisTab();
            };
            textLabel.MouseDown += (_, e) =>
            {
                if (e.Buttons == MouseButtons.Primary)
                    SelectThisTab();
            };
            if (iconView != null)
            {
                iconView.MouseDown += (_, e) =>
                {
                    if (e.Buttons == MouseButtons.Primary)
                        SelectThisTab();
                };
            }

            _tabChipMap[tabIndex] = inner;
            _tabChipLabelMap[tabIndex] = textLabel;
            tabParts.Add((outer, mainPanel, togglePanelPart));

            return outer;
        }

        IconButton MakeZonesViewButton()
        {
            var label = MakeTabToggleLabel("Toggle between terrain mesh and zone meshes.", () =>
            {
                var doc = RhinoDoc.ActiveDoc;
                var terrain = doc == null ? null : _controller.GetSelectedTerrain(doc);
                if (doc == null || terrain == null)
                    return;

                bool showZonesOnly = terrain.ShowZoneMeshes && !terrain.ShowTerrainMesh;
                MutateSelectedTerrain(t =>
                {
                    t.ShowTerrainMesh = showZonesOnly;
                    t.ShowZoneMeshes = !showZonesOnly;
                }, scheduleRebuild: false);
                _controller.RefreshTerrainDisplay(doc, terrain.TerrainId);
                RefreshUi();
            });
            return label;
        }

        IconButton MakeAnalysisVisibilityButton()
        {
            var label = MakeTabToggleLabel("Toggle analysis colors and analysis-owned outputs.", () =>
            {
                var doc = RhinoDoc.ActiveDoc;
                var terrain = doc == null ? null : _controller.GetSelectedTerrain(doc);
                if (doc == null || terrain == null)
                    return;

                bool showAnalysis = !terrain.ShowAnalysisOutputs;
                MutateSelectedTerrain(t => t.ShowAnalysisOutputs = showAnalysis, scheduleRebuild: false);
                RefreshTerrainPreview(terrain.TerrainId);
                RefreshUi();
            });
            return label;
        }

        _zonesEyeButton = MakeZonesViewButton();
        _analysisEyeButton = MakeAnalysisVisibilityButton();

        MakeTabHeader("Modifiers", "shape the terrain, a stack applied from the bottom up.", "TabModifiers", 0);
        MakeTabHeader("Objects", "place and scatter Rhino objects on the terrain.", "TabObjects", 1);
        MakeTabHeader("Zones", "split the terrain into areas with their own layers and colours.", "TabZones", 2, _zonesEyeButton);
        MakeTabHeader("Analysis", "measure the terrain: slope, elevation, cut/fill, water.", "TabAnalysis", 3, _analysisEyeButton);
        MakeTabHeader("Annotation", "draw contours, labels, sections and tables.", "TabAnnotation", 4);

        var tabStrip = new StackLayout
        {
            Orientation = Orientation.Horizontal,
            Spacing = UiMetrics.SpaceXSmall,
            Padding = new Padding(UiMetrics.SpaceSmall, UiMetrics.SpaceXSmall, UiMetrics.SpaceSmall, 0),
            VerticalContentAlignment = VerticalAlignment.Bottom,
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        bool? compactTabs = null;

        // Labelled, every tab takes an equal share. Compact (icons only), a tab with a view toggle takes just
        // what it needs and the plain tabs share the rest, with tighter padding: equal shares at 240 px left the
        // Zones and Analysis tabs 5 px beside their toggles, so their icons vanished and a click on the tab
        // hit the toggle instead (found in the manual test run).
        void LayOutTabs(bool compact)
        {
            if (compactTabs == compact)
                return;

            compactTabs = compact;
            tabStrip.SuspendLayout();
            tabStrip.Items.Clear();
            foreach (var (header, main, toggle) in tabParts)
            {
                int side = compact ? UiMetrics.SpaceSmall : UiMetrics.SpaceLarge;
                main.Padding = toggle == null
                    ? new Padding(side, UiMetrics.SpaceMedium)
                    : new Padding(side, UiMetrics.SpaceMedium, compact ? UiMetrics.SpaceXSmall : UiMetrics.SpaceMedium, UiMetrics.SpaceMedium);
                if (toggle != null)
                {
                    toggle.Padding = compact
                        ? new Padding(UiMetrics.SpaceXSmall, UiMetrics.SpaceXSmall, UiMetrics.SpaceSmall, UiMetrics.SpaceXSmall)
                        : new Padding(UiMetrics.SpaceMedium, UiMetrics.SpaceXSmall, UiMetrics.SpaceLarge, UiMetrics.SpaceXSmall);
                }

                tabStrip.Items.Add(new StackLayoutItem(header, expand: !compact || toggle == null));
            }

            tabStrip.ResumeLayout();
        }

        LayOutTabs(compact: false);
        UpdateTabSelectionStyles();

        // Icons only once the five labelled tabs do not all fit (UI-07: one row, shrink in the Blender way,
        // never wrap or clip). Measured from each tab's own label, icon, padding and view toggle: a fixed
        // per-tab share ignored the Zones and Analysis toggles and clipped their labels to "Zon", "Ana".
        void UpdateTabTextVisibility()
        {
            if (_tabChipLabelMap.Count == 0 || tabStrip.Width <= 0)
                return;

            float needed = tabLabelWidths.Sum()
                + UiMetrics.SpaceXSmall * (tabLabelWidths.Count - 1)
                + 2 * UiMetrics.SpaceSmall;
            bool showText = needed <= tabStrip.Width;
            foreach (var label in _tabChipLabelMap.Values)
                label.Visible = showText;
            LayOutTabs(compact: !showText);
        }

        tabStrip.SizeChanged += (_, _) => UpdateTabTextVisibility();
        tabStrip.Shown += (_, _) => UpdateTabTextVisibility();

        var tabsContainer = new DynamicLayout();
        tabsContainer.Add(tabStrip, yscale: false);
        tabsContainer.Add(_tabContentPanel, yscale: true);

        return tabsContainer;
    }

    private static Scrollable BuildScrollable(Control content)
    {
        var scrollable = new Scrollable
        {
            Content = content,
            Border = BorderType.None,
            ExpandContentHeight = false
        };

        // Cards lay out against the client width, re-synced when a card growing past the fold brings in
        // the vertical scrollbar (found live: a Curvature card switched to "Curvature value" clipped its
        // right edge under the bar).
        UiControls.FitContentToWidth(scrollable);

        return scrollable;
    }

    private void CaptureSelectedTabIndex()
    {
        // Tab index is now tracked directly in _selectedTabIndex via the custom tab strip.
    }

    /// <summary>
    /// Builds the visible tab's card stack if it is stale, keeping the scroll position.
    ///
    /// A rebuild replaces the whole stack, and the scrollable then snaps to the top — so editing anything
    /// below the fold threw the user back to the start of the list. The position is restored after the
    /// content is in place, clamped by the scrollable itself if the new content is shorter.
    ///
    /// Timed from the inside rather than at a call site. The first attempt wrapped the tab-selection
    /// caller and reported 0 ms against a 94 ms refresh, which isolated nothing - there are two callers
    /// and the refresh path is the other one.
    /// </summary>
    private void RebuildVisibleTabLayout()
    {
        long start = System.Diagnostics.Stopwatch.GetTimestamp();
        try
        {
            RebuildVisibleTabLayoutCore();
        }
        finally
        {
            Services.TerrainUiThreadProbe.RecordTabLayout(
                System.Diagnostics.Stopwatch.GetTimestamp() - start);
        }
    }

    private void RebuildVisibleTabLayoutCore()
    {
        if (_tabScrollables == null)
            return;

        int tab = Math.Clamp(_selectedTabIndex, 0, _tabLayoutDirty.Length - 1);
        if (!_tabLayoutDirty[tab])
            return;

        _tabLayoutDirty[tab] = false;

        Scrollable scrollable = _tabScrollables[tab];
        Point scroll = scrollable.ScrollPosition;

        bool wasRefreshing = _isRefreshing;
        _isRefreshing = true;
        try
        {
            switch (tab)
            {
                case 0: RebuildModifierLayout(_lastRefreshedTerrain); break;
                case 1: RebuildObjectsLayout(_lastRefreshedTerrain); break;
                case 2: RebuildZonesLayout(_lastRefreshedTerrain); break;
                case 3: RebuildAnalysisLayout(_lastRefreshedTerrain); break;
                default: RebuildAnnotationLayout(_lastRefreshedTerrain); break;
            }
        }
        finally
        {
            _isRefreshing = wasRefreshing;
        }

        if (scroll.Y > 0)
            Application.Instance.AsyncInvoke(() => RestoreScroll(scrollable, scroll));
    }

    /// <summary>Restores a scroll offset after layout has settled; the control may have shrunk.</summary>
    private void RestoreScroll(Scrollable scrollable, Point scroll)
    {
        if (IsDisposed || scrollable.Content == null)
            return;

        try
        {
            scrollable.ScrollPosition = new Point(0, scroll.Y);
        }
        catch
        {
            // A shorter stack can reject the offset outright; landing at the top is the correct fallback.
        }
    }

    private void RebuildModifierLayout(TerrainDefinition? terrain)
    {
        _modifierCards.Clear(terrain?.TerrainId ?? Guid.Empty);
        _modifierCards.Add(BuildAddModifierBar(terrain));
        if (terrain == null)
            return;

        // Drawn bottom to top: Triangulate, the first modifier, is the bottom card.
        foreach (var modifier in Enumerable.Reverse(terrain.Modifiers))
        {
            bool isPinnedBaseTriangulate = modifier is TriangulateModifierDefinition &&
                                           terrain.Modifiers[0].Id == modifier.Id;
            _modifierCards.AddCard(
                modifier.Id,
                CreateModifierCard(terrain, modifier),
                ModifierTypeColor(GetModifierKind(modifier)),
                isPinnedBaseTriangulate ? UiTheme.BaseCardBackground : UiTheme.CardBackground);
        }

        _modifierCards.AddTail();
    }

    private void RebuildObjectsLayout(TerrainDefinition? terrain)
    {
        _objectCards.Clear(terrain?.TerrainId ?? Guid.Empty);
        if (terrain == null)
            return;

        _objectCards.Add(BuildObjectAddButtons(terrain));
        if (terrain.Objects.Count == 0)
        {
            _objectCards.AddNote("No object definitions yet. Add one to project or orient Rhino objects onto the terrain while keeping their source layers.");
            return;
        }

        foreach (var definition in terrain.Objects)
            _objectCards.AddCard(definition.Id, CreateObjectCard(terrain, definition), TerrainObjectTypeColor(GetTerrainObjectKind(definition)));
    }

    private void RebuildAnalysisLayout(TerrainDefinition? terrain)
    {
        _analysisCards.Clear(terrain?.TerrainId ?? Guid.Empty);
        if (terrain == null)
            return;

        _analysisCards.Add(BuildAnalysisToolbar(terrain));
        if (terrain.Analyses.Count == 0)
        {
            _analysisCards.AddNote("No analyses yet. Add one to inspect slope, elevation, cut/fill, or earthworks.");
            return;
        }

        bool hasActiveAnalysis = false;
        foreach (var analysisItem in terrain.Analyses)
        {
            bool isActive = !hasActiveAnalysis &&
                            analysisItem.IsEnabled &&
                            TerrainAnalysisPreviewBuilder.SupportsTerrainPreview(analysisItem);
            if (isActive)
                hasActiveAnalysis = true;

            _analysisCards.AddCard(
                analysisItem.Id,
                CreateAnalysisCard(terrain, analysisItem, isActive),
                AnalysisTypeColor(GetAnalysisKind(analysisItem)));
        }

        _analysisCards.AddTail();
    }

    private void RebuildAnnotationLayout(TerrainDefinition? terrain)
    {
        _annotationCards.Clear(terrain?.TerrainId ?? Guid.Empty);
        if (terrain == null)
            return;

        _annotationCards.Add(BuildAnnotationToolbar(terrain));
        _annotationCards.Add(BuildAnnotationStyleRow(terrain));
        if (terrain.Annotations.Count == 0)
        {
            _annotationCards.AddNote("No annotations yet. Add contours, elevation labels, or slope labels.");
            return;
        }

        foreach (var annotation in terrain.Annotations)
        {
            _annotationCards.AddCard(
                annotation.Id,
                CreateAnnotationCard(terrain, annotation),
                AnnotationTypeColor(GetAnnotationKind(annotation)));
        }

        _annotationCards.AddTail();
    }

    /// <summary>
    /// A tab's heading row (design review Step 79): the title at the left and the tab's Add button at the
    /// right of the same row, any extra control just before the button, and a helper line underneath when
    /// one is given. One builder for all five tabs.
    /// </summary>
    private Control CreateSectionToolbar(
        string title,
        Button primaryButton,
        string? helperText = null,
        IReadOnlyList<Control>? trailingControls = null,
        Control? titleControl = null)
    {
        // titleControl replaces the plain title where the heading does more (Build-ups folds its section).
        Control titleLabel = titleControl ?? UiControls.Label(title, UiLabelRole.Section);
        // Title, then the tab's controls and Add on the same line while they fit; below it when they do not
        // (Zones' View choice and Add Zones ran under the scrollbar at 240 px).
        // Each trailing control wraps on its own, so a narrow panel drops them a piece at a time.
        Control heading = new AdaptivePrimaryActionRow(
            titleLabel,
            UiMetrics.SpaceLarge,
            (trailingControls ?? Array.Empty<Control>()).Append(primaryButton).ToArray());

        var section = new StackLayout
        {
            Orientation = Orientation.Vertical,
            Spacing = UiMetrics.SpaceSmall,
            Padding = new Padding(
                UiMetrics.SectionHorizontalPadding,
                UiMetrics.SectionTopPadding,
                UiMetrics.SectionHorizontalPadding,
                UiMetrics.SectionBottomPadding),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Items = { new StackLayoutItem(heading, HorizontalAlignment.Stretch) }
        };

        if (!string.IsNullOrWhiteSpace(helperText))
            section.Items.Add(new StackLayoutItem(UiControls.Label(helperText!, UiLabelRole.Meta, WrapMode.Word), HorizontalAlignment.Stretch));

        return section;
    }

    private Control BuildAddModifierBar(TerrainDefinition? terrain)
    {
        var addButton = MakeToolbarButton("Add Modifier", (_, _) => { }, "Add a modifier above the base geometry");
        if (terrain != null)
        {
            var capturedTerrainId = terrain.TerrainId;
            var entries = TerrainTypeRegistry.Modifiers
                .Where(d => d.CanCreateFromMenu)
                .OrderBy(d => d.SortOrder)
                .Select(descriptor =>
                {
                    var capturedKind = descriptor.Kind;
                    return new AddMenuEntry(descriptor.DisplayName, descriptor.Subtitle, descriptor.SearchKeywords, descriptor.IconName, () =>
                    {
                        var doc = RhinoDoc.ActiveDoc;
                        if (doc == null)
                            return;

                        _controller.AddModifier(doc, capturedTerrainId, capturedKind);
                        RebuildModifierLayout(_controller.GetSelectedTerrain(doc));
                    });
                })
                .ToList();

            addButton.Click += (_, _) => SearchableAddMenu.Show(addButton, entries);
        }
        else
        {
            addButton.Enabled = false;
        }

        return CreateSectionToolbar(
            "MODIFIER STACK",
            addButton);
    }

    private Control BuildAnalysisToolbar(TerrainDefinition terrain)
    {
        var addButton = MakeToolbarButton("Add Analysis", (_, _) => { }, "Add an analysis card");
        var entries = AnalysisTypeRegistry.Analyses
            .OrderBy(item => item.SortOrder)
            .Select(descriptor =>
            {
                var capturedKind = descriptor.Kind;
                return new AddMenuEntry(descriptor.MenuLabel, descriptor.Subtitle, null, null, () => AddAnalysis(capturedKind));
            })
            .ToList();

        addButton.Click += (_, _) => SearchableAddMenu.Show(addButton, entries);
        return CreateSectionToolbar("ANALYSIS", addButton);
    }

    private Control BuildAnnotationToolbar(TerrainDefinition terrain)
    {
        var addButton = MakeToolbarButton("Add Annotation", (_, _) => { }, "Add an annotation card");
        var entries = AnnotationTypeRegistry.Annotations
            .OrderBy(item => item.SortOrder)
            .Select(descriptor =>
            {
                var capturedKind = descriptor.Kind;
                return new AddMenuEntry(descriptor.MenuLabel, descriptor.Subtitle, null, null, () => AddAnnotation(capturedKind));
            })
            .ToList();

        addButton.Click += (_, _) => SearchableAddMenu.Show(addButton, entries);
        return CreateSectionToolbar("ANNOTATION", addButton);
    }

    private static void UpdateZonesTabButton(IconButton? button, TerrainDefinition? terrain)
    {
        if (button == null)
            return;

        bool showZonesOnly = terrain?.ShowZoneMeshes == true && terrain.ShowTerrainMesh != true;
        SetButtonIcon(button, showZonesOnly ? PanelButtonIcon.HideOff : PanelButtonIcon.HideOn, muted: !showZonesOnly);
        button.ToolTip = showZonesOnly
            ? "Zone meshes shown. Click to hide them and show the whole terrain mesh."
            : "Zone meshes hidden; the whole terrain mesh is shown. Click to show zone meshes.";
    }

    private static void UpdateAnalysisTabButton(IconButton? button, TerrainDefinition? terrain)
    {
        if (button == null)
            return;

        bool isVisible = terrain?.ShowAnalysisOutputs != false;
        SetButtonIcon(button, isVisible ? PanelButtonIcon.HideOff : PanelButtonIcon.HideOn, muted: !isVisible);
        button.ToolTip = isVisible
            ? "Analysis colours and outputs shown. Click to hide them."
            : "Analysis colours and outputs hidden. Click to show them.";
    }
}
