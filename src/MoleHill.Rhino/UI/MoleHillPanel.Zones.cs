using Eto.Drawing;
using Eto.Forms;
using MoleHill.Core.Analysis;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using MoleHill.Shared;
using Rhino;
using Rhino.UI;
using RhinoObjectType = Rhino.DocObjects.ObjectType;

namespace MoleHill.Rhino.UI;

// Zones tab: zone toolbar/card/body builders, layer assignment, color override, and reordering.
public sealed partial class MoleHillPanel
{
    private void RebuildZonesLayout(TerrainDefinition? terrain)
    {
        _zoneCards.Clear(terrain?.TerrainId ?? Guid.Empty);
        _zoneCards.Add(BuildZonesToolbar(terrain));
        if (terrain == null)
            return;

        _zoneCards.AddNote("Later zones win. Tick Priority by elevation when stacked inputs should resolve by elevation.");
        foreach (var zone in terrain.Zones)
            _zoneCards.AddCard(zone.ZoneId, CreateZoneCard(terrain, zone), UiTheme.ZoneStripColor);

        AddBuildUpSection(terrain);
        _zoneCards.AddTail();
    }

    private Control BuildZonesToolbar(TerrainDefinition? terrain)
    {
        var addButton = MakeToolbarButton("Add Zone", (_, _) => { }, "Add a zone definition.");
        ApplyHelp(addButton, "Add a blank zone, pick layers from a list, or create zones from the layers selected in Rhino's Layers panel.");
        addButton.Enabled = terrain != null;
        if (terrain != null)
        {
            var menu = new ContextMenu();

            var addBlankItem = new ButtonMenuItem { Text = "Blank Zone" };
            addBlankItem.Click += (_, _) =>
            {
                MutateSelectedTerrain(selected =>
                {
                    selected.Zones.Add(ZoneColorPalette.CreateZone("Zone", selected.Zones));
                });
            };
            menu.Items.Add(addBlankItem);

            var addFromModalItem = new ButtonMenuItem { Text = "From Layers..." };
            addFromModalItem.Click += (_, _) =>
            {
                var doc = RhinoDoc.ActiveDoc;
                if (doc == null)
                    return;

                var selectedTerrain = _controller.GetSelectedTerrain(doc);
                var used = (selectedTerrain?.Zones ?? Enumerable.Empty<CollageZoneDefinition>())
                    .SelectMany(zone => zone.Boundaries.LayerPaths)
                    .Where(path => !string.IsNullOrWhiteSpace(path))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var chosen = ZoneLayerPickerDialog.ShowDialog(doc, used);
                if (chosen == null || chosen.Count == 0)
                    return;

                MutateSelectedTerrain(selected =>
                {
                    var existing = selected.Zones
                        .SelectMany(zone => zone.Boundaries.LayerPaths)
                        .Where(path => !string.IsNullOrWhiteSpace(path))
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);

                    foreach (var layerPath in chosen)
                    {
                        if (!existing.Add(layerPath))
                            continue;

                        selected.Zones.Add(CreateZoneForLayer(layerPath, selected.Zones));
                    }
                });
            };
            menu.Items.Add(addFromModalItem);

            var addFromLayersItem = new ButtonMenuItem { Text = "From Selected Layers" };
            addFromLayersItem.Click += (_, _) =>
            {
                var doc = RhinoDoc.ActiveDoc;
                if (doc == null)
                    return;

                var selectedLayers = _controller.GetSelectedLayerPaths(doc);
                if (selectedLayers.Count == 0)
                    return;

                MutateSelectedTerrain(selected =>
                {
                    var existing = selected.Zones
                        .SelectMany(zone => zone.Boundaries.LayerPaths)
                        .Where(path => !string.IsNullOrWhiteSpace(path))
                        .ToHashSet(StringComparer.OrdinalIgnoreCase);

                    foreach (var layerPath in selectedLayers)
                    {
                        if (!existing.Add(layerPath))
                            continue;

                        selected.Zones.Add(CreateZoneForLayer(layerPath, selected.Zones));
                    }
                });
            };
            menu.Items.Add(addFromLayersItem);
            addButton.Click += (_, _) => menu.Show(addButton);
        }

        bool showZonesOnly = terrain?.ShowZoneMeshes == true && terrain?.ShowTerrainMesh != true;
        var terrainView = new RadioButton
        {
            Text = "Terrain",
            Checked = !showZonesOnly
        };
        var zonesView = new RadioButton(terrainView)
        {
            Text = "Zones",
            Checked = showZonesOnly
        };
        terrainView.Enabled = terrain != null;
        zonesView.Enabled = terrain != null;
        ApplyHelp(terrainView, "Show the terrain mesh and hide split zones.");
        ApplyHelp(zonesView, "Show split zones and hide the full terrain mesh.");
        terrainView.CheckedChanged += (_, _) =>
        {
            if (terrain == null || terrainView.Checked != true)
                return;

            MutateSelectedTerrain(selected =>
            {
                selected.ShowTerrainMesh = true;
                selected.ShowZoneMeshes = false;
            }, scheduleRebuild: false);
            var doc = RhinoDoc.ActiveDoc;
            if (doc != null)
                _controller.RefreshTerrainDisplay(doc, terrain.TerrainId);
        };
        zonesView.CheckedChanged += (_, _) =>
        {
            if (terrain == null || zonesView.Checked != true)
                return;

            MutateSelectedTerrain(selected =>
            {
                selected.ShowTerrainMesh = false;
                selected.ShowZoneMeshes = true;
            }, scheduleRebuild: false);
            var doc = RhinoDoc.ActiveDoc;
            if (doc != null)
                _controller.RefreshTerrainDisplay(doc, terrain.TerrainId);
        };

        var hatchesToggle = new CheckBox
        {
            Text = "Hatches",
            Checked = terrain?.ShowZoneHatches != false,
            Enabled = terrain != null
        };
        ApplyHelp(hatchesToggle,
            "Build the hatches zones ask for. Off, no zone hatch is built at all, not only hidden: a fine " +
            "pattern over a large zone can slow every rebuild. Turn it on again for plan drawings.");
        hatchesToggle.CheckedChanged += (_, _) =>
        {
            if (terrain == null)
                return;

            bool show = hatchesToggle.Checked == true;
            MutateSelectedTerrain(selected => selected.ShowZoneHatches = show);
        };

        var solidsToggle = new CheckBox
        {
            Text = "Layer Solids",
            Checked = terrain?.ShowLayerSolids == true,
            Enabled = terrain != null
        };
        ApplyHelp(solidsToggle,
            "Also build each build-up layer as a closed solid, so Rhino's clipping planes and ClippingDrawings " +
            "show the layers with their patterns. Off, a build-up draws only its formation surface. Adds an " +
            "object per layer and zone when baked.");
        solidsToggle.CheckedChanged += (_, _) =>
        {
            if (terrain == null)
                return;

            bool show = solidsToggle.Checked == true;
            MutateSelectedTerrain(selected => selected.ShowLayerSolids = show);
        };

        var viewToggleRow = new StackLayout
        {
            Orientation = Orientation.Horizontal,
            Spacing = UiMetrics.SpaceLarge,
            VerticalContentAlignment = VerticalAlignment.Center,
            Items =
            {
                new Label { Text = "View", TextColor = UiTheme.MutedText, VerticalAlignment = VerticalAlignment.Center },
                terrainView,
                zonesView
            }
        };

        // Hatches and Layer Solids are their own pieces, so at 240 px they wrap under the View choice instead of pushing Add Zone
        // out of the panel.
        return CreateSectionToolbar(
            "ZONE OUTPUT",
            addButton,
            trailingControls: new Control[] { viewToggleRow, hatchesToggle, solidsToggle });
    }

    private Panel CreateZoneCard(TerrainDefinition terrain, CollageZoneDefinition zone)
    {
        Guid terrainId = terrain.TerrainId, id = zone.ZoneId;

        return CreateCard(new CardSpec
        {
            Stack = _zoneCards,
            Id = id,
            Name = zone.Name,
            NameHelp = "Friendly zone name shown in the panel and on generated output objects.",
            Rename = text => MutateZone(terrainId, id, item => item.Name = text, scheduleRebuild: false),
            IsEnabled = zone.IsEnabled,
            EnableHelp = "Disable a zone without deleting it.",
            SetEnabled = value => MutateZone(terrainId, id, item => item.IsEnabled = value),
            TypeName = "Zone",
            TypeIcon = CreateZoneColorSwatch(terrain, zone),
            Summary = () => GetZoneCollapsedSummary(zone),
            Description = zone.UseInputElevationForPriority ? "Higher inputs win overlaps" : "Later zones win ties",
            HandleHelp = "Drag to reorder this zone. Later zones win when priorities tie.",
            Status = CreateCardStatusLabel(zone.IsEnabled ? "Enabled" : "Disabled"),
            Delete = (() => RemoveZone(terrainId, id), "Delete this zone."),
            Body = () => CreateZoneBody(terrain, zone)
        });
    }

    private Control CreateZoneBody(TerrainDefinition terrain, CollageZoneDefinition zone)
    {
        var layout = UiLayouts.CardBody();
        Guid terrainId = terrain.TerrainId, zoneId = zone.ZoneId;
        void Commit(Action<CollageZoneDefinition> apply) => MutateZone(terrainId, zoneId, apply);
        AddSchemaRows(layout, "zone", zone, ZoneParameterCatalog.Rows, parameter =>
            parameter.Key == "buildUp"
                ? CreateZoneBuildUpRow(terrain, zone, parameter, Commit)
                : BuildSchemaRow(terrain, zone, parameter, Commit),
            terrain,
            Commit);
        // Inputs first, then what they produced (design review Step 65).
        AddZoneSummaryRows(layout, terrain, zone);
        return layout;
    }

    /// <summary>A zone for one layer, named after it, in the layer's colour unless that colour is black.</summary>
    private static CollageZoneDefinition CreateZoneForLayer(string layerPath, List<CollageZoneDefinition> existing) =>
        ZoneColorPalette.CreateZone(
            AnalysisFormatting.GetLeafLayerName(layerPath),
            existing,
            layerPath,
            AnalysisFormatting.ResolveLayerColorArgb(layerPath));

    private void AddZoneSummaryRows(DynamicLayout layout, TerrainDefinition terrain, CollageZoneDefinition zone)
    {
        // Design review Step 65: a zone's quantities sit closed under the inputs that make them.
        AddResultRows(layout, "zone", () => DescribeZoneResult(terrain, zone), expandedByDefault: false);
    }

    private IReadOnlyList<ResultRow> DescribeZoneResult(TerrainDefinition terrain, CollageZoneDefinition zone)
    {
        var rows = new List<ResultRow>();
        var doc = RhinoDoc.ActiveDoc;
        ZoneAnalysisSummary? summary = doc == null
            ? null
            : _controller.GetZoneAnalysisResults(doc, terrain.TerrainId)
                .FirstOrDefault(item => item.ZoneId == zone.ZoneId);
        if (summary == null)
        {
            rows.Add(ResultRow.Summary(
                "Summary",
                "Rebuild required",
                "Zone quantities are populated after the last completed final build.",
                minHeight: 42));
            return rows;
        }

        if (summary.OutputCount == 0)
        {
            rows.Add(ResultRow.Of(
                "Summary",
                "No resolved output",
                "The zone has no mesh output in the last completed build."));
            return rows;
        }

        rows.Add(ResultRow.Of("Plan area", FormatZoneArea(summary.PlanArea), "Projected XY area of the resolved zone output."));
        rows.Add(ResultRow.Of("Surface area", FormatZoneArea(summary.SurfaceArea), "3D surface area of the resolved zone output."));
        rows.Add(ResultRow.Of(
            "Elevation",
            FormatRange(FormatZoneLength, summary.ElevationMinZ, summary.ElevationAverageZ, summary.ElevationMaxZ),
            "Lowest, area-weighted average and highest elevation."));
        rows.Add(ResultRow.Of(
            "Slope",
            // Stored in percent; shown in the user's slope unit like every other slope in the panel.
            FormatRange(
                percent => MoleHill.Core.Analysis.SlopeInput.FormatWithUnit(percent / 100.0, Services.SlopeUnitPreference.Current, "0.#"),
                summary.SlopeMinPercent,
                summary.SlopeAveragePercent,
                summary.SlopeMaxPercent),
            "Lowest, area-weighted average and highest slope."));
        rows.Add(ResultRow.Of(
            "Mesh output",
            $"{summary.OutputCount:N0} object(s) · {summary.TriangleCount:N0} triangle(s)",
            "Resolved zone mesh output from the last completed build."));

        string earthworkText;
        if (summary.HasEarthwork)
        {
            earthworkText = $"Cut {FormatVolume(summary.CutVolume)} · Fill {FormatVolume(summary.FillVolume)} · Net {FormatVolume(summary.NetVolume)}{(summary.EarthworkIsEstimated ? " (estimated)" : "") }" +
                (summary.EarthworkMeasuredToFormation ? $"{Environment.NewLine}Measured to formation" : string.Empty);
        }
        else
        {
            bool earthworkEnabled = terrain.Analyses.OfType<EarthworkAnalysisDefinition>().Any(item => item.IsEnabled);
            earthworkText = earthworkEnabled
                ? "Unavailable — zone has no resolved output in the last build"
                : "Unavailable — enable Earthworks analysis";
        }
        rows.Add(ResultRow.Of(
            "Earthworks",
            earthworkText,
            "Cut/fill is measured against the enabled Earthworks reference and uses the resolved zone output. " +
            "With a build-up, and Earthworks measuring to formation, it is measured at the build-up's underside."));

        if (summary.BuildUpName != null)
        {
            rows.Add(ResultRow.Of(
                "Build-up",
                $"{summary.BuildUpName} · {FormatZoneLength(summary.FormationDepth)} to formation",
                "The zone's build-up and its depth from the finished surface to formation."));

            // A row each: together in one text box they scrolled after two and a half lines.
            foreach (var layer in summary.BuildUpLayers)
            {
                rows.Add(ResultRow.Of(
                    layer.Name,
                    SummaryText.Join(
                        FormatVolume(layer.Volume),
                        FormatZoneLength(layer.Thickness),
                        layer.MaterialName ?? string.Empty),
                    "The layer's volume (the zone's plan area times its thickness), thickness and material."));
            }
        }

        return rows;
    }

    /// <summary>Lowest, average and highest, each named: three bare figures did not say which was which.</summary>
    private static string FormatRange(Func<double, string> format, double minimum, double average, double maximum) =>
        SummaryText.Join($"Min {format(minimum)}", $"Avg {format(average)}", $"Max {format(maximum)}");

    private static string FormatZoneArea(double value)
    {
        ModelUnitContext unitContext = ModelUnitContext.FromDocument(RhinoDoc.ActiveDoc);
        if (!unitContext.IsSupported)
            unitContext = ModelUnitContext.FromUnitSystem(UnitSystem.Meters);
        return unitContext.FormatArea(value);
    }

    private static string FormatZoneLength(double value)
    {
        ModelUnitContext unitContext = ModelUnitContext.FromDocument(RhinoDoc.ActiveDoc);
        if (!unitContext.IsSupported)
            unitContext = ModelUnitContext.FromUnitSystem(UnitSystem.Meters);
        return UserNumber.WithUnit(UserNumber.FormatLegible(value, 2), unitContext.Abbreviation);
    }

    /// <summary>The zone's resolved display color: the override when set, else its colour layer's
    /// color, else a neutral grey. Mirrors the build-time color resolution so the card matches output.</summary>
    private static Color ResolveZoneSwatchColor(CollageZoneDefinition zone)
    {
        if (zone.UseColorOverride)
            return ToEtoColor(System.Drawing.Color.FromArgb(zone.ColorArgb));

        int argb = AnalysisFormatting.ResolveLayerColorArgb(GetZoneColorLayer(zone)) ?? unchecked((int)0xFFB4B4B4);
        return ToEtoColor(System.Drawing.Color.FromArgb(argb));
    }

    /// <summary>The layer a zone without an override is coloured by: its picked output layer, else its
    /// first input layer (TerrainBuildService.ResolveZoneOutputLayers).</summary>
    private static string? GetZoneColorLayer(CollageZoneDefinition zone) =>
        !string.IsNullOrWhiteSpace(zone.LayerName)
            ? zone.LayerName
            : zone.Boundaries.LayerPaths.FirstOrDefault(path => !string.IsNullOrWhiteSpace(path));

    private Control CreateZoneColorSwatch(TerrainDefinition terrain, CollageZoneDefinition zone)
    {
        var capturedTerrainId = terrain.TerrainId;
        var capturedZoneId = zone.ZoneId;

        var swatch = new Panel
        {
            Width = 26,
            Height = 18,
            BackgroundColor = ResolveZoneSwatchColor(zone)
        };
        var bordered = new Panel
        {
            Padding = new Padding(UiMetrics.SpaceHairline),
            BackgroundColor = UiTheme.MutedText,
            Content = swatch
        };
        ApplyHelp(bordered, zone.UseColorOverride
            ? "Zone color override. Click to change it or revert to the layer color."
            : "Zone color, taken from its layer. Click to set an override color.");
        swatch.MouseDown += (_, e) =>
        {
            if (e.Buttons == MouseButtons.Primary)
                ShowZoneColorPopup(swatch, capturedTerrainId, capturedZoneId);
        };
        return bordered;
    }

    private void ShowZoneColorPopup(Control anchor, Guid terrainId, Guid zoneId)
    {
        var doc = RhinoDoc.ActiveDoc;
        if (doc == null)
            return;

        var zone = _controller.GetSelectedTerrain(doc)?.Zones.FirstOrDefault(item => item.ZoneId == zoneId);
        if (zone == null)
            return;

        var popup = CreateLayerPickerPopup(doc);
        var preview = new Panel { Height = 22, BackgroundColor = ResolveZoneSwatchColor(zone) };

        void ApplyOverride()
        {
            int initialArgb = zone.UseColorOverride
                ? zone.ColorArgb
                : AnalysisFormatting.ResolveLayerColorArgb(GetZoneColorLayer(zone)) ?? unchecked((int)0xFF808080);
            var colorDialog = new ColorDialog { Color = ToEtoColor(System.Drawing.Color.FromArgb(initialArgb)) };
            if (colorDialog.ShowDialog(RhinoEtoApp.MainWindowForDocument(doc)) != DialogResult.Ok)
                return;

            MutateZone(terrainId, zoneId, item =>
            {
                item.UseColorOverride = true;
                item.ColorArgb = ToArgb(colorDialog.Color);
            }, scheduleRebuild: true);
            if (!popup.IsDisposed)
                popup.Close();
            RebuildZonesLayout(_controller.GetSelectedTerrain(doc));
        }

        void UseSourceLayer()
        {
            MutateZone(terrainId, zoneId, item => item.UseColorOverride = false, scheduleRebuild: true);
            if (!popup.IsDisposed)
                popup.Close();
            RebuildZonesLayout(_controller.GetSelectedTerrain(doc));
        }

        var chooseButton = MakeInlineButton("Choose Color...", (_, _) => ApplyOverride(), "Pick an explicit override color for this zone.");
        var byLayerButton = MakeInlineButton("Use Layer Color", (_, _) => UseSourceLayer(), "Clear the override and color this zone by its layer.");

        popup.Content = new StackLayout
        {
            Orientation = Orientation.Vertical,
            Spacing = UiMetrics.SpaceMedium,
            Padding = new Padding(UiMetrics.SpaceLarge),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Items =
            {
                new StackLayoutItem(preview, HorizontalAlignment.Stretch),
                new StackLayoutItem(chooseButton, HorizontalAlignment.Stretch),
                new StackLayoutItem(byLayerButton, HorizontalAlignment.Stretch)
            }
        };
        PositionLayerPickerPopup(popup, anchor, new Size(200, 130));
        popup.Show();
    }

    private void RemoveZone(Guid terrainId, Guid zoneId)
    {
        var doc = RhinoDoc.ActiveDoc;
        if (doc == null)
            return;

        _controller.MutateTerrain(doc, terrainId, terrain =>
        {
            terrain.Zones.RemoveAll(zone => zone.ZoneId == zoneId);
        });
    }

    private void MutateZone(Guid terrainId, Guid zoneId, Action<CollageZoneDefinition> mutator, bool scheduleRebuild = true)
    {
        var doc = RhinoDoc.ActiveDoc;
        if (doc == null)
            return;

        _controller.MutateTerrain(doc, terrainId, terrain =>
        {
            var zone = terrain.Zones.FirstOrDefault(item => item.ZoneId == zoneId);
            if (zone != null)
                mutator(zone);
        }, scheduleRebuild);
    }

    private static string GetZoneCollapsedSummary(CollageZoneDefinition zone)
    {
        // "Zone · 2 objects · 1 layer" (Step 65); priority follows, since it decides overlaps.
        return SummaryText.Join(
            SummaryText.Sources(zone.Boundaries),
            zone.UseInputElevationForPriority ? "Elevation priority" : "Stack order");
    }
}
