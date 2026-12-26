# MoleHill.Rhino/Registry

The Blender-style **type registry**: each terrain type ships one self-describing descriptor and the app
discovers it everywhere by reflection — no central switches to edit. Adding a type = drop one descriptor
(+ its `Model/*Definition.cs`). See `docs/architecture.md`.

There are four parallel families, each with a `*TypeDescriptor` base + reflection-discovered
`*TypeRegistry`:
- **Modifiers** — `ModifierTypeDescriptor` (richest: factory + `RunBuildStage` build dispatch + `Parameters`
  schema cards + menu chrome). Detailed below.
- **Objects** — `ObjectTypeDescriptor`/`ObjectTypeRegistry` (factory + card chrome + `Parameters` schema
  rows). Scatter keeps only its weighted block-mix editor as a small custom row.
- **Markers** — `MarkerTypeDescriptor`/`MarkerTypeRegistry` (factory + add-button text/help).
- **Analyses** — `AnalysisTypeDescriptor`/`AnalysisTypeRegistry` (factory + menu grouping + card chrome +
  `Parameters` schema cards, same shape as modifiers). Every card body is declared rows, including the Slope Units choice (its setter converts the ramp's
  range with the unit) and the comparison rows (`ComparisonParameters`). Two further hooks live on
  the descriptor: `Build(AnalysisBuildContext, definition)` runs the type in the analysis pass (returning
  null means "nothing built here"), and `DescribeResult(definition, summary, ResultFormatter)` returns the
  card's read-only "what the last build measured" rows as `ResultRow` data, which the panel draws
  generically (`AddResultRows`). Rows are data so a test can assert the text. A schema row can hide itself
  with `VisibleWhen`, including the `ColorRamp` row: Curvature shows its ramp only when it colours by value,
  since its landform classes are categories.
- **Annotations** — `AnnotationTypeDescriptor`/`AnnotationTypeRegistry`, the same shape against
  `AnnotationDefinition`. Section sources, the Insertion Point (`InsertionPoint` rows) and the comparison
  (`ComparisonParameters.Sections`) are declared like every other row. `Build` and `DescribeResult` mirror the
  analysis side; the Legend (drawn by the preview) and the Report Table (needs the zone schedule) return
  null from `Build` on purpose. `ContentTypeSwitchGuardTests` fails on a concrete-type switch outside
  `Registry/` and `Model/` unless the file is in its exemption list. There is no
  `IsAnnotation` flag any more: which family a type belongs to is settled by which descriptor base it
  derives from, so the two cannot disagree. Analyses evaluate the terrain, annotations describe it — see
  `docs/architecture.md` → "Analysis vs annotation".

All five feed `Services/Persistence/TerrainJsonTypeResolver`, which builds JSON polymorphism for every family from
its registry — there are **no `[JsonDerivedType]` lists** on the definition bases anymore. Discriminator
strings come from each descriptor's `Kind` and must stay stable so saved `.3dm` files load.

## Core
- `TerrainTypeRegistry.cs` — static registry; its static ctor reflects over this assembly, instantiates
  every concrete `ModifierTypeDescriptor`, and indexes them by CLR type and by `Kind`. Lookups:
  `Modifiers`, `ForModifierType(Type)`, `ForModifierKind(string)`, and unit-aware
  `CreateModifier(kind, ModelUnitContext)` (the `UnitSystem` overload remains for compatibility/tests).
- `ModifierTypeDescriptor.cs` — the abstract per-type contract. Declares: `Kind` (the JSON discriminator —
  **must stay stable** so saved `.3dm` files load), `DefinitionType`, `DisplayName`/`IconName`/`Subtitle`/
  `SortOrder`/`CanCreateFromMenu` (menu + card chrome), `Create(unitSystem)` (metre-authored defaults
  are converted through the registry's `ModelUnitContext` overload),
  `RunBuildStage(context)` (the build step), `Summarize(modifier)` (the collapsed-card line; helpers in
  `ModifierSummaryFormatting`), and `Parameters` (the card schema).

## What a descriptor drives
- **Factory** — `TerrainController.CreateModifier` → `Registry.CreateModifier`.
- **Panel** — add-menu, icon, subtitle, label all read the descriptor (`MoleHillPanel`).
- **Build** — `TerrainBuildService.Build` dispatches `descriptor.RunBuildStage(ctx)` instead of a switch;
  each descriptor forwards to its `XxxStage.Run(context)` (see `Services/Build/Stages/`).
  `ModifierBuildContext.cs` carries the per-stage mesh/fingerprint in/out.
- **Card** — `Parameters` (an ordered `ParameterDescriptor<ModifierDefinition>` list) is turned into Eto editor rows by
  `MoleHillPanel.Schema.cs`. The same schema is the contract for future **Grasshopper-component**
  generation (GH parity).
- `ProjectToModifierDescriptor` follows that path for Boundaries, Strength, and Feather; its Target Mesh
  row is declared in the same schema but positioned beside the bespoke MoleHill-terrain dropdown so the
  two mutually exclusive target forms read as one group.

## Parameter schema

Every family declares its card rows as `ParameterDescriptor<TDefinition>` — **one generic type for all
four**, closed over the family's definition root (`ModifierDefinition`, `AnalysisDefinition`,
`AnnotationDefinition`, `TerrainObjectDefinition`). It used to be four hand-cloned copies; they drifted
(the annotation copy's doc comments still described analyses, and colour fallbacks had two incompatible
signatures), which is what the merge fixes. The type argument is what keeps the families apart now: an
analysis accessor cannot be handed an annotation, so the schemas cannot be mixed and cannot drift.

Each descriptor-declaring file aliases its closed type for brevity:

```csharp
using AnnotationParam = MoleHill.Rhino.Registry.ParameterDescriptor<MoleHill.Rhino.Model.AnnotationDefinition>;
// ... AnnotationParam.Number("Interval", "Interval", a => …, (a, v) => …, min: 0.01)
```

- **`Kind`** (`ParameterKind`) — Sources / Number / OptionalNumber / Slider / Bool / ReadOnly / Choice /
  Color / ColorRamp / Text / FilePath / BlockMix. `FilePath` is a text row with a Browse button
  (`FileFilterName`/`FileExtensions` narrow the dialog); Displace's image is the first. Use the static factories (`Number`, `Slider`, `Sources`, …) rather
  than the object initializer; they set the accessor pair each kind needs.
- **`Unit`** (`ParameterUnit`) — what the number means: `None`, `ModelLength` (labelled with the
  document's unit abbreviation), `Degrees` (a *true* angle — a dihedral crease or a rotation, never
  converted), `Slope`, or `Percent`. Every numeric row declares one; the schema builder turns it into the
  row's trailing unit label. `Slope` additionally routes the row to the unit-aware slope field, which
  displays in `SlopeUnitPreference.Current` and accepts `25%` / `1:3` / `150prom` / `14deg` typed into it
  while the definition still stores degrees. Use the `Slope` / `OptionalSlope` / `SlopeSlider` factories rather
  than passing `unit:` by hand — they also apply the 0-90 bounds a stored angle needs.
  `ParameterSchemaGuardTests` fails if a parameter that reads as a slope does not declare it.
- **Accessors** — typed get/set delegates against the concrete definition (cast inside, mirroring the old
  hand-written card mutations). `ParameterSchemaGuardTests` asserts that every declared row actually
  carries the pair its kind requires, across all four families.
- **`VisibleWhen`** (`Func<TDefinition,bool>?`) — hides a row when it returns false, so a parameter can
  depend on another field: the Remesh Min Angle / Max Area rows only show when `Mode == "rebuild"`. It
  re-evaluates on every card rebuild, and since any edit (including the gating `Choice` dropdown) rebuilds
  the card via `StateChanged → RefreshUi`, gated rows appear/disappear live.
- **`Picker` / `Inline` / `Section(toggle:)`** — opt-in presentation, used by the zone and build-up cards:
  a `Choice` as a library field with a searchable list (`ChoicePicker`, `ChoicePicker.cs`), a `Bool` or
  `Number` kept on one line, and a section whose heading carries an on/off checkbox
  (`HasHeaderToggle`, through `GetBool`/`SetBool`). Other cards are unchanged unless they opt in.
- **`LabelFor` / `ChoiceOptionsFor`** — override the label or option list when either depends on live
  definition state (the slope-unit suffix on range labels; the value-format dropdown's "Custom" entry).
- **Commit hints** — `LiveScrub`, `LiveEdit`, `RefreshOnly`, `IncrementalCommit`, `RebuildAfterCommit`.
  These are **inert data on the descriptor**: it never acts on them. Each family's commit closure in
  `MoleHillPanel.Schema.cs` reads the ones it honours, which is how the families keep different
  save/rebuild semantics off a shared type. Leaving one unset is how a family opts out.
  - `RefreshOnly` — cheap preview recolor via `MutateAndRefreshAnalysis` (palette/range on Slope,
    Elevation, Cut-Fill).
  - `IncrementalCommit` — skip the full rebuild and run the type's own incremental rebuild; today only
    Contour, via `TerrainController.RebuildContourAnalysis` / `RefreshContourColor`.
  - `LiveScrub` — defer the document save and suppress the UI refresh mid-drag, so a save's
    `StateChanged` cannot rebuild the card out from under the gesture.
  - `LiveEdit` — commit per keystroke instead of on focus loss (objects).
  - `RebuildAfterCommit` — relayout the owning tab afterwards, for edits that change which rows exist.
- **Colour rows** — `FallbackColor` and `ColorDefaultTextFor` both take `(TerrainDefinition, TDefinition)`
  so a row can resolve "by layer" against the item's own output layer and fall back to the terrain's layer
  for that family.

Two kinds are whole controls rather than a labelled widget, and the row builder renders them through a
per-family bespoke hook:

- **`ColorRamp()`** — analyses only. Stops, linear/stepped mode, band interval and the mapped range in one
  card, rendered as `UI/ColorRampControl`. It needs no accessors because every field it edits lives on
  `AnalysisDefinition` itself, so declaring it is the whole of "this analysis is colour-mapped". Always a
  refresh-only commit — re-running an analysis to change a swatch would make dragging a stop unusable.
  Slope, Elevation and Cut/Fill each declare one. Annotations draw rather than colour-map, so none has it.
- **`BlockMix()`** — Scatter alone; the weighted block-definition editor.

`ObjectParameterCatalog.cs` declares the rotation/scale/seed/offset rows every terrain-object type shares
once; `ObjectTypeDescriptor.Parameters` defaults to `ObjectParameterCatalog.Common` (not an empty list, so
object types that declare nothing still get the shared rows), and Scatter appends `CommonTransforms` to
its own. `AnnotationParameterCatalog` in `AnnotationDescriptors.cs` does the same for annotations
(`VerticalExaggeration()`, `SlopeUnitChoice()`, and the `BlockAttributeTail<TAnalysis>()` iterator that
yields the shared value-format/prefix/suffix/scale/colour tail).

Other pieces in this folder:

- `AnalysisTypeDescriptor.DescribeBlocker(terrain, analysis)` — why this analysis cannot produce anything
  yet, or null when it is ready. Cut/fill needs a surface to compare against, waterflow needs start
  points, a section needs a curve; without them these types run, succeed, and emit nothing, and the card
  fills with plausible controls and placeholder numbers while nothing says which one is holding it up.
  The panel puts the message on a warning surface at the top of the card, above the controls, and it
  names the control to reach for. Phrase it as the thing to do, not as a failure.
- `LayerRoleRegistry.cs` (+ `LayerRoleDescriptor`, `LayerAppearanceDefaults`, `LayerRoleFacets`) — the
  single declaration of every output destination: stable id, parent, default path, appearance, and whether
  its colour is data or drafting. The shipped layer template is generated from it. See
  `docs/architecture.md` → "Output layer roles".
- `ZoneParameterCatalog.cs` — the zone card's rows (Zone Area, Priority by elevation, Material, Build-up,
  Outline; a **Hatch** section switched by its heading, with Pattern, Scale, Rotation; **Output**: Layer,
  Mesh per boundary). Document choices are pickers (`ChoicePicker`), switches and the hatch numbers are
  one-line (`Inline`). Zones are one type,
  not a family, so they have no descriptor registry, but their card is built from declared rows like every
  other. Its option lists (layers, materials, hatch patterns) each have a pure overload the tests call,
  because the document-reading one needs Rhino's native runtime.
- `BuildUpParameterCatalog.cs` — a build-up layer's rows, split into `LineRows` (Name, Thickness, Section
  Colour: shown in the layer list and edited for the selected layer) and `DetailRows` (Material, Pattern:
  pickers under them), and the build-up's one-line description. The zone's Build-up row is drawn by the
  panel (a picker with its New entries, and the build-up drawn under it). The build-up cards are document cards, drawn at
  the foot of the Zones tab by `UI/MoleHillPanel.BuildUps.cs`.
- `GeometryInputParameterCatalog.cs` — the boundary-peel rows (`Enabled`, `Max Edge`, `Max Angle`,
  `Slope Limit`) shared by Triangulate and Add Geometry, declared once the way `ObjectParameterCatalog`
  declares the shared object rows. The catalog opens its own closed "Peel Border" section; the rows were hand-written until the
  slope-unit work, which is exactly why `Slope Limit` escaped the schema guard and shipped as an
  unlabelled degrees field.
- `AnalysisFormatting.cs` — pure slope-unit/value-format/layer-color formatting helpers shared by the
  schema descriptors and the panel's hand-written rows. Lives here (not in `MoleHill.Rhino.UI`) so
  `MoleHill.Rhino.Tests`, which links `Registry/*.cs` directly without a UI reference, can still compile
  the analysis descriptors that use them.
- There is no custom-draw escape hatch any more: Triangulate's sections, its Data Clip Rectangle and
  GeoTIFF import (`RowAction`s on their Sources rows), Grade Path's geometry rows and Project To's targets
  (`TerrainReference` plus a single-object Sources row) are all declared, in card order.

## Adding a modifier
1. Add `Model/<Name>ModifierDefinition.cs` (no `[JsonDerivedType]` — the resolver registers it from the
   descriptor's `Kind`).
2. Add `<Name>ModifierDescriptor.cs` here: set `Kind`/metadata, `Create`, a
   `Services/Build/Stages/<Name>Stage.cs` static class with `Run(ModifierBuildContext)`, and a `Parameters` schema.
3. That's it — serialization, menu, factory, build dispatch, and card all pick it up via reflection.

`SimplifyModifierDescriptor` is the mode-dependent example: its ordinary Choice row reveals either a
model-length deviation, unitless integer vertex cap, or percentage row, dispatches through
`SimplifyStage.Run`, and relies on the generic card and JSON paths without bespoke UI.

## Stage reports

A modifier stage may tell its card what its last run measured: it builds a `ModifierStageReport`
(`ResultRow`s plus an optional warning) and stores it on its own `StageCacheEntry.StageReport` after
`ExecuteCachedMeshStage`, so a cache hit keeps the cached run's report. The panel reads it through
`TerrainController.GetModifierStageReport` and draws the warning on the card's warning surface and the rows
with the same `AddResultRows` the analyses use — no type switch, so any modifier can report.
`TerrainCardResultSignature` includes it. Displace is the first user (`DisplaceModifierDescriptor.DescribeResult`:
sampling against the noise or pixel size, the offset range, held vertices).

## Serialization
`Services/Persistence/TerrainJsonTypeResolver` builds `ModifierDefinition` JSON polymorphism from this registry
(descriptor `Kind` = discriminator) plus two deserialize-only legacy shims (`mesh-areas`,
`mesh-collage`). It's wired into `TerrainSerializer.SharedOptions`, used by every whole-terrain
(de)serialization site (save/load + the clone paths). Keep each `Kind` stable — it's the on-disk
discriminator.

## Wording

Labels, help and subtitles follow the glossary in `docs/architecture.md` → "Modifier vocabulary"
(breakline, boundary, border, crease, incoming mesh, Protect, Height Protection). A row's `Key` is its
on-disk name and never changes for wording; only `Label`/`Help` do. `ModifierVocabularyGuardTests`
fails on the retired words (constraint, feature, pinned, fixity, upstream).

## Card layout as data

A card's grouping and wording are declared here, not drawn in the panel:

- `ParameterDescriptor.Section(key, title, ...)` opens a collapsible group; the rows after it belong to it.
  A section can take its title from the card (`titleFor`), summarise what is set inside (`summary`) and
  hide with its rows (`visibleWhen`). Open/closed is a per-user preference per card type.
- `ParameterSections.Arrange` groups rows that come from more than one list (a type's own rows plus a
  shared catalog); rows no group names stay, ungrouped, at the end.
- Choices: 2-3 fixed options are segments; `PreferDropDown` opts out, `segmented` opts a card-dependent
  list in, `fullRow` makes a card's primary mode, `optionHelp` explains each option on its segment.
- `OptionalNumber(..., blankText)` names a blank field's meaning ("Auto", "No limit").
- `PlanPoint` is a point picked in plan (Pick Point / Picked pill, x clears to 0,0); `AppliesTo` hides
  a row whose value has no effect on this terrain (a report section with nothing to report).
- A number row with no declared unit shows the unit of the definition property it edits (`ParameterUnits`).
- `SummaryText` joins summary parts with " · ", writes numbers with a point and counts sources
  ("2 objects · 1 layer").
- `AnnotationParameterCatalog.TextSize()` places an annotation's Text Size readout among its rows.
- `ComparisonModes` reads Earthworks', Cut / Fill's and the section cards' comparison (Off / Original /
  Terrain / Geometry) from the references they already save, so there is no stored mode to migrate.
  Switching clears the other mode's reference (the build cannot fall back on a hidden one) and parks it
  for the session, so switching back restores it.
