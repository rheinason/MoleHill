using Eto.Forms;
using MoleHill.Core.Analysis;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using MoleHill.Rhino.Services;
using Rhino;

namespace MoleHill.Rhino.UI;

// Schema-driven card bodies. A terrain type declares its inputs as an ordered
// ParameterDescriptor<TDefinition> list (Registry side, Eto-free) and one generic builder turns each into
// the matching reusable editor primitive from MoleHillPanel.Editors.cs. Adding or changing a type's
// inputs is then data, not UI plumbing — and the same schema is the contract that will generate the
// Grasshopper component.
//
// All four families (modifiers, analyses, annotations, objects) share BuildSchemaRow. What stays
// per-family is the commit closure each one passes in: a family's own save/rebuild/refresh semantics live
// there, and the descriptor's commit-hint flags are inert data that closure interprets. Kinds needing a
// whole bespoke control (ColorRamp, BlockMix) come in through the optional bespoke hook.
public sealed partial class MoleHillPanel
{
    /// <summary>
    /// Builds one editor row for <paramref name="parameter"/> against <paramref name="definition"/>.
    ///
    /// <paramref name="commit"/> is the family's mutation wrapper — it receives the mutation to apply and
    /// is responsible for honouring whichever of the descriptor's commit hints that family observes.
    /// <paramref name="bespoke"/> renders the kinds that are not expressible as a shared primitive; when
    /// it is null for such a kind the row is an empty panel, so a family simply never declaring that kind
    /// costs nothing.
    ///
    /// <paramref name="streamSliderCommits"/> lets a live-scrub slider commit while it is being dragged
    /// rather than once it rests. A family passes false when a commit does more than rebuild the preview:
    /// Plant and Orient move real document objects on every build.
    /// </summary>
    private Control BuildSchemaRow<TDef>(
        TerrainDefinition terrain,
        TDef definition,
        ParameterDescriptor<TDef> parameter,
        Action<Action<TDef>> commit,
        Func<ParameterDescriptor<TDef>, TDef, Control>? bespoke = null,
        bool streamSliderCommits = true)
        where TDef : class
    {
        string label = parameter.LabelFor?.Invoke(definition) ?? parameter.Label;
        // Declared, or taken from the definition property the row edits (a [ModelLength] field shows "m").
        ParameterUnit unit = ParameterUnits.Effective(parameter, definition.GetType());

        switch (parameter.Kind)
        {
            case ParameterKind.Sources:
            {
                void Apply(Action<SourceReferenceSet> apply) => commit(item =>
                {
                    apply(parameter.GetSources!(item));
                    parameter.AfterSourcesChanged?.Invoke(item);
                });

                if (parameter.SingleObject)
                    return CreateSingleObjectEditor(label, parameter.GetSources!(definition), Apply, parameter.ObjectFilter, parameter.Help);

                return CreateSourceEditor(
                    label,
                    parameter.GetSources!(definition),
                    Apply,
                    parameter.ObjectFilter,
                    doc => _controller.GetSelectedLayerPaths(doc),
                    parameter.Help,
                    parameter.Action is { } action ? CreateRowActionButton(action, terrain, definition) : null);
            }

            case ParameterKind.Number:
                // A slope is stored in degrees but neither shown nor typed that way, so it gets the
                // unit-aware field instead of a stepper. Everything else keeps the stepper and gains
                // only the trailing unit label.
                if (parameter.Unit == ParameterUnit.Slope)
                {
                    return CreateSlopeEditor(
                        label,
                        parameter.GetNumber!(definition),
                        value => commit(item => parameter.SetNumber!(item, value)),
                        parameter.Help);
                }

                return CreateNumericEditor(
                    label,
                    parameter.GetNumber!(definition),
                    value => commit(item => parameter.SetNumber!(item, value)),
                    parameter.DecimalPlaces,
                    parameter.Help,
                    parameter.Min,
                    parameter.Max,
                    liveEdit: parameter.LiveEdit,
                    step: parameter.Step,
                    unitSuffix: ResolveUnitSuffix(unit),
                    inline: parameter.Inline);

            case ParameterKind.OptionalNumber:
                if (parameter.Unit == ParameterUnit.Slope)
                {
                    return CreateSlopeEditor(
                        label,
                        parameter.GetNumber!(definition),
                        value => commit(item => parameter.SetNumber!(item, value)),
                        parameter.Help,
                        inheritedDegrees: parameter.InheritedValue!(definition));
                }

                return CreateOptionalNumericEditor(
                    label,
                    parameter.GetNumber!(definition),
                    parameter.InheritedValueFromTerrain?.Invoke(terrain, definition) ?? parameter.InheritedValue!(definition),
                    value => commit(item => parameter.SetNumber!(item, value)),
                    parameter.DecimalPlaces,
                    parameter.Help,
                    unitSuffix: ResolveUnitSuffix(unit),
                    blankText: parameter.BlankText,
                    inline: parameter.Inline);

            case ParameterKind.Slider:
                // The slider track stays in the stored unit (degrees for a slope — the only bounded
                // slope axis to drag along); only the value box speaks the user's unit.
                bool slopeSlider = parameter.Unit == ParameterUnit.Slope;
                return CreateSliderNumericEditor(
                    label,
                    parameter.GetNumber!(definition),
                    value => commit(item => parameter.SetNumber!(item, value)),
                    parameter.SoftMin,
                    parameter.SoftMax,
                    parameter.DecimalPlaces,
                    parameter.Min,
                    parameter.Max,
                    parameter.Help,
                    unitSuffix: ResolveUnitSuffix(unit),
                    formatValue: slopeSlider
                        ? degrees => SlopeInput.FormatDegreesAsUnit(degrees, SlopeUnitPreference.Current)
                        : null,
                    parseValue: slopeSlider
                        ? text => SlopeInput.TryParseToDegrees(text, SlopeUnitPreference.Current, out double degrees)
                            ? degrees
                            : null
                        : null,
                    // Only a row whose commit is the cheap mid-gesture one may commit while it moves.
                    streamCommits: streamSliderCommits && parameter.LiveScrub && !parameter.RebuildAfterCommit);

            case ParameterKind.Bool:
                if (parameter.Inline)
                {
                    return CreateInlineCheckEditor(
                        label,
                        parameter.GetBool!(definition),
                        value => commit(item => parameter.SetBool!(item, value)),
                        parameter.Help ?? string.Empty);
                }

                return CreateCheckEditor(
                    label,
                    parameter.GetBool!(definition),
                    value => commit(item => parameter.SetBool!(item, value)),
                    parameter.Help ?? string.Empty);

            case ParameterKind.ReadOnly:
                return CreateReadOnlyValueRow(
                    label,
                    parameter.GetReadOnlyFromTerrain?.Invoke(terrain, definition) ?? parameter.GetReadOnly!(definition),
                    parameter.Help ?? string.Empty);

            case ParameterKind.Choice:
            {
                var options = parameter.ChoiceOptionsFor?.Invoke(definition) ?? parameter.ChoiceOptions!;
                string selected = parameter.GetText!(definition) ?? string.Empty;
                Action<string> choose = value => commit(item => parameter.SetText!(item, value));
                string help = parameter.Help ?? string.Empty;
                if (parameter.Picker != ChoicePicker.None)
                    return CreatePickerEditor(label, options, selected, choose, help, parameter.Picker);

                // Two or three fixed modes are segments; a list that depends on the document, or a longer
                // one, stays a drop-down (design review: segmented controls for 2-3 meaningful modes).
                bool modes = (parameter.ChoiceOptionsFor == null || parameter.PreferSegments)
                    && options.Count is 2 or 3
                    && !parameter.PreferDropDown;
                return modes
                    ? CreateSegmentedEditor(label, options, selected, choose, help, parameter.ChoiceOptionHelp, parameter.FullRow)
                    : CreateDropDownEditor(label, options, selected, choose, help);
            }

            case ParameterKind.Color:
                return CreateOptionalColorEditor(
                    label,
                    parameter.GetColor!(definition),
                    value => commit(item => parameter.SetColor!(item, value)),
                    parameter.Help ?? string.Empty,
                    parameter.FallbackColor?.Invoke(terrain, definition),
                    parameter.ColorDefaultTextFor?.Invoke(terrain, definition) ?? "(by layer)");

            case ParameterKind.InsertionPoint:
            {
                (bool picked, double x, double y, double z) = parameter.GetInsertion!(definition);
                return CreatePointPickRow(
                    label,
                    picked,
                    $"({UserNumber.Format(x, "F2")}, {UserNumber.Format(y, "F2")}, {UserNumber.Format(z, "F2")})",
                    parameter.Help ?? string.Empty,
                    "Pick insertion point",
                    point => commit(item => parameter.SetInsertion!(item, point)),
                    () => commit(item => parameter.SetInsertion!(item, null)),
                    "Place it automatically again.");
            }

            case ParameterKind.TerrainReference:
            {
                var rows = new DynamicLayout { DefaultSpacing = new Eto.Drawing.Size(UiMetrics.SpaceMedium, UiMetrics.SpaceMedium) };
                Guid? selected = parameter.GetTerrainReference!(definition);
                rows.AddRow(CreateCompareTerrainEditor(
                    terrain,
                    selected,
                    id => commit(item => parameter.SetTerrainReference!(item, id)),
                    parameter.Help ?? CompareTerrainHelp,
                    label,
                    parameter.NoTerrainLabel,
                    parameter.OffersTerrain));
                if (selected is { } referenceId &&
                    CreateCompareTerrainStatusRow(terrain, referenceId, parameter.TerrainReferenceMeanwhile ?? string.Empty) is { } status)
                {
                    rows.AddRow(status);
                }

                return rows;
            }

            case ParameterKind.Key:
            {
                var items = new StackLayout
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = UiMetrics.SpaceLarge,
                    VerticalContentAlignment = VerticalAlignment.Center,
                };
                foreach ((int argb, string name) in parameter.GetKey!(definition))
                {
                    items.Items.Add(new StackLayout
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = UiMetrics.SpaceSmall,
                        VerticalContentAlignment = VerticalAlignment.Center,
                        Items =
                        {
                            new Panel
                            {
                                Size = new Eto.Drawing.Size(UiMetrics.CardTypeIconSize, UiMetrics.CardTypeIconSize),
                                BackgroundColor = Eto.Drawing.Color.FromArgb(argb),
                            },
                            UiControls.Label(name),
                        },
                    });
                }

                return new PropertyRow(CreateHelpLabel(label, parameter.Help ?? string.Empty, 0), items, expandWidget: true);
            }

            case ParameterKind.Placeholder:
                return bespoke?.Invoke(parameter, definition) ?? new Panel();

            case ParameterKind.PlanPoint:
            {
                (double x, double y) = parameter.GetPlanPoint!(definition);
                bool picked = x != 0.0 || y != 0.0;
                return CreatePointPickRow(
                    label,
                    picked,
                    $"({UserNumber.Format(x, "F2")}, {UserNumber.Format(y, "F2")})",
                    parameter.Help ?? string.Empty,
                    $"Pick {label.ToLowerInvariant()}",
                    point => commit(item => parameter.SetPlanPoint!(item, point.X, point.Y)),
                    () => commit(item => parameter.SetPlanPoint!(item, 0.0, 0.0)),
                    "Back to world 0,0.");
            }

            case ParameterKind.Text:
                return CreateCommittedTextEditor(
                    label,
                    parameter.GetText!(definition) ?? string.Empty,
                    value => commit(item => parameter.SetText!(item, value)),
                    parameter.Help ?? string.Empty,
                    parameter.TrimText,
                    parameter.PlaceholderFor?.Invoke(terrain, definition));

            case ParameterKind.FilePath:
                return CreateFilePathEditor(
                    label,
                    parameter.GetText!(definition) ?? string.Empty,
                    value => commit(item => parameter.SetText!(item, value)),
                    parameter.Help ?? string.Empty,
                    parameter.FileFilterName ?? "Files",
                    parameter.FileExtensions ?? Array.Empty<string>());

            case ParameterKind.BlockPicker:
                return CreateAnnotationBlockEditor(
                    label,
                    parameter.GetText!(definition),
                    parameter.BlockTemplate,
                    parameter.Help,
                    value => commit(item => parameter.SetText!(item, value)));

            // Whole-control kinds. Only the family that owns one passes a bespoke renderer for it:
            // ColorRamp is analyses (they are colour-mapped; modifiers change geometry and annotations
            // draw), BlockMix is Scatter alone. Anyone else declaring one gets an empty row rather than a
            // throw, which keeps the shared enum exhaustively handled.
            case ParameterKind.ColorRamp:
            case ParameterKind.BlockMix:
            case ParameterKind.GoingTable:
                return bespoke?.Invoke(parameter, definition) ?? new Panel();

            default:
                throw new ArgumentOutOfRangeException(nameof(parameter), parameter.Kind, "Unhandled parameter kind.");
        }
    }

    /// <summary>
    /// The trailing unit label for a numeric row. Model lengths resolve against the active document so a
    /// terrain in feet does not claim millimetres; the slope unit comes from the user's preference, which
    /// is why every slope row relabels the moment that preference changes.
    /// </summary>
    private static string? ResolveUnitSuffix(ParameterUnit unit) => unit switch
    {
        ParameterUnit.ModelLength => RhinoDoc.ActiveDoc is { } doc
            ? ModelUnits.Abbreviation(doc.ModelUnitSystem)
            : null,
        ParameterUnit.Degrees => "°",
        ParameterUnit.Slope => SlopeInput.Suffix(SlopeUnitPreference.Current),
        ParameterUnit.Percent => "%",
        _ => null
    };

    /// <summary>
    /// Appends <paramref name="definition"/>'s declared rows to <paramref name="layout"/>, in order: every
    /// family's card body goes through here. A <see cref="ParameterKind.Section"/> entry collects the rows
    /// after it, up to the next section, into a <see cref="CardSection"/>; a section none of whose rows is
    /// visible is not drawn, and a section hidden by its own <c>VisibleWhen</c> hides its rows.
    /// <paramref name="buildRow"/> returns null for a row the card places elsewhere. A section with a
    /// heading switch (<see cref="ParameterDescriptor{TDefinition}.HasHeaderToggle"/>) commits it through
    /// <paramref name="commit"/>; without one, the switch is drawn but does nothing.
    /// </summary>
    private static void AddSchemaRows<TDef>(
        DynamicLayout layout,
        string cardKind,
        TDef definition,
        IEnumerable<ParameterDescriptor<TDef>> parameters,
        Func<ParameterDescriptor<TDef>, Control?> buildRow,
        TerrainDefinition? terrain = null,
        Action<Action<TDef>>? commit = null)
        where TDef : class
    {
        ParameterDescriptor<TDef>? section = null;
        DynamicLayout? sectionBody = null;
        int sectionRows = 0;
        bool skippingSection = false;

        void CloseSection()
        {
            if (section != null && sectionBody != null && sectionRows > 0)
            {
                ParameterDescriptor<TDef> owner = section;
                CardSectionToggle? toggle = owner.HasHeaderToggle
                    ? new CardSectionToggle(
                        owner.GetBool!(definition),
                        value => commit?.Invoke(item => owner.SetBool!(item, value)),
                        owner.Help ?? string.Empty)
                    : null;
                layout.AddRow(new CardSection(
                    cardKind,
                    owner.Key,
                    owner.LabelFor?.Invoke(definition) ?? owner.Label,
                    owner.ExpandedByDefault,
                    owner.SummaryFor == null ? null : SummaryText.Invariant(() => owner.SummaryFor(definition)),
                    sectionBody,
                    toggle));
            }

            section = null;
            sectionBody = null;
            sectionRows = 0;
        }

        foreach (var parameter in parameters)
        {
            bool visible = (parameter.VisibleWhen == null || parameter.VisibleWhen(definition)) &&
                (terrain == null || parameter.AppliesTo == null || parameter.AppliesTo(terrain));
            if (parameter.Kind == ParameterKind.Section)
            {
                CloseSection();
                skippingSection = !visible;
                if (visible)
                {
                    section = parameter;
                    sectionBody = UiLayouts.CardBody();
                    sectionBody.Padding = new Eto.Drawing.Padding(0);
                }

                continue;
            }

            if (!visible || skippingSection)
                continue;

            Control? row = buildRow(parameter);
            if (row == null)
                continue;

            if (sectionBody != null)
            {
                sectionBody.AddRow(row);
                sectionRows++;
            }
            else
            {
                layout.AddRow(row);
            }
        }

        CloseSection();
    }

    // ---- Modifiers ----

    /// <summary>
    /// Appends a row per declared parameter for <paramref name="modifier"/>'s type.
    /// Every registered type declares rows (<c>EveryCardType_DeclaresItsRows</c>), so there is no fallback.
    /// </summary>
    private void BuildSchemaModifierBody(DynamicLayout layout, TerrainDefinition terrain, ModifierDefinition modifier)
    {
        var descriptor = TerrainTypeRegistry.ForModifierType(modifier.GetType());
        if (descriptor == null || descriptor.Parameters.Count == 0)
            return; // unreachable: EveryCardType_DeclaresItsRows

        AddSchemaRows(layout, descriptor.Kind, modifier, descriptor.Parameters, parameter =>
            BuildModifierSchemaRow(terrain, modifier, parameter));
    }

    /// <summary>
    /// Modifier rows commit straight through <see cref="MutateModifier"/>. Only sliders declare
    /// <c>LiveScrub</c>, so every other kind takes the plain save-and-rebuild path it had before.
    /// </summary>
    private Control BuildModifierSchemaRow(
        TerrainDefinition terrain,
        ModifierDefinition modifier,
        ParameterDescriptor<ModifierDefinition> parameter)
    {
        Guid terrainId = terrain.TerrainId;
        Guid modifierId = modifier.Id;

        return BuildSchemaRow(
            terrain,
            modifier,
            parameter,
            apply => MutateModifier(
                terrainId,
                modifierId,
                apply,
                deferDocumentSave: parameter.LiveScrub,
                suppressImmediateUiRefresh: parameter.LiveScrub));
    }

    // ---- Analyses ----

    /// <summary>
    /// Appends a row per declared parameter for <paramref name="analysis"/>'s type.
    /// Every registered type declares rows (<c>EveryCardType_DeclaresItsRows</c>), so there is no fallback.
    /// </summary>
    private void BuildSchemaAnalysisBody(DynamicLayout layout, TerrainDefinition terrain, AnalysisDefinition analysis)
    {
        var descriptor = AnalysisTypeRegistry.ForType(analysis.GetType());
        if (descriptor == null || descriptor.Parameters.Count == 0)
            return; // unreachable: EveryCardType_DeclaresItsRows

        AddSchemaRows(layout, descriptor.Kind, analysis, descriptor.Parameters,
            parameter => BuildAnalysisSchemaRow(terrain, analysis, parameter));
    }

    private Control BuildAnalysisSchemaRow(
        TerrainDefinition terrain,
        AnalysisDefinition analysis,
        ParameterDescriptor<AnalysisDefinition> parameter)
    {
        Guid terrainId = terrain.TerrainId;
        Guid analysisId = analysis.Id;

        return BuildSchemaRow(
            terrain,
            analysis,
            parameter,
            apply => CommitAnalysisMutation(parameter, terrainId, analysisId, apply),
            (declared, item) => declared.Kind switch
            {
                ParameterKind.ColorRamp => CreateColorRampEditor(terrain, item),
                ParameterKind.GoingTable when item is GradientComplianceAnalysisDefinition compliance =>
                    CreateGoingTableEditor(compliance, declared, apply => CommitAnalysisMutation(declared, terrainId, analysisId, apply)),
                _ => new Panel(),
            });
    }

    /// <summary>
    /// Commits an analysis-schema row's edit per its descriptor flags: <c>IncrementalCommit</c>
    /// (contour-style — skip the full rebuild and run the type's own incremental rebuild instead),
    /// <c>RefreshOnly</c> (cheap preview recolor, no rebuild), or the default full analysis rebuild.
    /// </summary>
    private void CommitAnalysisMutation(
        ParameterDescriptor<AnalysisDefinition> parameter,
        Guid terrainId,
        Guid analysisId,
        Action<AnalysisDefinition> apply)
    {
        if (parameter.IncrementalCommit)
        {
            AnalysisDefinition? mutated = null;
            MutateAnalysis(terrainId, analysisId, item =>
            {
                apply(item);
                mutated = item;
            }, scheduleRebuild: false);

            var doc = RhinoDoc.ActiveDoc;
            if (doc == null || mutated == null)
                return;

            _controller.RebuildContourAnalysis(doc, terrainId, analysisId);
            return;
        }

        if (parameter.RefreshOnly)
        {
            MutateAndRefreshAnalysis(terrainId, analysisId, apply);
            return;
        }

        MutateAnalysis(terrainId, analysisId, apply, scheduleRebuild: true);
    }

    // ---- Annotations ----

    /// <summary>
    /// Appends a row per declared parameter for <paramref name="annotation"/>'s type.
    /// Every registered type declares rows (<c>EveryCardType_DeclaresItsRows</c>), so there is no fallback.
    /// </summary>
    private void BuildSchemaAnnotationBody(DynamicLayout layout, TerrainDefinition terrain, AnnotationDefinition annotation)
    {
        var descriptor = AnnotationTypeRegistry.ForType(annotation.GetType());
        if (descriptor == null || descriptor.Parameters.Count == 0)
            return; // unreachable: EveryCardType_DeclaresItsRows

        AddSchemaRows(layout, descriptor.Kind, annotation, descriptor.Parameters,
            parameter => BuildAnnotationSchemaRow(terrain, annotation, parameter), terrain);
    }

    private Control BuildAnnotationSchemaRow(
        TerrainDefinition terrain,
        AnnotationDefinition annotation,
        ParameterDescriptor<AnnotationDefinition> parameter)
    {
        Guid terrainId = terrain.TerrainId;
        Guid annotationId = annotation.Id;

        if (parameter.Key == ComparisonParameters.SectionProfilesKey && annotation is TerrainSectionAnnotationDefinitionBase section)
        {
            var profiles = new DynamicLayout { DefaultSpacing = new Eto.Drawing.Size(UiMetrics.SpaceMedium, UiMetrics.SpaceMedium) };
            AddSectionProfileRows(profiles, terrain, section);
            return profiles;
        }

        if (parameter.Key == AnnotationParameterCatalog.TextSizeKey)
        {
            var textSize = new DynamicLayout { DefaultSpacing = new Eto.Drawing.Size(UiMetrics.SpaceMedium, UiMetrics.SpaceMedium) };
            AppendAnnotationTextSizeRows(textSize, terrain, annotation);
            return textSize;
        }

        return BuildSchemaRow(
            terrain,
            annotation,
            parameter,
            apply => CommitAnnotationMutation(parameter, terrainId, annotationId, apply));
    }

    /// <summary>
    /// Commits an annotation-schema row's edit per its descriptor flags: <c>IncrementalCommit</c>
    /// (contour-style — skip the full rebuild and run the type's own incremental rebuild instead),
    /// <c>RefreshOnly</c> (cheap preview recolor, no rebuild), or the default full rebuild.
    /// </summary>
    private void CommitAnnotationMutation(
        ParameterDescriptor<AnnotationDefinition> parameter,
        Guid terrainId,
        Guid annotationId,
        Action<AnnotationDefinition> apply)
    {
        if (parameter.IncrementalCommit)
        {
            AnnotationDefinition? mutated = null;
            MutateAnnotation(terrainId, annotationId, item =>
            {
                apply(item);
                mutated = item;
            }, scheduleRebuild: false);

            var doc = RhinoDoc.ActiveDoc;
            if (doc == null || mutated == null)
                return;

            if (mutated is ContourAnnotationDefinition contour && parameter.Kind == ParameterKind.Color)
                _controller.RefreshContourColor(doc, terrainId, annotationId, contour.ColorArgb);
            else
                _controller.RebuildContourAnalysis(doc, terrainId, annotationId);
            return;
        }

        if (parameter.RefreshOnly)
        {
            MutateAndRefreshAnnotation(terrainId, annotationId, apply);
            return;
        }

        MutateAnnotation(terrainId, annotationId, apply, scheduleRebuild: true);
    }

    // ---- Terrain objects ----

    private void BuildSchemaObjectBody(DynamicLayout layout, TerrainDefinition terrain, TerrainObjectDefinition definition)
    {
        var descriptor = ObjectTypeRegistry.ForType(definition.GetType());
        if (descriptor == null || descriptor.Parameters.Count == 0)
            return; // unreachable: EveryCardType_DeclaresItsRows

        if (definition is ScatterObjectDefinition scatter)
        {
            BuildScatterSections(layout, terrain, scatter, descriptor.Parameters);
            return;
        }

        AddSchemaRows(layout, descriptor.Kind, definition, descriptor.Parameters,
            parameter => BuildObjectSchemaRow(terrain, definition, parameter));
        layout.AddRow(CreateObjectPlacementActions(terrain, definition, descriptor.Kind));
        layout.AddRow(CreateReadOnlyValueRow("Placement",
            $"{definition.LastPlacedObjectCount} placed · {definition.LastSkippedObjectCount} skipped",
            $"{definition.ReleasedObjectIds.Count} released objects are excluded from this card. Bake keeps objects live. Release leaves them placed and stops this card controlling them. Failed placements leave the object unchanged; see diagnostics below."));

    }

    private Control BuildObjectSchemaRow(
        TerrainDefinition terrain,
        TerrainObjectDefinition definition,
        ParameterDescriptor<TerrainObjectDefinition> parameter)
    {
        Guid terrainId = terrain.TerrainId;
        Guid definitionId = definition.Id;
        if (definition is ScatterObjectDefinition scatter)
        {
            if (parameter.Key == "zoneSelection")
                return CreateScatterZoneSelector(terrain, scatter);
            if (parameter.Key == "perAreaDensity")
                return CreateScatterDensityEditor(terrain, scatter, parameter);
        }

        void Commit(Action<TerrainObjectDefinition> apply)
        {
            bool previewOnly = definition is ScatterObjectDefinition && parameter.Key is "previewMode" or "previewCap" or "densityUnit";
            MutateObjectDefinition(
                terrainId,
                definitionId,
                apply,
                scheduleRebuild: !previewOnly,
                deferDocumentSave: parameter.LiveScrub,
                suppressImmediateUiRefresh: parameter.LiveScrub);

            if (previewOnly && RhinoDoc.ActiveDoc is { } previewDoc)
                _controller.RefreshTerrainDisplay(previewDoc, terrainId);

            if (parameter.RebuildAfterCommit)
            {
                var doc = RhinoDoc.ActiveDoc;
                if (doc != null)
                    RebuildObjectsLayout(_controller.GetSelectedTerrain(doc));
            }
        }

        return BuildSchemaRow(
            terrain,
            definition,
            parameter,
            Commit,
            (_, item) => item is ScatterObjectDefinition scatter
                ? CreateScatterBlockMixEditor(terrain, scatter)
                : new Panel(),
            // Scatter is conduit preview only; Plant and Orient transform document objects per build.
            streamSliderCommits: definition is ScatterObjectDefinition);
    }
}
