using System.Globalization;
using Eto.Drawing;
using Eto.Forms;
using MoleHill.Core.Analysis;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using MoleHill.Rhino.Services;
using Rhino;
using Rhino.UI;
using RhinoObjectType = Rhino.DocObjects.ObjectType;

namespace MoleHill.Rhino.UI;

// Terrain Settings card: colour and opacity, wires and slow-build warning, preview line weight, detail
// size, slope units, bake tracking and the output layer template.
public sealed partial class MoleHillPanel : Panel
{
    private const string UntrackSelectedHelp =
        "Remove the selected baked objects from this terrain's tracked bake set so future replace-bakes leave them alone.";

    private const string UntrackAllHelp =
        "Forget all baked objects currently tracked by this terrain without deleting them.";

    /// <summary>The Terrain Settings card's controls: tolerance, opacity and colour, preview line weight, and bake tracking.</summary>
    private void WireSettingsControls()
    {
        _toleranceStepper.DecimalPlaces = 3;
        _toleranceStepper.Increment = 0.1;
        _toleranceStepper.MinValue = 0;
        ApplyHelp(_toleranceStepper, "Smallest terrain detail to preserve automatically. Smaller values keep more detail; larger values simplify and merge nearby geometry more aggressively.");
        void CommitTolerance(double value)
        {
            if (_isRefreshing)
                return;

            var doc = RhinoDoc.ActiveDoc;
            var terrain = doc == null ? null : _controller.GetSelectedTerrain(doc);
            if (terrain == null)
                return;

            if (!TerrainCommitGuard.HasMeaningfulNumericChange(terrain.GlobalTolerance, value))
                return;

            MutateSelectedTerrain(t => t.GlobalTolerance = value, scheduleRebuild: true);
        }

        var toleranceTimer = new UITimer { Interval = UiTiming.ToleranceCommitSeconds };
        toleranceTimer.Elapsed += (_, _) =>
        {
            toleranceTimer.Stop();
            if (_toleranceStepper.TryReadTyped(out double typed))
                CommitTolerance(typed);
        };
        _toleranceStepper.Edited += (_, _) =>
        {
            if (_isRefreshing) return;
            toleranceTimer.Stop();
            toleranceTimer.Start();
        };
        _toleranceStepper.ValueChanged += (_, _) =>
        {
            toleranceTimer.Stop();
            CommitTolerance(_toleranceStepper.Value);
        };

        _terrainOpacityStepper.DecimalPlaces = 0;
        _terrainOpacityStepper.Unit = "%";
        _terrainOpacityStepper.Width = UiMetrics.NumericField;
        _terrainOpacityStepper.Increment = 5;
        _terrainOpacityStepper.MinValue = 0;
        _terrainOpacityStepper.MaxValue = 100;
        ApplyHelp(_terrainOpacityStepper, "Terrain opacity used for the preview and the baked terrain mesh.");
        ApplyHelp(_terrainOpacitySlider, "Drag to adjust terrain opacity for preview and bake.");
        ApplyHelp(_terrainColorSwatch, "Click to pick the terrain display color.");
        var (beginStepperDeferral, endStepperDeferral) = CreatePairedRefreshDeferral();
        _terrainOpacityStepper.TextBox.GotFocus += (_, _) => beginStepperDeferral();
        _terrainColorSwatch.MouseDown += (_, e) =>
        {
            if (e.Buttons == MouseButtons.Primary)
                OnPickTerrainColor(_, EventArgs.Empty);
        };
        // Typing previews the opacity live; a commit (Enter, leaving, an arrow) settles it.
        void ApplyOpacity(double value, bool typing = false)
        {
            if (_isRefreshing || _isUpdatingOpacityControls)
                return;

            int opacityPercent = (int)Math.Round(value);
            if (typing)
            {
                // Mid-typing: move the slider and the preview, never the text being typed.
                _isUpdatingOpacityControls = true;
                try
                {
                    _terrainOpacitySlider.Value = opacityPercent;
                }
                finally
                {
                    _isUpdatingOpacityControls = false;
                }
            }
            else
            {
                SetTerrainOpacityControls(opacityPercent);
            }

            ApplyTerrainOpacity(opacityPercent);
        }
        _terrainOpacityStepper.Edited += (_, _) =>
        {
            if (_terrainOpacityStepper.TryReadTyped(out double typed))
                ApplyOpacity(typed, typing: true);
        };
        _terrainOpacityStepper.ValueChanged += (_, _) => ApplyOpacity(_terrainOpacityStepper.Value);
        _terrainOpacityStepper.TextBox.LostFocus += (_, _) => endStepperDeferral();
        var (beginOpacitySliderDeferral, endOpacitySliderDeferral) = CreatePairedRefreshDeferral();
        _terrainOpacitySlider.MouseDown += (_, e) =>
        {
            if (e.Buttons == MouseButtons.Primary)
                beginOpacitySliderDeferral();
        };
        _terrainOpacitySlider.MouseUp += (_, e) =>
        {
            if (e.Buttons == MouseButtons.Primary)
                endOpacitySliderDeferral();
        };
        _terrainOpacitySlider.LostFocus += (_, _) => endOpacitySliderDeferral();
        _terrainOpacitySlider.ValueChanged += (_, _) =>
        {
            if (_isRefreshing || _isUpdatingOpacityControls)
                return;

            int opacityPercent = _terrainOpacitySlider.Value;
            SetTerrainOpacityControls(opacityPercent);
            ApplyTerrainOpacity(opacityPercent);
        };
        ApplyHelp(
            _previewLineWeightSlider,
            "Thickness of every line this terrain previews - contours, waterflow, sections, annotation. " +
            "Relative to each output's drawing weight, so the hierarchy is preserved. Display only: baked " +
            "geometry keeps the print width of its layer.");
        _previewLineWeightSlider.ValueChanged += (_, _) =>
        {
            if (_isRefreshing)
                return;

            double weight = _previewLineWeightSlider.Value / 10.0;
            _previewLineWeightValue.Text = UserNumber.Format(weight, "0.0") + "x";
            MutateSelectedTerrainLive(terrain => terrain.PreviewLineWeight = weight);
        };
        var (beginLineWeightDeferral, endLineWeightDeferral) = CreatePairedRefreshDeferral();
        _previewLineWeightSlider.MouseDown += (_, e) =>
        {
            if (e.Buttons == MouseButtons.Primary)
                beginLineWeightDeferral();
        };
        _previewLineWeightSlider.MouseUp += (_, e) =>
        {
            if (e.Buttons == MouseButtons.Primary)
                endLineWeightDeferral();
        };
        _previewLineWeightSlider.LostFocus += (_, _) => endLineWeightDeferral();
        ApplyHelp(_showWiresCheck, "Show or hide MoleHill terrain mesh wires in preview and generated terrain meshes.");
        _showWiresCheck.CheckedChanged += (_, _) =>
        {
            if (_isRefreshing)
                return;

            MutateSelectedTerrain(terrain => terrain.ShowMeshWires = _showWiresCheck.Checked == true, scheduleRebuild: false);
            var doc = RhinoDoc.ActiveDoc;
            var terrain = doc == null ? null : _controller.GetSelectedTerrain(doc);
            if (doc != null && terrain != null)
                _controller.RefreshTerrainDisplay(doc, terrain.TerrainId);
        };
        ApplyHelp(_showSlowBuildWarningCheck, "Warn before preview or exact rebuild when recent timings or mesh size suggest this terrain may be slow to process.");
        _showSlowBuildWarningCheck.CheckedChanged += (_, _) =>
        {
            if (_isRefreshing)
                return;

            MutateSelectedTerrain(terrain => terrain.ShowSlowBuildWarning = _showSlowBuildWarningCheck.Checked != false, scheduleRebuild: false);
        };
        ApplyHelp(
            _updateWhileDraggingCheck,
            "The terrain follows while you drag, move, copy, rotate or scale geometry it is made from. When off, it "
                + "rebuilds once you let go. Needs Live to be on.");
        _updateWhileDraggingCheck.CheckedChanged += (_, _) =>
        {
            if (_isRefreshing)
                return;

            MutateSelectedTerrain(terrain => terrain.UpdateWhileDragging = _updateWhileDraggingCheck.Checked != false, scheduleRebuild: false);
        };
        ApplyHelp(_replacePreviousBakesCheck, "When baking, delete this terrain's previously baked document objects before adding the new bake set.");
        _replacePreviousBakesCheck.CheckedChanged += (_, _) =>
        {
            if (_isRefreshing)
                return;

            MutateSelectedTerrain(terrain => terrain.ReplacePreviouslyBaked = _replacePreviousBakesCheck.Checked == true, scheduleRebuild: false);
        };
        ApplyHelp(_untrackSelectedBakesButton, UntrackSelectedHelp);
        _untrackSelectedBakesButton.Click += OnUntrackSelectedBakes;
        ApplyHelp(_untrackAllBakesButton, UntrackAllHelp);
        _untrackAllBakesButton.Click += OnUntrackAllBakes;
    }

    /// <summary>The collapsible Terrain Settings card.</summary>
    private Control BuildSettingsCard()
    {
        // ── Settings card (collapsible, expanded by default) ─────────
        var settingsDescription = new TextLine("Document defaults, layers, and terrain display", SystemFonts.Default(), UiTheme.MutedText);
        var settingsHeader = new SectionHeader(
            "Terrain Settings",
            settingsDescription,
            _settingsExpanded,
            expanded =>
            {
                _settingsExpanded = expanded;
                _settingsContent!.Visible = expanded;
            });

        // Output routing and appearance both live in the layer template now, so the panel names the
        // template and opens the editor rather than carrying a layer picker per destination.
        var layerTemplateEditButton = MakeInlineButton(
            "Edit…",
            (_, _) => OnEditLayerTemplate(),
            "Edit the layer template: which layer each kind of output goes to, and how it looks.");
        var layerTemplateApplyButton = MakeInlineButton(
            "Apply",
            (_, _) => OnApplyLayerTemplate(),
            "Create this template's layers and restore its colors and print widths on existing ones, "
                + "replacing changes made in Rhino's Layers panel.");
        var layerTemplateControls = CreateResponsivePrimaryActionRow(
            _layerTemplateLabel,
            UiMetrics.SpaceSmall,
            layerTemplateEditButton,
            layerTemplateApplyButton);
        var layerTemplateRow = new PropertyRow(
            CreateHelpLabel(
                "Output Layers",
                "The layer template this terrain routes and styles its output through. The document "
                    + "keeps its own copy, so it looks the same wherever it is opened.",
                0),
            layerTemplateControls,
            expandWidget: true);

        var slopeUnitRow = CreateDropDownEditor(
            "Slope Units",
            SlopeUnitPreference.Choices
                .Select(unit => (AnalysisFormatting.GetSlopeUnitKey(unit), SlopeUnitLabel(unit)))
                .ToList(),
            AnalysisFormatting.GetSlopeUnitKey(SlopeUnitPreference.Current),
            OnSlopeUnitChanged,
            "The unit every slope field is shown in — grading batters, the stair daylight slope, the "
                + "scatter slope filter. Whatever is selected here, a slope field still accepts any unit "
                + "typed into it (25%, 1:3, 50‰, 14°) and converts. This is a personal display "
                + "preference: it is not saved into the document and never changes the terrain.");

        var toleranceRow = new PropertyRow(
            CreateHelpLabel("Detail Size", "Smallest terrain detail to preserve automatically. Smaller values keep more detail; larger values simplify and merge nearby geometry more aggressively.", 0),
            _toleranceStepper);
        // Colour and opacity are two rows. Sharing one, the swatch, an "Opacity" caption, the slider, the
        // number and Reset fought for a narrow panel's editor column: the slider shrank to a stub and the
        // number and Reset wrapped under it (seen live at 240 px). Opacity now reads like Preview Line Weight.
        var resetTerrainColorButton = MakeInlineButton("Reset", (_, _) => ResetTerrainColor(), "Restore the default terrain display color.");
        var terrainColorRow = new PropertyRow(
            CreateHelpLabel("Terrain Color", "Base display color for the terrain preview and baked terrain. Click the swatch to change.", 0),
            new StackLayout
            {
                Orientation = Orientation.Horizontal,
                Spacing = UiMetrics.SpaceMedium,
                VerticalContentAlignment = VerticalAlignment.Center,
                Items = { _terrainColorSwatch, new StackLayoutItem(null, expand: true), resetTerrainColorButton }
            },
            expandWidget: true);
        _surfaceImageStatus.TextColor = UiTheme.MutedText;
        var surfaceImageRow = new StackLayout
        {
            Orientation = Orientation.Vertical,
            Spacing = UiMetrics.SpaceXSmall,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Items = { _surfaceImageEditorHost, _surfaceImageStatus }
        };
        var opacityRow = new PropertyRow(
            CreateHelpLabel("Opacity", "Terrain opacity used for preview and bake. Affects this terrain mesh only.", 0),
            new StackLayout
            {
                Orientation = Orientation.Horizontal,
                Spacing = UiMetrics.SpaceMedium,
                VerticalContentAlignment = VerticalAlignment.Center,
                Items = { new StackLayoutItem(_terrainOpacitySlider, expand: true), _terrainOpacityStepper }
            },
            expandWidget: true);
        // Checkbox options span the card rather than sitting in the editor column beside an empty label:
        // a checkbox's caption cannot wrap, so in that column "Warn Before Slow Builds" was cut off.
        var terrainDisplayRow = new AdaptiveControlGroup(UiMetrics.SpaceLarge, _showWiresCheck, _showSlowBuildWarningCheck);
        var previewLineWeightRow = new PropertyRow(
            CreateHelpLabel(
                "Preview Line Weight",
                "On-screen only: multiplies the thickness of previewed lines so a busy plan stays "
                    + "readable on a dense display. Everything else previews exactly as it bakes, so "
                    + "any value other than 1.0x makes the preview deliberately heavier than the print.",
                0),
            new StackLayout
            {
                Orientation = Orientation.Horizontal,
                Spacing = UiMetrics.SpaceMedium,
                VerticalContentAlignment = VerticalAlignment.Center,
                Items =
                {
                    new StackLayoutItem(_previewLineWeightSlider, expand: true),
                    _previewLineWeightValue
                }
            },
            expandWidget: true);
        var bakeTrackingControls = new AdaptiveControlGroup(UiMetrics.SpaceSmall, _untrackSelectedBakesButton, _untrackAllBakesButton);
        var bakeTrackingRow = new PropertyRow(
            CreateHelpLabel("Tracking", "Untrack baked objects you want to keep, so the next bake leaves them alone.", 0),
            bakeTrackingControls,
            expandWidget: true);
        var settingsInner = new StackLayout
        {
            Orientation = Orientation.Vertical, Spacing = UiMetrics.SpaceSmall, Padding = new Padding(UiMetrics.CardHorizontalPadding, UiMetrics.SpaceLarge),
            Items =
            {
                new StackLayoutItem(terrainColorRow, HorizontalAlignment.Stretch),
                new StackLayoutItem(surfaceImageRow, HorizontalAlignment.Stretch),
                new StackLayoutItem(opacityRow, HorizontalAlignment.Stretch),
                new StackLayoutItem(terrainDisplayRow, HorizontalAlignment.Stretch),
                new StackLayoutItem(_updateWhileDraggingCheck, HorizontalAlignment.Left),
                new StackLayoutItem(previewLineWeightRow, HorizontalAlignment.Stretch),
                new StackLayoutItem(toleranceRow, HorizontalAlignment.Stretch),
                new StackLayoutItem(slopeUnitRow, HorizontalAlignment.Stretch),
                new StackLayoutItem(_replacePreviousBakesCheck, HorizontalAlignment.Left),
                new StackLayoutItem(bakeTrackingRow, HorizontalAlignment.Stretch),
                new StackLayoutItem(layerTemplateRow, HorizontalAlignment.Stretch)
            }
        };

        _settingsContent = new Panel { Content = settingsInner, Visible = _settingsExpanded, BackgroundColor = UiTheme.CardBackground };

        var settingsCardBody = new StackLayout
        {
            Orientation = Orientation.Vertical,
            Spacing = 0,
            Items =
            {
                new StackLayoutItem(settingsHeader, HorizontalAlignment.Stretch),
                new StackLayoutItem(_settingsContent, HorizontalAlignment.Stretch)
            }
        };
        // A card's background and outer padding, but no accent strip: the strip marks a card you can add,
        // reorder or remove, and names its type. Terrain Settings is none of those - it belongs to the fixed
        // top of the panel - and its grey strip, borrowed from zone cards, read as one more zone.
        var settingsCard = new Panel
        {
            Padding = new Padding(UiMetrics.SpaceSmall, UiMetrics.SpaceXSmall),
            BackgroundColor = UiTheme.CardBackground,
            Content = settingsCardBody
        };

        return settingsCard;
    }

    private const string SurfaceImageHelp =
        "Images draped over the terrain, such as an orthophoto: pick picture frames (mhImportGeoTiff places "
        + "a GeoTIFF as one, already georeferenced) or any planar surface carrying an image. Each is projected "
        + "straight down. Where images overlap, the sharper one shows; ground no image covers keeps the "
        + "terrain color. Move a frame to adjust its placement. Appearance only: it never rebuilds the "
        + "terrain, and an analysis coloring the terrain shows instead while it is on.";

    /// <summary>Rebuilds the Surface Image pills for the selected terrain and refreshes its status line.</summary>
    private void RefreshSurfaceImageRow(RhinoDoc? doc, TerrainDefinition? terrain)
    {
        if (doc == null || terrain == null)
        {
            _surfaceImageEditorHost.Content = null;
            SetSurfaceImageStatus(null);
            return;
        }

        Guid terrainId = terrain.TerrainId;
        _surfaceImageEditorHost.Content = CreateSourceEditor(
            "Images",
            terrain.SurfaceImage,
            apply => MutateSurfaceImage(terrainId, apply),
            RhinoObjectType.Surface | RhinoObjectType.Brep,
            activeDoc => _controller.GetSelectedLayerPaths(activeDoc),
            SurfaceImageHelp);
        SetSurfaceImageStatus(SurfaceImageService.Describe(doc, terrain));
    }

    private void SetSurfaceImageStatus(string? text)
    {
        _surfaceImageStatus.Text = text ?? string.Empty;
        _surfaceImageStatus.Visible = !string.IsNullOrEmpty(text);
    }

    /// <summary>A texture finished (or failed): only the status line changes, so only it is refreshed.</summary>
    private void HandleSurfaceImageChanged(uint docSerial, Guid terrainId)
    {
        if (IsDisposed || !_isPanelLoaded)
            return;

        var doc = RhinoDoc.ActiveDoc;
        var terrain = doc == null ? null : _controller.GetSelectedTerrain(doc);
        if (doc == null || terrain == null || doc.RuntimeSerialNumber != docSerial || terrain.TerrainId != terrainId)
            return;

        SetSurfaceImageStatus(SurfaceImageService.Describe(doc, terrain));
    }

    /// <summary>The image set is appearance: the edit saves and redraws, and never schedules a rebuild.</summary>
    private void MutateSurfaceImage(Guid terrainId, Action<SourceReferenceSet> apply)
    {
        var doc = RhinoDoc.ActiveDoc;
        if (doc == null)
            return;

        _controller.MutateTerrain(doc, terrainId, terrain => apply(terrain.SurfaceImage), scheduleRebuild: false);
        SurfaceImageService.Invalidate(doc, terrainId);
        _controller.RefreshTerrainDisplay(doc, terrainId);
    }

    private void ApplyTerrainOpacity(int opacityPercent)
    {
        MutateSelectedTerrainLive(
            terrain => terrain.TerrainColorArgb = WithOpacityPercent(terrain.TerrainColorArgb, opacityPercent));
    }

    private void SetTerrainOpacityControls(int opacityPercent)
    {
        _isUpdatingOpacityControls = true;
        try
        {
            _terrainOpacityStepper.Value = opacityPercent;
            _terrainOpacitySlider.Value = opacityPercent;
        }
        finally
        {
            _isUpdatingOpacityControls = false;
        }
    }

    private void OnPickTerrainColor(object? sender, EventArgs e)
    {
        var doc = RhinoDoc.ActiveDoc;
        var terrain = doc == null ? null : _controller.GetSelectedTerrain(doc);
        if (doc == null || terrain == null)
            return;

        var colorDialog = new ColorDialog
        {
            Color = ToEtoColor(System.Drawing.Color.FromArgb(terrain.TerrainColorArgb))
        };

        if (colorDialog.ShowDialog(RhinoEtoApp.MainWindowForDocument(doc)) != DialogResult.Ok)
            return;

        int opacityPercent = GetOpacityPercent(terrain.TerrainColorArgb);
        MutateSelectedTerrain(item => item.TerrainColorArgb = WithOpacityPercent(ToArgb(colorDialog.Color), opacityPercent), scheduleRebuild: false);
        _controller.RefreshTerrainDisplay(doc, terrain.TerrainId);
    }

    private void ResetTerrainColor()
    {
        MutateSelectedTerrain(terrain => terrain.TerrainColorArgb = TerrainDefinition.DefaultTerrainColorArgb, scheduleRebuild: false);
        var doc = RhinoDoc.ActiveDoc;
        var terrain = doc == null ? null : _controller.GetSelectedTerrain(doc);
        if (doc != null && terrain != null)
            _controller.RefreshTerrainDisplay(doc, terrain.TerrainId);
    }

    /// <summary>
    /// Switches the unit every slope field reads and writes in. Nothing about the terrain changes — the
    /// definitions still store degrees — so this saves no document and schedules no rebuild; it only
    /// relabels and reformats the cards, which a plain refresh already does by marking every tab stale.
    /// </summary>
    private void OnSlopeUnitChanged(string key)
    {
        SlopeAnalyzer.SlopeUnit unit = AnalysisFormatting.ParseSlopeUnit(key);
        if (unit == SlopeUnitPreference.Current)
            return;

        SlopeUnitPreference.Current = unit;
        RefreshUi();
    }

    /// <summary>Dropdown text for a slope unit: the name plus the symbol the fields will show.</summary>
    private static string SlopeUnitLabel(SlopeAnalyzer.SlopeUnit unit)
    {
        return unit == SlopeAnalyzer.SlopeUnit.Ratio
            ? "Ratio (1:3)"
            : $"{SlopeInput.Name(unit)} ({SlopeInput.Suffix(unit)})";
    }

    /// <summary>Sets the slider and its readout without re-entering the ValueChanged handler.</summary>
    private void SetPreviewLineWeightControls(double weight)
    {
        double clamped = Math.Clamp(weight > 0.0 ? weight : 1.0, 0.3, 4.0);
        _previewLineWeightSlider.Value = (int)Math.Round(clamped * 10.0);
        _previewLineWeightValue.Text = UserNumber.Format(clamped, "0.0") + "x";
    }
}
