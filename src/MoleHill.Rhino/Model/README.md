# MoleHill.Rhino/Model

The serializable terrain definition — what's saved as JSON in the .3dm and drives every build. Plain
data (no Rhino API beyond geometry refs). `TerrainSerializer` (in `Services/`) round-trips these with
`System.Text.Json` polymorphism + `SchemaVersion` migrations (`Services/Persistence/TerrainSchemaMigrations.cs`).
A definition normalizes its own fields after load in a `virtual NormalizeAfterLoad()` override (base no-op)
— clamps and null-coalescing, never version-gated migration.

- `TerrainDefinition.cs` — the root: name, flags, `GlobalTolerance`, and the ordered lists of
  `Modifiers`, `Analyses`, `Objects`, `Markers`, plus baked-output bookkeeping. `PreviewLineWeight`
  multiplies every previewed line width for this terrain; it is a display preference only, never reaches
  baked geometry, and is the one place preview and bake deliberately differ. `LayerTemplateName` picks the
  layer template this terrain routes through, so two terrains can be drawn on separate layers. The
  `Legacy*LayerPath` and `LegacyAnnotationStyleName` fields exist only for the schema 30 migration.
- `SourceReferenceSet.cs` — the universal input selector (object ids + layer paths); used by every
  definition that reads doc geometry. These say what to *read* and are unrelated to output routing, which
  is `LayerRole`.
- `LayerRole.cs` — the closed set of output destinations. `LayerTemplateDefinition` / `LayerTemplateEntry`
  bind roles to real layers and carry their appearance; `EmbeddedLayerTemplateState` is the document's own
  copy of the templates it uses.
- `CollageZoneDefinition.cs` — one zone: its boundaries and priority rule, its output (`LayerName` = a
  picked mesh layer, null mirrors the input layer under the terrain's Zones role; `MaterialName`;
  `SplitToSeparateMesh`) and its plan drawing (`DrawOutline`, `DrawHatch` and the hatch pattern, scale and
  rotation). The card rows are `Registry/ZoneParameterCatalog`. The terrain-level
  `TerrainDefinition.ShowZoneHatches` gates hatch building for every zone.
- `BuildUpDefinition.cs`, `BuildUpLayer.cs` — a named stack of layers under a zone's finished surface
  (thickness measured vertically, material, section hatch pattern and colour). Document state, not terrain
  state: the library is saved beside the terrains and zones reference one by `BuildUpId`.
- `EarthworkSurface.cs` — what Earthworks measures to under build-ups: `Formation` (default) or `Finished`.
- `BuildUpLayerPalette.cs` / `BuildUpBandHeights.cs` - a new layer's starting section colour, and the heights of a
  build-up drawn as a small to-scale column (thin layers kept visible).
- `ZoneColorPalette.cs` — the landscape colours a new zone takes as an override when its layer cannot colour
  it (no layer, or a black or near-black one, as new Rhino layers are). Fixed the zone meshes that drew black
  by default (ui-backlog H18).
- `AspectAnalysisDefinition.cs` — which way the ground faces. Its range is *not* a user choice even though
  the base class carries one: aspect is always the full compass, so `RangeLow`/`RangeHigh` are a full turn
  and the ramp card hides the bounds. Defaults to the cyclic `aspect-wheel` preset in `Constant` mode,
  which reads as eight sectors. `FlatSlopeThresholdDegrees` is a slope like every other in the model —
  stored in degrees, typed in whatever unit the user works in.
- `CurvatureAnalysisDefinition.cs` / `CurvatureDisplay.cs` — curvature and landform (backlog B17). One
  card, two colourings of one measurement: `Display` picks landform classes or a curvature value on the
  ramp, and `Measure` picks mean, profile or plan; both are `[NotBuildInput]`, so switching recolours
  without re-measuring. `FeatureSize` (labelled "Landform Size" on the card, because "feature" is a
  retired word) is the fit radius and `FlatnessTolerance` the height the ground may depart from flat
  across one landform size and still be Planar, both `[ModelLength]`; the colour range is promoted to an
  inverse length. Defaults: 5 m, 50 mm, `cool-warm`, auto range. The unreleased `PlanarRadius` it replaced
  is ignored on load (unknown JSON members are skipped), so such a card takes the default tolerance.
- `ReportTableAnnotationDefinition.cs` — the quantity summary drawn into the model. Which sections to
  include, the rules, spacing as multiples of the text height, and an insertion origin (unset places it
  beside the terrain). It carries its own slope `Unit` because that unit is part of the drawing; the CSV
  export follows the per-user `SlopeUnitPreference` instead. It measures nothing — every figure comes from
  the other stages, which is why its build runs last.
- `LegendAnnotationDefinition.cs` — the drawn key to the analysis colouring the terrain. No analysis
  picker (it keys whatever colours the terrain), no text height (it follows the annotation style), sizes
  as multiples of the text height, an insertion origin (unset places it beside the terrain, level with its
  foot). Never read by the build: it is drawn with the preview colouring.
- `CutFillAnalysisDefinition.cs` — the signed delta, as colour *and* optionally as drawn lines
  (`ShowDeltaContours` + `DeltaContourInterval`, `ShowBalanceLine`, each with an optional explicit colour
  that falls back to its role's layer). `DrawsDeltaOutput` is the one question the build and the
  fingerprint ask. The sibling `EarthworkAnalysisDefinition` owns the *volumes* off the same
  `ReferenceComparisonAnalysisDefinition` base; nothing should compute the delta twice.

## Definition hierarchies (JSON-polymorphic base → subtypes)

Object definitions persist fixed heading/scale, released-object exclusions (including watched-layer
matches), and live transform history. Placed/skipped counters are runtime feedback, excluded from
JSON/build fingerprints. The durable base itself is geometry user data, independent of definition
identity; see `Services/Objects`. Schema 33 retains legacy transform history for recovery.
- **`[NotBuildInput]`** marks a property no build reads: presentation (a card's `Label`, Retopo's
  `ShowField`) or a result the build writes back (the stair's `Computed*`). Stage fingerprints leave these
  out, so changing one re-runs nothing. Every new property is a build input unless it is marked;
  `StructuralEditCacheTests` fails on an unmarked `Computed*` property.
- **Modifiers** — polymorphism is registry-driven (`Services/Persistence/TerrainJsonTypeResolver` reads each
  descriptor's `Kind`), **not** `[JsonDerivedType]` attributes. `ModifierDefinition` →
  `GeometryInputModifierDefinition`
  (`TriangulateModifierDefinition`, `AddGeometryModifierDefinition`; carry `TinMesh/Points/Breaklines/
  Contours`; `TinMesh` preserves imported face topology and takes precedence over other sources),
  `GradePadModifierDefinition`, `GradePathModifierDefinition`, `GradeLineModifierDefinition`,
  `RemeshModifierDefinition`,
  `SimplifyModifierDefinition` (maximum-deviation, target-count, or retained-percentage surface
  reduction against the incoming stage),
  `SmoothModifierDefinition`, `MeshAreasModifierDefinition`, `MeshCollageModifierDefinition`,
  `RetainingWallModifierDefinition`, `InSituStairModifierDefinition`, `SculptModifierDefinition`,
  `ProjectToModifierDefinition`. Project To stores one mutually exclusive Rhino-mesh or MoleHill-terrain
  target plus nested boundary loops, Strength, and an inward Feather distance.
  `TriangulateModifierDefinition.ContourMode` persists the Auto / Constrained / Vertices-only choice;
  Auto switches dense contour sets to point samples while breaklines remain constrained. Triangulate alone
  owns the terrain-wide `OuterBoundaries`, `HideBoundaries`, `ShowBoundaries`, and `DataClipBoundaries`
  source sets; Add Geometry contributes no boundary state.
  Triangulate also stores a `DemSurface` source: a planar Rhino surface whose bitmap texture is a numeric
  GeoTIFF. Raster samples are mapped through the live surface at snapshot time, so moving the surface
  controls project placement without generating persistent point objects.
  Grade Path stores centerline sources, the constant width, a `UseVariableWidth` opt-in toggle, and —
  read only while that toggle is on — ordinary-Rhino width-edge sources plus an optional edge-matching
  distance; width-edge elevations are ignored. Turning the toggle off parks the edge references rather
  than clearing them, so the panel card of a plain path shows only Centerlines/Width, and re-enabling
  restores the previous edges. `EnumerateSourceSets` still yields the parked set so stale-object cleanup
  and layer renames keep tracking it.
  Grade Line stores design-line sources, a shared Fill/Cut slope pair, a `UseAsymmetricSides` opt-in
  toggle and — read only while that toggle is on — four per-side overrides (left/right cut and fill).
  Zero on an override means inherit, so the symmetric card is three rows. There is deliberately no
  per-side enable: a line at an authored elevation is a discontinuity, so both sides always resolve and
  the control is the slope each leaves at.
  Retaining Wall stores a `Mode` (`breaklines`, the default, or `grade`) alongside the same slope
  vocabulary, with the two sides named toe and top. The default is the legacy behaviour so a document
  written before grading existed carries no `mode` key and still reads back breaklines-only.
  Sculpt persists both its raw displacement tiles and a constraint source set; selected closed curves
  protect their interiors, while earlier Grade Path sources resolve to their configured road width.
  `DisplaceModifierDefinition` stores a `Source` (`noise` or `image`, `DisplaceSources`), Boundaries and
  Protect source sets, Feather, Hold Border, the shared Height / Rotation / Origin, the noise's size,
  octaves, roughness and seed, and the image's **path** (never its pixels), tile width and height, neutral
  value and wrap (`repeat` / `clamp` / `once`), and an optional `Mapping` rectangle reference that, when set,
  overrides the typed origin, tile size and rotation (kept for when it is cleared). `ShowMapping` is a build input on purpose: the mapping
  guide is emitted by the stage.
- **Analyses** — `AnalysisDefinition` → `Slope`, `Elevation`, `CutFill`, `Earthwork`,
  `WaterflowAnalysisDefinition`. Content that **evaluates** the terrain: the result is a measurement, a
  number or a colour on the mesh. Waterflow stores point sources and traces generated downhill curves on
  the final terrain — it emits geometry but is still an analysis, because a traced flow path is a computed
  finding, not a label. Slope/Elevation/CutFill carry `AutoColorRange`
  plus `RangeLow`/`RangeHigh`, `ColorMode` and `ColorInterval`; when auto-fit is on the stored bounds are
  ignored and Core's `AnalysisRange` fits the distribution instead. The colour-ramp members live here and
  nowhere else.
- **Annotations** — `AnnotationDefinition` → `Contour`, the `BlockAttributeAnnotationDefinition` label and
  callout types (Spot Heights and Spot Slope - both `SpotLabelAnnotationDefinition`, placed at points,
  along curves or on a grid (`SpotPlacement`), each placement keeping its own sources - and grade
  callouts), and the three
  `TerrainSectionAnnotationDefinitionBase` section types. Content that **describes** the terrain: the
  result is drawing. A peer family of `AnalysisDefinition`, not a subclass of it — see
  `docs/architecture.md` → "Analysis vs annotation". Only annotations carry `FollowsAnnotationStyle`.
  All section annotations persist optional
  comparison terrain ids, a `CutFillReference` source set (any mesh/surface treated as existing ground —
  preferred over the older reference terrain id), and hatch pattern/scale/rotation for the generated
  cut and fill fills; the owning terrain remains the implicit proposed profile. `CutColorArgb`,
  `FillColorArgb` and `CutFillOpacityPercent` are retained for document round-tripping only — cut/fill
  appearance comes from the `SectionsCutFillCut` / `SectionsCutFillFill` roles.
- **Objects** — `TerrainObjectDefinition` → `LowestPointObjectDefinition`,
  `SurfaceOrientedObjectDefinition`, `ScatterObjectDefinition` (+ `ScatterBlockEntry`,
  `ScatterPreviewMode`; reuses Core's `ScatterPattern`/`ScatterDensityMode`).
  Scatter's `KeepWholeBlocksInside` defaults off; native-block preview is opt-in and capped.
  Region scatters can select resolved terrain zones (`ZoneIds`) or boundary curves, exclude curves
  with clearance, and use boundary setback/feathering. Block entries retain `IsEnabled` independently
  of weight. `ScatterDensityUnit` is display-only; stored density remains per square model unit.
  Report Table's `IncludePlanting` includes completed scatter quantities in the annotation report.
- **Markers** — `MarkerDefinition` → `ElevationMarkerDefinition`, `SlopeMarkerDefinition`.

`ITerrainContentItem` (Id, Label, IsEnabled) is implemented by `AnalysisDefinition` and
`AnnotationDefinition`. It is an interface over identity, not a shared base: it exists purely so
scaffolding that does not care which family it is handling (the build stage runner, fingerprinting) can be
written once. Do not reach for it when the meaning of the content matters.

**To add a modifier/object/marker/analysis/annotation type:** create the subtype here (no `[JsonDerivedType]`
— JSON polymorphism for all five families is registry-driven via `Services/Persistence/TerrainJsonTypeResolver`), then
add the matching descriptor in `Registry/` (see `Registry/README.md`). The descriptor supplies the JSON
discriminator, factory, menu entry, and card chrome. Modifiers also get their build step + schema card from
the descriptor; objects/markers/analyses/annotations still have bespoke card bodies (and both analyses and
annotations keep their `TerrainBuildService.Analysis.cs` build stage).

**Unit scaling is declared on the property.** Every `double`/`double?` on a definition type carries
`[ModelLength]`, `[ModelArea]`, `[ModelVolume]`, `[InverseModelArea]`, `[InverseModelLength]` or
`[UnitFree(reason)]` (`ModelUnitAttributes.cs`); `Services/Persistence/TerrainUnitScaler` multiplies by reflection, and
`ModelUnitAttributeGuardTests` fails on an undeclared one. A concrete type may promote an inherited unit-free
property with `[ModelLengthMembers]` (Elevation and Cut/Fill promote the colour range), or with
`[InverseModelLengthMembers]` (Curvature: its colour range is a curvature in 1/model-unit, so it shrinks as
lengths grow; a summary owned by a curvature card scales its owner-dependent range the same way).
