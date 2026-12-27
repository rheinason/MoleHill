# MoleHill.Rhino/Services

The Rhino-side engine: builds terrain from the saved definition, manages document state, previews, and
bakes. Rhino API lives here; reusable math is in `MoleHill.Core`. See `docs/architecture.md`.

## Folder layout
Every file keeps `namespace MoleHill.Rhino.Services;` — the sub-folders are organisation only, so moving
a file between them is a pure rename. The test project links the folder as source (`Services\**\*.cs`,
minus the Rhino-UI/native files listed in its `Exclude`), so a new file is picked up automatically and a
file that needs Rhino's runtime must be added to that `Exclude` at its new path.

| Folder | Holds |
|---|---|
| `Build/` | `TerrainBuildService.*` shared-helper partials, `Stages/` (one static class per modifier build stage), build snapshots and fingerprints, stage keys, tolerance/heuristics, the runtime cache, case recorders/exporters and `LargeTinDiagnostic` |
| `Controller/` | `TerrainController.*` partials and the policies around it (debounce, superseded builds, interim publish, slow-build warning), undo snapshots, latency tracing, the Grasshopper bridge, reference-terrain resolution |
| `Display/` | The display conduit, presentation/render meshes, colours, preview view, runtime overlay, scatter block preview, analysis preview builder, drainage preview cache, the route-suggestion review overlay, the surface-image drape (`SurfaceImageService`: frames → one cached texture over the terrain, texture coordinates, display/render/bake materials) |
| `Output/` | Layer roles/templates/creation/routing, annotation styles, hatch patterns, generated-object model, block catalog and templates, `AnnotationBlockLibrary` (copy the built-in annotation block, field inspection and preview field resolution) and `AnnotationBlockEditor` (open a block in Rhino's block editor by name), per-terrain layer rename/cleanup, content visibility |
| `Annotation/` | Annotation, legend, report and section builders, section layout/profile comparison, zone analysis and gradient-compliance evaluation |
| `Persistence/` | Terrain JSON serializer, document store/identity/ownership, unit scaling, colour-ramp and field-code stores, the document's build-up library (`BuildUpLibrarySerializer`), and `TerrainTransfer` (a terrain definition as a `.mhterrain` file: layer paths only; also the shared re-id and terrain-link clearing Duplicate and Delete use) |
| `Objects/` | Object-owned transform-aware placement bases, geometry sampling/footprint fitting, and the temporary base-preview conduit |
| `Import/` | GeoTIFF and raster georeferencing, DEM sampling, LandXML, survey import geometry/placement/naming, project-base plane, document north, Displace's heightmap image loader (`HeightmapImageLoader`: System.Drawing to 8-bit luminance, file stamp, small decode cache), the surface-image decoder (`RasterImageDecoder`: windowed, box-filtered RGBA from streamed TIFF strips/tiles or System.Drawing) |
| `CurveReview/` | The curve-review conduit, form, rules, labeller and analysis |
| `LiveDrag/` | Terrain that follows a source object while Rhino drags it: the pose, the frame, its colours/contours/zones, and one session per terrain (`TerrainController.LiveDrag.cs` drives them; see architecture → Dragging source geometry) |
| `Sculpt/` | The sculpt session controller and its field codec, mask builder, live contours, normal patcher, colouriser and zone follower |
| `Commands/` | `*CommandService` / `*CommandAlgorithms` backing the `mh*` commands, the shared slope option, route-suggestion options/readout, script runner, option cache, toolbar installer |
| (root) | Shared utilities: `RhinoSourceResolver`, `TerrainMeshProjection`, `ModelUnits`, `ModelUnitGuard`, `SlopeUnitPreference`, `ReferenceEqualityComparer`, `ResolvedSourceObject`, `TerrainRegionState` |

`GeometryCommandService.ControlPointSlope.cs` owns `mhSlopeControlPoints` selection, reference/slope
picks, Ctrl+Shift segment selection and its temporary overlay. Its partial shares the slope/unit options with the other geometry
commands. `ControlPointSlopeEdit` builds detached preview curves and handles selected control points,
rational weights, seam coupling and connected polycurve section edits; the same curves are used for acceptance. The interactive partial
is excluded from the linked-source test project; the geometry builder has native regression tests.

`MergeControlPointsCommandService` implements `mhMergeControlPoints` with direct ordered grip picks,
preselection, method/distance options and a detached preview. `MoleHill.Core.Processing.PointMerge`
calculates the ordered XYZ targets; `ControlPointSlopeEdit.TryReplaceLocations` is the shared curve
builder for merge and slope, preserving weights, knots and coupled seams. Invalid candidates stay
out of the document; all accepted replacements form one command Undo, with rollback on failure.

## Build pipeline
- Isotropic Remesh embeds the card's own constraints before refinement; insertion failure skips remeshing.
- `TerrainPresentationMesh` provides a shading copy, split along wall seams and designed creases, for preview, RDK rendering and bake while
  leaving computational topology welded. Wall classification uses `abs(normal.Z) <= cos(70°)`.
  Hard constraints crease where they fold 10° or more; contours and undesigned folds stay smooth.
  Weak-key caching retains one copy per source; sculpt's `InvalidatePreviewBounds` invalidates stale copies.
  Seams are split on flat arrays by Core's `ShadingSeamSplitter`; `UnweldEdge` is the fallback.
- `RhinoGeometryConversions.BuildMesh` writes vertex (float and double) and face arrays through
  `MeshUnsafeLock` — the plug-in's only `unsafe` code — rather than one native call per element.
- `TerrainSlowBuildWarningPolicy` decides whether to ask before a rebuild: a measured duration decides,
  and only an unmeasured terrain of 1,000,000+ faces with an expensive card is warned on size.
- `TerrainCardResultSignature` fingerprints the build results the panel's cards show. A finished build
  whose fingerprint matches the last applied one raises `StatusChanged` (status line only) instead of
  `StateChanged` (full panel refresh). Anything new a card reads from a build belongs in it.
- `TerrainBuildService.cs` + `TerrainBuildService.*.cs` partials - the staged build orchestrator and the
  helpers every stage shares. The partials are the shared surface (`.Tin`, `.MeshConstraints`, `.Grading`,
  `.GradingWindows`, `.Boundaries`, `.Cache`, `.Fingerprints`, `.Types`) plus the non-modifier content
  stages (`.Zones`, `.Analysis`, `.Objects`, `.Scatter`, `.Report`, `.Waterflow`, `.GradientCompliance`,
  `.Curvature`). `.Curvature` measures the curvature field and stores the landform class shares; the preview
  re-measures through `Display/DrainagePreviewCache` under a `CurvaturePreviewKey`, so a display, measure or
  colour edit only recolours.
- `Stages/` - one `internal static class XxxStage` per modifier, each with a `Run(ModifierBuildContext)`
  that its descriptor's `RunBuildStage` calls, plus the helpers only that modifier uses: `SculptStage`
  (replays the sculpt displacement field as displacement-only), `ProjectToStage` (Z-only conform to one
  mesh or terrain, with nested boundary feathering), `SimplifyStage` (certified deviation/count/percentage
  2.5D reduction with persistent constraint-edge preservation), `TriangulateStage`, `AddGeometryStage`,
  `RemeshStage`, `RetopoStage`, `SmoothStage`, `GradePadStage`, `GradePathStage`, `GradeLineStage`,
  `InSituStairStage`, `RetainingWallStage` (+ `.Grading`), `DisplaceStage` (noise or image Z offsets through
  `Core/Displacement/TerrainDisplacer`, holding every persisted hard line; fingerprints the image file's stamp;
  emits the image mapping as a Guide overlay and its sampling readout as a `ModifierStageReport` on its own
  stage cache entry). A stage reaches shared helpers only through
  `TerrainBuildService.X`, so a stage's dependencies read off its file: `ExecuteCachedMeshStage`,
  `ComputeModifierStageFingerprint`, `GetToleranceProfile`, `WarnMissingMesh`, `DescribeModifierMeshResult`
  on the cache/fingerprint side; `CombineConstraints`, `CreateConstraintPolylines`, `RebuildMeshWithConstraints`,
  `FinalizeGradingMesh`, `UpstreamBreaklines`, `TryBuildValidatedTinMesh` and the patch-summary helpers on the
  geometry side. A helper used by exactly one stage lives in that stage's class; the moment a second stage
  needs it, raise it to `internal static` on `TerrainBuildService` (never copy it). Most stages are fingerprint-cached
  (`StageCacheEntry`); analysis, zones, markers, object placements, and scatter run only in
  `TerrainBuildMode.Final`. Analysis entries are per analysis id, so changing one card does not
  invalidate unrelated summaries/outputs; a fully cached analysis pass skips mesh extraction,
  elevation scanning, and area computation.
- Cache-hit timings carry a structured cache-hit flag. Cached cold timing reports are filtered on
  restore, and normalized cached meshes are duplicated without a redundant normalization pass.
- Long-running builds emit live phase, elapsed-time, and managed-memory updates through the controller's
  idle loop into the panel Status card. Rhino command history receives only concise started/finished,
  cancelled, or failed lines; detailed progress, diagnostics, and timings remain in Status.
- Triangulate flattens each source curve once and reuses the packed stations for constraints and TIN
  input. Its Contour Mode is `Auto` / `Exact` / `Vertices` (saved as `auto` / `constrained` / `vertices`); Auto treats contour sets at or
  above 250,000 source vertices as unconstrained samples while breaklines stay exact. Data Clip filters
  raw inputs exactly; Outer/Hide/Show are cached conforming trims after the modifier stack and before all
  surface-derived output. The same roles trim the captured base mesh for comparative analyses.
  This matches the fast exploded-vertices Grasshopper path for multi-million-point contour datasets.
  The panel requests vertices/faces only from Core, skips unused edge-topology and large incremental-edit
  indexes, and uses a known-valid TIN finalizer rather than rescanning the Rhino mesh for duplicate,
  unused, or degenerate data. Mesh fingerprints stream the cached flat arrays in bulk.
- `LargeTinDiagnostic.cs` backs `mhBenchmarkLargeTin`, a background, deterministic 247k-point benchmark
  that times the shared TIN engine separately from Rhino conversion, normalization, fingerprints, and
  mesh-cache duplication without requiring a user model. Each phase reports managed heap, total
  allocation, process-private bytes, and working-set deltas so Rhino/native clone costs remain visible.
- Reference-comparison analyses (Cut / Fill and Earthwork) share one centroid-delta pass per
  reference/boundary fingerprint. The common 2.5D reference lookup uses Core `MeshHeightProjector`;
  Rhino mesh-line projection is kept only for overlapping/near-vertical reference regions and records a
  diagnostic when used.
- Large final Grade Path stages with persistent hard constraints ask Core to try split-keep before the
  explicit carve/weld tier; smaller and unconstrained paths remain explicit-first.
- Grade Line runs the Core path cascade at width zero (`Stages/GradeLineStage.cs`). It registers
  a grading-topology stage key and invalidates overlapping downstream grading stages exactly as Grade
  Path does, and persists its single output polyline as a hard constraint — which is what lets stacked
  Grade Lines on offset feature lines compose into a compound cross-section.
- Retaining Wall grades the incoming mesh first in `Grade terrain` mode, battering away from each rail,
  one side per rail, using the same Core cascade via the shared `RetainingWallGradePlanner`. The batter
  ignores upstream preserved-elevation curves so contours cannot stop it before daylight; those curves
  remain intact for the later remesh. It then inserts accepted toe/top rails into the graded mesh,
  splitting only crossed faces and preserving untouched topology. A full constrained rebuild is reserved for cases
  where local topology insertion cannot produce an accepted mesh. If grading fails, the accepted
  breaklines are kept and the failure is reported.
- Isotropic Remesh with Edge Length 0 derives its target from plan area per input face instead of the
  median edge. This preserves approximate global face density on terrains mixing dense feature sampling
  with sparse outer faces; disjoint split/collapse thresholds and split-before-collapse settle auto mode
  in three rounds without the former operator churn.
- Simplify maps every effective persistent hard/elevation constraint onto the actual incoming mesh
  edges, rejects stale or conflicting constraint geometry, protects the complete boundary, and calls
  Core's deterministic reducer. Candidate acceptance is based on a full triangle-overlay surface check;
  failure retains the incoming mesh. Its algorithm-version and effective-constraint fingerprints make
  cache invalidation explicit, and cached diagnostics retain the measured counts/error/reason.
- Retaining-wall warnings carry local failure points/focus segments from the shared planner. The
  viewport shows action-oriented labels such as `Ends do not match`, `Rail doubles back`, and
  `Missing matching rail`; the whole input rail is retained only as subdued context.
- Open rails that fail crossing/station validation get one bounded cleanup candidate using the smaller
  of a tenth of Detail Size and a twentieth of wall width (never below wall tolerance). Successful
  cleanup is informational; authored geometry that already passes is unchanged. Centerline crossings
  are finite-segment tests and distinguish vertically separated plan crossings from likely physical
  overlap.
- `TerrainBuildSnapshot.cs` / `TerrainBuildSnapshotBuilder.cs` / `TerrainBuildSnapshotResolver.cs` -
  resolve doc geometry (points/curves/blocks/layers) into the immutable build snapshot the service reads.
  Another terrain selected by Project To is captured for preview as well as final builds, fingerprinted,
  and registered as a live-rebuild dependency; target cycles are rejected by the panel and guarded by
  dependent scheduling.
- Layer-backed source sets use Rhino's native `FindByLayer` lookup, then re-resolve every result by ID through
  the active object table before accepting normal, locked, or hidden geometry. This rejects stale wrappers and
  transform predecessors that Rhino's layer lookup can retain. Terrain sources are restricted to ModelSpace;
  PageSpace objects on the same layer are excluded. Instance-definition, reference,
  grip, light, and phantom objects remain excluded.
- `TerrainBuildResult.cs` - outputs (meshes, generated-object lists, diagnostics, runtime overlays, timings).
- Zone stages also emit runtime-only `ZoneAnalysisSummary` values for resolved plan/surface area,
  elevation, slope, mesh counts, and reference-based cut/fill; these are carried through the display
  state and zone-stage cache but are not persisted as zone settings.
- Smooth Breaklines can select curves already used by earlier Grade Path modifiers; the Smooth stage
  expands those selected centerlines into local road center/left/right breaklines without persisting
  them as global hard constraints.
- `SculptConstraintMaskBuilder.cs` resolves Sculpt constraint sources into the Core mask. Ordinary
  closed/open curves become protected areas/breaklines; selected sources belonging to enabled earlier
  Grade Paths expand to the path's configured design width.

## 2D drawing output

Rhino owns styling and sheets. These services exist only to make generated output something Rhino's
layer table, dimension styles, and layouts can act on. See `docs/architecture.md`.

- `AnnotationStyleService.cs` - the boundary to Rhino's dimension-style table. Resolves the terrain's
  named style on the document thread into an `AnnotationStyleSnapshot` on the build snapshot (the
  background build has no document access), creating it if absent so preview and bake match from the first
  build. Generated text binds to the style instead of carrying a hardcoded height; marker block instances
  scale from the style's effective text height (`TextHeight * DimensionScale`). `ListStyleNames` feeds the
  Annotations tab's style picker; `LayerRoleService.ResolveAnnotationStyleName`/`SetAnnotationStyle` read
  and write the Annotation role's style on the document's template copy.
- `GeneratedSectionFill.cs` - the section style a baked closed solid carries, so Rhino fills it where cut.
- `HatchPatternService.cs` - the same boundary for hatch patterns, whose indices are document-scoped.
  Creates Rhino's built-in patterns on demand, reuses a user-authored pattern of the same name untouched,
  and degrades an unresolvable pattern to Solid so a fill never silently disappears.
- `LayerRoleResolver.cs` - `LayerAppearance` and `LayerRoleTable`: one layer template flattened to
  role -> (path, appearance). Built on the document thread and carried on `TerrainBuildSnapshot`, since
  the background build has no document access. `Path` is non-null for every role by construction.
- `SlopeUnitPreference.cs` - which unit slope *inputs* are shown and typed in (percent / promille /
  ratio / degrees), shared by the panel cards and every slope-taking command. A per-user display
  preference: persisted through provider/writer delegates the plug-in points at its own settings, so the
  Registry and Services sources still compile in the test project with no live plug-in, and changing it
  never touches a document. Distinct from the per-item `Unit` on slope analyses and annotations, which is
  part of the drawing. Parsing and formatting themselves live in `MoleHill.Core.Analysis.SlopeInput`.
- `LayerRoleService.cs` - resolves and caches the table a terrain uses, seeds a document with its own
  embedded copy of the template, and reports (never merges) divergence from the machine-local one.
- `LayerCreationService.cs` - the only place layers are created. Seeds appearance at creation and leaves
  existing layers alone, so Layers-panel edits and per-detail overrides survive rebuilds. Styles the leaf
  only; an intermediate layer is seeded from its own entry, not a descendant's.
- `LayerTemplateDocumentStore.cs` - the document's copy of the templates it uses, so a .3dm renders the
  same wherever it is opened.
- `LayerRoutingMigration.cs` - carries a pre-schema-30 document's customised output layers into a
  template of its own rather than retargeting anything.
- `GeneratedRhinoObject.AppearanceSource` decides whether colour/plot weight are stamped on the object or
  left ByLayer, and comes from the role descriptor rather than being set per producer. Drawing output is
  `Layer`; output whose colour is data stays `Object`.

## State, preview, bake

Plant/Orient modify source objects and stay live through Bake. `TerrainController.Objects.cs` owns
base inspection/correction and explicit Release; released objects remain excluded from watched layers.
`ObjectPlacementReference` persists the known base independently of card
identity, tracks external transforms and reconciles history before snapshots. Solver results carry
the expected source revision; failed fits/conflicts leave geometry/history intact. See architecture
→ Plant and Orient for the frame/transform contract.
- `ModelUnitGuard.cs`, shared `ModelUnitContext.cs`, and `TerrainUnitScaler.cs` define the host unit
  contract. Unitless documents remain readable but dimensional actions/builds are blocked. Rhino's
  scale-with-units event rescales every persisted physical value (including sculpt payloads and inverse-
  area scatter density), clears caches, saves, and schedules live rebuilds; dimensionless settings do not
  change. `TerrainBuildSnapshot` carries the resolved context to every stage.
- `TerrainController.cs` + `TerrainController.*.cs` partials - owns document state (JSON in the .3dm)
  and the terrain command surface; split by concern: `.Terrains` (create/duplicate/delete/convert),
  `.Edits` (modifier/analysis/annotation/object stacks and `MutateTerrain`), `.Undo`, `.Document`
  (load/save/recovery), `.Selection`, `.Build` (scheduling + background-build lifecycle),
  `.RebuildState` (requests, cancellation, worker retirement), `.Dependencies` (runtime caches, build
  snapshot, dependent terrains), `.Output` (output sync + bake + untrack + attributes + owned-object
  lifecycle), `.Events` (Rhino doc events, idle, source sync), `.Display` (display state, placement
  sync, visibility/lock, materials), `.Contours` (contour fast paths), `.Diagnostics`, `.Sculpt`,
  `.Grasshopper`, `.Interop` and `.ReferenceStatus` (whether a terrain compared against can be, and the
  card's rebuild-then-rebuild-me link; the pure decision is `ReferenceTerrainStatus.cs`). The root file keeps only shared fields, lifecycle and the read API; a
  new concern is a new partial. User-authored changes use Rhino's
  native Undo/Redo stack: the controller stores serialized before-state snapshots, joins an existing
  command record when one is active, and coalesces live panel gestures into one record. Undo restoration
  cancels stale work, clears caches, persists the restored JSON, and schedules fresh live builds.
- `PlacementUndoChain.cs` - pure mirror of Rhino's undo stack that pairs each live Plant/Orient placement
  record with the record that caused it; `TerrainController.Undo` feeds it `Command.UndoRedo` and runs
  the paired `_Undo`/`_Redo` at idle, so one Undo/Redo steps over an edit and its placement. Never write
  user geometry outside an undo record from a build callback: a closed earlier record then resurrects
  the original beside the edited copy. See architecture → Plant and Orient → Native Undo/Redo.
- `TerrainBuildActivity.cs` - what the selected terrain's build is doing now (`GetBuildActivity`), for
  the collapsed Status header's "Building · Remesh (3 of 9) · 12 s". The build reports one numbered step
  per enabled modifier and per output family (`TerrainBuildProgress.ForStep`); the panel ticks the clock
  on a timer because progress only arrives at stage boundaries.
- `TerrainController.Grasshopper.cs`, `TerrainGrasshopperBridge.cs`, `TerrainReferenceResolver.cs`,
  `TerrainDocumentIdentity.cs`, and `TerrainSnapshotFingerprint.cs` - expose completed terrain
  snapshots through the separately shipped `MoleHill.Interop` contract. A document identity is saved
  in Rhino document strings; a SHA-256 content fingerprint covers final mesh, constraint kinds,
  zone sources/semantics, units, and project coordinates. The bridge rejects ambiguous terrain names
  and reports current/rebuilding/failed source status.
- `TerrainUndoSnapshot.cs` - the private-state payload carried by Rhino custom undo events. Its state
  equality ignores the action label so no-op edits do not create history entries, while the label follows
  the snapshot through Undo and Redo.
- `TerrainJsonTypeResolver.cs` - registry-driven `ModifierDefinition` JSON polymorphism (replaces the
  hand-maintained `[JsonDerivedType]` list); wired into `TerrainSerializer.SharedOptions`.
- `TerrainDisplayConduit.cs` / `TerrainDisplayState.cs` - transient viewport preview of generated
  objects and runtime overlays (no doc objects until bake). Overlay drawing has per-terrain budgets and
  severity ordering. `TerrainDisplayState.RenderHash` is the change stamp the render mesh provider
  hands the RDK cache. Surfaces draw in `PostDrawObjects` (every pass); curves, text and dots draw once
  per frame in `DrawForeground` (curves depth-tested, labels and dots on top), because shadowed Shaded modes run ~10 passes
  and re-submitting thousands of labels per pass cost ~160 ms a frame. Layouts: nothing draws in a
  page's own space (it would land at model coordinates on the sheet), and a detail's passes are told from
  shadow-map passes by `DetailProjectionMatch`, because a detail cropped by the window edge is drawn with
  its projection scaled and offset onto the page, which an exact matrix comparison read as a shadow pass
  (flat gray terrain). `TerrainDisplayColors` caches
  layer colours per document (cleared on layer-table events) for the same reason.
- `DocumentTextDotOverlay.cs` - redraws the document's own text dots, in display order, after the
  preview's labels. Rhino draws a dot without depth before any conduit's `PostDrawObjects`, so the
  preview mesh painted over every dot on the terrain (BringToFront cannot help: display order only orders
  Rhino's pass). Drawing the mesh in `PreDrawObjects` instead fixes the dots but shades it darker, because
  the viewport's lights are not set up yet — both measured live.
- `ScatterBlockPreview.cs` - per-definition cache the conduit draws scatter's "Real (capped)" preview
  from: members meshed once and joined per colour, drawn under a model transform. Never use
  `DrawInstanceDefinition` for scatter — per instance it is slow and leaks display memory until the
  GPU driver kills Rhino.
- `TerrainController.ScatterPreview.cs` - optional capped native reference block preview for external
  asset renderers; keeps definition metadata and Enscape instance user strings, excludes previews from
  3dm, and purges them on hide, mode change or cache removal. Scatter bake batches layer/definition
  and attribute preparation per card/block; attribute-bearing blocks keep key repair.
- `ScatterBuildSummary.cs` - immutable completed Scatter quantities and exclusive rejection counts,
  retained by build/display/stage caches and read by the panel and report builder. Planting report
  tables use placed counts, independent of preview limits. Per-card Bake scopes tracked replacement
  through each baked instance's scatter-definition tag.
- `TerrainRenderMeshProvider.cs` - publishes terrain preview geometry (terrain mesh, zone/auxiliary
  meshes, renderable marker blocks, scatter instances) to render engines via the RDK custom render mesh system, without creating
  document objects. Advertises each `TerrainDefinition.TerrainId` as a non-object id. Must stay
  `public` with a public parameterless constructor so `RenderMeshProvider.RegisterProviders` (called
  from `MoleHillRhinoPlugin.OnLoad`) discovers it. **Support is opt-in per renderer:** verified against
  Rhino's `ChangeQueue` pipeline (Raytraced/Cycles); V-Ray historically yes; Enscape has no known
  support, so Scatter's native-block preview or Bake supplies document instances there. Rhino render materials are retained from explicit
  assignments, layers, and block members where available. Ignores scatter `PreviewCap`/`PreviewMode`
  (viewport budgets, not render budgets), except native-block mode which it skips to avoid duplicate
  proxies, and skips text/dots/curves, which have no render mesh. Recursively expands nested block
  transforms with a depth/cycle guard, inherits parent materials and joins meshes by material once
  per definition per request; a nested canopy must not disappear from the render path.
- `TerrainDisplayColors.cs` - shared colour/transparency resolution for generated output. Used by both
  the conduit (`DisplayMaterial`) and the render mesh provider (`RenderMaterial`) so a render matches
  the viewport preview.
- `RuntimeOverlay.cs` - explicit non-bakeable marker/dot/text/polyline/mesh contracts for reusable
  Diagnostic and Guide channels. Owners are terrain/modifier/analysis/object/tool ids; palette, cloning,
  stable issue metadata, and bounds live here.
- `TerrainRuntimeCache.cs` - per-terrain runtime cache (stage entries, TinEngine, display state, cloner).
  `TerrainRuntimeCacheCloner.CloneAnalysis` copies a summary member by member, and every field has to be
  listed: one left out reads back as zero on every build the stage cache serves, which is
  indistinguishable from an analysis that measured nothing. `TerrainRuntimeCacheClonerTests` fails when a
  property is added to `TerrainAnalysisSummary` and not here.
  Worker caches shallow-copy stage mesh outputs; the controller defers disposal of displaced main-cache
  meshes until retired worker tasks have drained. Grade Pad topology entries retain reusable flat
  geometry, while Grade Path entries retain summary metadata and patch bounds without duplicating full
  vertex/face arrays. The controller also inspects the cached incoming stage for Smooth/Sculpt
  mesh-regularity warnings when no earlier Remesh is enabled, and reads a modifier's
  `ModifierStageReport` off its stage cache entry (`GetModifierStageReport`) for the card. Per-owner diagnostic visibility is
  session-only on the main cache, intentionally excluded from worker copies and build-cache merges.
- Grade Pad persists its actual graded `OutputPolylines` as hard constraints. Its temporary pad,
  shoulder, and stitch-apron topology loops are never republished as elevation constraints because
  their placeholder Z values and final connectivity do not describe the completed graded mesh.
- `GeneratedRhinoObject.cs` - a previewable/bakeable output (geometry or block instance). Brep outputs
  cache explicit meshes built with the document's render settings so conduit tessellation stays stable
  across frames and closely matches the baked object.
- Contour curves and labels use their configured output layer, with blank values resolved to the selected
  terrain's Annotation layer before preview/sync/bake. Waterflow from Points follows the final mesh's
  per-face downhill gradients and emits one previewable/bakeable terrain-conforming curve per valid
  point source.
- Section Cut, Cross-Sections, and Section Along Curve snapshot selected terrains' completed final
  meshes and lay their profiles into the same section cell. Existing ground for cut/fill comes from the
  analysis's `CutFillReference` source set — any Rhino mesh or surface, cut by the same
  `SectionCutGeometry` that cut the terrain so both profiles share one station parametrization — or,
  failing that, from a selected comparison terrain. `SectionProfileComparison` (an adapter over Core's `SectionProfileComparer`) splits proposed versus
  reference profiles at crossings and gaps, normalizing every edge to low-station-first because the
  slicer can return a run in descending station order. Generated cut/fill hatches preview and bake under
  `Sections::CutFill::Cut` and `Sections::CutFill::Fill` sublayers — paths that match the office layer
  template, so the fills inherit its colours and print widths — while dependent terrains rebuild on
  reference changes.
- The layer command surface creates the selected terrain's configured Terrain, Auxiliary, and Annotation
  output layers directly; it does not depend on highlighted source layers.
- `SculptSessionController.cs` - the interactive sculpt session: GetPoint loop (drag = stroke,
  Enter/Esc = done), brush dabs onto a working mesh via `Core/Sculpting/SculptBrushEngine`, incremental
  normal patching, shared constraint masking, per-stroke field commit + stroke undo stack, and
  F/Shift+F adjust modes. DynTopo is
  disabled and hidden for now. `TerrainController.Sculpt.cs` holds the display lock (working mesh keeps
  `PreviewTerrainMesh` authority across background build applies; builds defer while a stroke is being painted).
  The cursor is cast with `Core/Sculpting/SculptRayCaster`, never `Intersection.MeshLine` (Rhino rebuilds
  that search tree after every dab: 702 ms per mouse move on 540k faces).
- `SculptDisplayTiles.cs` - the working mesh cut into ~32k-face meshes for the conduit, so a dab re-uploads
  only the tiles it touched. Contour draw buffers are kept per tile too.
- `SculptNormalPatcher.cs` - per-dab normal repair from flat arrays (vertex→face CSR built once).
- `SculptZoneFollower.cs` - keeps zone meshes on the sculpted terrain live: working copies bound once per
  session (each vertex located on its terrain face), re-interpolated per dab, re-keyed to the rebuilt
  zones after each stroke. Copies, because the displayed zones are also the zone stage's cache.
- `SculptLiveContours.cs` - contour lines traced live from the session's arrays
  (`Core/Analysis/IncrementalContourTracer`, faces a dab touched only); drawn in place of the
  annotation's built curves during a session. Labels stay built ones and move at the rebuild.
- `SculptAnalysisColorizer.cs` - live slope/elevation/cut-fill coloring of the sculpt working mesh: per-dab
  vertex recolor from the freshly patched normals / Z / reference projection, with the range pinned
  until an edit changes the colouring (`SculptColoring.cs` holds that signature). Aspect deliberately has
  none: its colours are per-face directions and a stroke changes the direction of every face it touches, so
  there is nothing to pin. An active aspect card means the sculpt stage draws in the terrain's own colour, exactly as it does with no analysis at all.
- `DocumentNorth.cs` - the document's north, in one place: `doc.Lights.Sun.North`, the angle
  `mhSetSunNorth` writes, as an azimuth CCW from +X. The aspect analysis reads it through here from both
  the preview path (which holds a `RhinoDoc`) and the build path (via `TerrainBuildSnapshot.
  NorthAzimuthDegrees`, captured on the document thread), so an aspect map cannot disagree with the sun.
  North is not on the definition, so `ComputeAnalysisFingerprint` adds it explicitly for an aspect
  analysis - otherwise rotating north leaves cached bearings on screen. Because changing north edits no
  terrain, `mhSetSunNorth` itself rebuilds the terrains `TerrainsToRefreshAfterChange` names (live-updating,
  with an enabled aspect analysis) when the angle actually changes.
- Reference comparison caches separate current-mesh statistics from reference projection contexts.
  Multiple zone pieces therefore share the expensive reference index while retaining independent
  cut/fill volumes and per-call projection diagnostics.
- `SculptFieldCodec.cs` - persisted `SculptTile` list (base64) ⇄ runtime `SculptDisplacementField`.

## Quantity reporting
- `TerrainReportBuilder.cs` - assembles the last build's summaries into a `Core.Reporting.ReportDocument`,
  in model units, with the slope unit the caller asks for. The single place a figure is rounded and
  labelled, so the CSV export and the drawn table cannot disagree. A quantity nothing measured is blank,
  never zero: in a quantity report a zero is a claim. The Landforms section lists every class per
  measured Curvature card (area and share), and nothing for a card that measured nothing.
- `TerrainReportTableBuilder.cs` - lays that document out as text and rules on the `ReportTable` role.
  Column widths are estimated from the longest cell (`CharacterWidthRatio`) because measuring glyphs needs
  a font and a device, and the build has no document thread; everything is sized in multiples of the text
  height so the table rescales with the annotation style.
- `TerrainLegendBuilder.cs` - the Legend annotation: resolves what the terrain is coloured by into a
  `Core.Analysis.AnalysisLegend` (or a reason there is nothing to key) and lays it out as vertex-coloured
  swatch meshes, outlines and text on the `Legend` role. Run from `TerrainController.RefreshLegends` with
  the preview colouring, never by the build, so a ramp edit redraws it without a rebuild.
- `TerrainBuildService.Report.cs` - the stage that drives them, after scatter and uncached. See
  `docs/architecture.md` → "Rhino: quantity reporting" for why it cannot run with the other annotations.
- `DocumentCommandService.RunExportTerrainReport` - `mhExportTerrainReport`, the CSV writer, UTF-8 with a
  BOM so Excel reads `m²` rather than mojibake.

## Layer templates
- `LayerTemplateStore.cs` - the machine-local templates (`%APPDATA%\MoleHill\layer-templates.json`), the
  office standard new documents are seeded from. Generates the shipped template from `LayerRoleRegistry`
  rather than restating it, and upgrades a pre-role file by recovering its bindings from the layer paths
  it already has.
- `TerrainLayerNaming.cs` (Model/) - the `{terrain}` token and everything that reasons about a terrain's
  root layer: resolve, sanitise, `SameRoot`, `IsUnderRoot`, `Rebase`, `NextFreeName`. Pure string logic.
- `TerrainLayerRenamer.cs` - rename moves a terrain's layers: `Plan` diffs the role table under the old and
  new names, `FindCollision` refuses a taken destination, `Apply` renames in place, `RewriteSources`
  re-points owned source layers. Runs inside the rename's undo transaction (`ApplyTerrainRename`).
- `TerrainOwnership.cs` - which source layers a terrain owns (under its root, not a role layer) and the
  remap applied to a duplicate's sources. `TerrainController.Duplicate.cs` copies owned layers/objects.
- `ZoneMaterialBakePlan.cs` - at bake, which zone layers carry their zone's material instead of each mesh:
  one material per layer, and only a terrain zone layer nothing renders by yet is given one; a picked
  layer is used only when it already has the material. Applied by `PlanZoneLayerMaterials`.
- `TerrainLayerCleanup.cs` - on delete, removes the terrain's layers that hold no objects and no live children.
- `LayerTemplateCommandService.cs` - `mhApplyLayerTemplate` and the panel's Apply: creates missing layers and
  puts the template's appearance back on existing ones, as one undo step.

## Survey field codes
- `FieldCodeTableStore.cs` - the machine-local field code table
  (`%APPDATA%\MoleHill\field-codes.json`), read by the survey importer. **No document-embedded twin,
  unlike `LayerTemplateStore`:** a layer template needs one because a document must keep *drawing*
  consistently for the next person, whereas a code table is consumed once at import and leaves ordinary
  curves behind, so the document has nothing left to remember. Sharing is Import/Export instead. An
  unreadable file (corrupt, locked, or from a newer build) falls back to the shipped defaults **in memory
  only** with a warning - it is never overwritten on load, and `Save` backs up a file it could not fully
  read before replacing it. A rule whose role name this build does not know is skipped, not the whole
  table. `Normalize` uppercases and de-duplicates codes at read time, because two rules for one code
  would otherwise make the winner depend on invisible list order; the editor refuses to save duplicates
  (`FindDuplicateCodes`) rather than let Normalize drop the row just edited.
- `SurveyImportCommandService.cs` - `mhImportSurveyPoints` and `mhEditFieldCodes`. The import creates
  ordinary curves and points on a layer tree named after the file (`SurveyLayerNaming.cs`; replace-or-add on
  re-import) and **never touches a `TerrainDefinition`** or a layer template - the user
  assigns those layers through the normal source editor, which is what makes a revised survey a
  re-import rather than a reassignment. One undo record, with full rollback: a half-imported survey
  is worse than none, because the user cannot tell which half is missing. The summary names the
  unmatched codes, since that is the list they act on. Typed layer paths are validated
  (`IsUsableLayerPath`, also used by the editor); an unusable one falls back to the role's layer with a
  note, never to Rhino's current layer, which is what `LayerCreationService` returns for a rejected path.
- `SurveyPlacement.cs` - where an incoming survey lands. Routes through
  `DocumentCommandService.ResolveProjectBase` rather than straight to `TryGetTransform`, because that
  call is what migrates a legacy `FOTM`/`Georef` CPlane - skipping it imports such a document silently
  offset by the whole site translation. With no base saved and coordinates over 100 km from the
  origin it asks rather than assuming, offering a project base at the survey's own centre. An existing base is applied only when the survey
  is itself far from the origin: a local-grid survey is left where the file put it, and the summary says
  so. A base created here is removed again if the import fails, and joins the import's undo. Vertical
  datum is deliberately *not* here: it is an offset on the read, because a datum belongs to the
  delivery rather than the site.
- `SurveyGeometryBuilder.cs` - figures to curves. A flagged point becomes a three-point arc through
  its neighbours; a flag that cannot resolve falls back to a straight segment, since a curve drawn
  straighter than intended is a drafting matter and a failed import is a lost survey.

## Other
- `TerrainContentVisibility.cs` - the single rule for whether analysis- or annotation-owned output is
  shown; the analysis preview and the baked-object display both call it so they cannot disagree.
- `GeometryCommandService.cs`, `TerrainInputCommandService.cs`, `TerrainInputCommandAlgorithms.cs`,
  `BlockCommandService.cs`, `RhinoSourceResolver.cs`,
  command/geometry helpers (`RhinoGeometryConversions` now lives in `MoleHill.Shared`). Terrain input commands are intentionally
  document-scoped and selected-only: validation edits selected points/curves, intersection splitting
  edits selected curves, draping samples a selected mesh/surface, and wall creation generates two
  ordinary open polylines. Validation replaces surviving objects in place so their ids and attributes
  remain intact; near-endpoint joins are restricted to curves on the same layer and retain the first
  curve's id/settings while deleting only the consumed curve objects.
  `GeometryCommandAlgorithms.TryGetOffsetFeaturePolyline` is the single plan-offset + vertical-delta
  primitive, shared by `mhOffsetFeature` and `mhCreateWall`'s parallel rail;
  `TryResolveVerticalDelta` turns the command's `Vertical` mode (elevation / percent / degrees /
  1:n ratio) into that delta over the offset distance.
  `TryCreateCurveSectionEdit` is `mhSlopeCurveSection`. Re-grading part of a curve has to move one of
  the picked ends, and the moved end meets curve that did not move: with `Transition` at zero the two
  are bridged by a vertical line, which is the step users saw. A transition length instead eases that
  delta into the adjoining stretch (clamped to it, so the curve's own endpoint never moves), and
  `BlendToTerrain` spends the same length inside the section, ramping the pull up from each pick so
  both stay put. Straight neighbours carry control points only at their ends, so `InsertStationKnots`
  adds them across the band — including its boundaries, or the edit leaks a straight tail over the
  whole remainder instead of dying out where it was told to. `Anchor` chooses which pick keeps its
  elevation, pick order sets the direction the grade runs, and the command reports the *achieved*
  grade, since the anchor and the transition both move the ends. Every mode adds only the options it
  reads and previews through `DynamicDraw`, the same way `mhSlopeCurve` does.
  `MeasureElevationDeviation` + `CurveSlopeDeviation` answer the question both slope commands used to
  leave open. Both re-elevate a curve by moving its existing Greville points — deliberately, because
  that keeps the curve editable rather than replacing it with a dense rebuild — so the result only
  *interpolates* the asked-for grade, exactly at the Greville abscissae. On a degree-1 polyline that is
  exact and the deviation is zero. On a curved or high-degree curve with few control points it is not:
  a 20% grade on a degree-3 four-point S-curve strays 0.43 model units mid-span, and nothing on screen
  says so. Both commands therefore sample the result densely by plan station against the same rule the
  edit applied and report the worst stray and where — but only when it exceeds document tolerance, so
  the exact case stays silent instead of printing a zero users learn to skip. The measurement is opt-in
  per call (`measureDeviation`) and the live preview opts out: under blend-to-terrain every sample is a
  mesh ray, and the preview redraws on each mouse move.
- `Commands/DrapeCommandService.cs` / `DrapeTargets.cs` - `mhDrapeCurve` and `mhDrapeCurveSection`. Targets
  are any number of meshes/surfaces/polysurfaces (or the active terrain), each indexed once as a
  `MeshHeightProjector`; `Hit` takes the top or lowest surface. Stationing and the miss policy are Core's
  `CurveDrape`; `TerrainInputCommandAlgorithms.DrapeCurve` adds the source's corners as stations and
  `TryBuildDrapedSection` joins a draped stretch back between the untouched ends (both linked into the
  tests). Every curve is reported; the good ones commit in one undo record, a split curve replacing the
  source with its first piece. The service is excluded from the test project (it reaches `TerrainController`).
  `Loose=Yes` goes through `TerrainInputCommandAlgorithms.DrapeCurveLoose` instead: only a polyline's vertices or
  a curve's Greville points move, and the curve keeps its type.
- `Commands/BalancePadCommandService.cs` - `mhBalancePad`: balances one or more boundaries (`Mode=Together`
  or `Each`) through Core's `PadSetBalancer`. Finds the one Grade Pad card that owns every curve (by id or
  layer, `OfType`, since the command is pad-specific) and grades exactly as it builds: incoming mesh,
  incoming breaklines as locks and hard constraints, its tolerance profile, its other pads held. Without a
  card it balances against the final terrain with `CutSlope`/`FillSlope` options. Esc stops it; each curve
  is translated to its balancing elevation in one undo record.
- `ProfileMode/` - profile mode (`mhEditProfile`, backlog B34). `ProfileModeService` draws a curve's long
  section as a real polyline tagged with a `ProfileSection` link (on its attributes: plan id, frame, plan
  fingerprint), keeps a per-document registry of section curves (rescanned after add/delete/replace/attribute
  events), re-tags curves a command adds in place of a deleted piece (applied after `EndCommand`, never from
  inside the document's events), and builds the result through Core's `SectionEdit`: `BuildResult` is what
  Inspect Curve reads and what `Accept` writes, as one `Accept Profile` undo record that also deletes the
  section; `Cancel` deletes it. A smooth plan curve keeps its type via
  `TerrainInputCommandAlgorithms.ApplyProfileToEditPoints` unless Keep smooth is off. Running the command with
  a section open offers Inspect / Accept / Cancel. `ProfileModeConduit` draws the overlay (grid in the
  user's grid colours, ground line, true grades with the Inspect Curve maximum in red), never handles.
  `Commands/ProfileCurveUsers.cs` names the cards that read the curve and gives the ground (the incoming
  mesh of the first such modifier). `SectionSpace` is the affine map between a section's drawing and true
  space (X = station, Z = true elevation): `mhSlopeCurve`, `mhSlopeCurveSection` and `mhSlopeControlPoints`
  compute on the true-space curve and show and keep the result as drawn, so their grades are true; picks stay
  on the drawn curve because an affine map keeps a curve's parameters. Under a section, "the terrain"
  (BlendToTerrain) is `GroundStrip`, the ground line as a thin true-space mesh.
- `Commands/ScanToTerrainCommandService.cs` + `.Surfaces.cs` + `.Buildings.cs` — `mhScanToTerrain`
  opens `UI/ScanGroundReviewPanel` while reading the mesh. `Commands/ScanGroundPreview.cs` draws the
  direct TIN, sampled inferred ground, wall choices and section. Create terrain uses a hidden
  Exact TIN input, following LandXML import. Export curves reuses the original capture,
  opens `UI/TerrainCurveExtractionPanel`, runs cancellable
  pure stages asynchronously on Run,
  validates native building Breps, then writes accepted output in one group and command Undo. Native
  planar trimming starts precisely to preserve short shared arrangement edges.
  `ScanToTerrainSettings` holds model-unit settings with physical length/area cache values saved only
  on Keep. For building context, `.Buildings.cs` snapshots the selected layer's closed polylines
  on the UI thread before each run. Only XY reaches Core. Layer IDs and outlines stay out of the
  settings cache. Solids record facade support, hint agreement and separation in user text.
  `TerrainCurveExtractionPreview` owns document-scoped native viewport resources; preview adds no
  objects, changes no source visibility and creates no Undo. The panel cancels old
  work and ignores stale callbacks; preview visibility changes need no computation. Its lifetime owns
  timers and the conduit. All settings live on the panel; the command waits in a command-line get (Run/Keep
  options, Enter keeps, Esc cancels) so the views stay navigable. Output goes to the `MoleHill {source}::Input`
  tree (`TerrainCurveExtractionOutput`, `TerrainCurveExtractionStyle`). `Import/ScanMeshReader.cs` preserves UV seams:
  `FindDiffuse` locates the bitmap on the UI thread and `TryRead` decodes it and the mesh off it. `Import/ScanPointCloudReader.cs` copies point XYZ/RGB
  and optional `PointCloud.UserDictionary["MoleHill.Scan.Classification"]` LAS byte codes in point order.
  See [Scan to Terrain](../../../docs/scan-to-terrain.md) for the input contract and acceptance evidence.
  Plan tolerance also governs building footprint cleanup without a hidden 0.5 m cap. Minimum patch
  area is a physical area setting (10 m² default). Colour-only roads use independent alignment (1 m)
  and height (0.2 m, capped by overall tolerance) settings; measured kerbs keep 0.015 m profile accuracy.
  Roof size suppression (2 m) and a face budget (12, including roof steps) keep context models light;
  approximate pitched templates remain marked and retain actual fit metrics. The preview suppresses
  the picked source in `PreDrawObject`, preserving document visibility; culling the last document
  object can suppress the entire foreground pipeline and must not be used for this. Source selection
  is cleared on capture. Shaded meshes draw in `PostDrawObjects`; curves and points draw in
  `DrawForeground`. Classification samples are opt-in. Preview and bake share contour/area colours.
- `Commands/TerrainToCurvesCommandService.cs` - `mhTerrainToCurves`: runs Core's `TerrainCurveRecovery` on a
  picked mesh or the active terrain with `Tolerance`, `PlanTolerance`, `MaxContours` and `RidgesValleys`
  through the same asynchronous preview/Keep/Cancel workflow as scan recovery. Common settings, Core
  `RecoverBest` selection, `TerrainCurveExtractionService`, geometry, preview and output writer are shared;
  ordinary terrain bypasses scan preparation. All contours are NURBS, with fitted cubic pieces where supported.
- `Commands/SlopeCommandOption.cs` - the `Slope` + `Units` option pair every slope-taking command shares
  (`mhSlopeCurve`, `mhGradientInterpolation`, `mhOffsetFeature`, `mhSuggestRoute`'s `MaxGrade`). It was
  a private class inside `GeometryCommandService`; it has its own file so commands in other services
  can take a slope the same way. The label is a constructor argument; everything else is unchanged.
- `Commands/RouteSuggestionCommandService.cs` / `RouteOptionSet.cs` / `RouteSuggestionSettings.cs` /
  `RouteSuggestionReadout.cs` / `RouteOutputLayer.cs` + `Display/RouteSuggestionConduit.cs` -
  `mhSuggestRoute`. A route is committed as Core's fitted curve, one cubic NURBS with only the control points
  it needs (`RouteCurveBuilder.FromFitted`), or with `Curve=Exact` as one degree-2 NURBS built from Core's
  `RouteSpan`s (a polyline when its corners are sharp). The terrain prompt is `RouteTerrainPicker`, shared
  with `mhRelaxRoute`. `RouteOutputLayer` remembers a chosen output layer by id per
  document and falls back to the current layer when it is gone. The service is
  the picking (terrain as in `mhDrapeCurve`, via the now-internal
  `TerrainInputCommandService.CreateProjectionMeshes`; points constrained to the terrain, `Undo`), the
  review loop and the commit (one undo record, current layer, name + `MoleHill.Route.*` user text). The
  search runs on a worker while the command pumps `RhinoApp.Wait()`, so the viewport stays live and Esc
  cancels; the height grid is reused while only the weights change. `RouteOptionSet` offers the same
  options at both stages and says whether a change needs a new search. `RouteSuggestionSettings`
  (cached in metres, so a millimetre model reads the same corridor) and `RouteSuggestionReadout` (every
  word printed or stored, slopes through `SlopeInput`) are managed and tested in
  `RouteSuggestionCommandTests`; the service is excluded from the test project because it reaches
  `TerrainController`. The math is Core's `Routing/`.
- `Commands/RouteRelaxCommandService.cs` / `RouteRelaxSession.cs` / `RouteRelaxSnapshot.cs` /
  `RouteRelaxScore.cs` / `RouteRelaxReadout.cs` + `Display/RouteRelaxConduit.cs` + `UI/RouteRelaxForm.cs`,
  `UI/RouteWeightTriangle.cs`, `UI/ScoreSparkline.cs` - `mhRelaxRoute`. The service picks the sketch (other
  preselected objects stay selected, so a terrain picked with it answers the terrain prompt), samples the
  height grid on a worker and creates Core's `RouteRelaxer`. The session owns it under one lock: a relax
  worker steps it two sweeps at a time and publishes a `RouteRelaxSnapshot` (the band draped, the pins,
  the score) for the conduit; a score worker evaluates it every quarter second and, once it settles, fits
  the curve Keep will add (`RouteRelaxScore`), outside the lock. Redraws are queued one at a time, so the UI
  thread paces them. The get loop (`RelaxGetPoint`, returns on mouse-up) grabs a pin or the band on press,
  moves the pin while dragging and releases a pin on a click; the floating panel's controls change the
  shared `RouteSuggestionSettings` (grade limit typed in any slope unit, minimum radius, corridor width,
  layer, weights, Fidelity, Simplicity; the command line has no options) and its buttons end the getter through
  `GetBaseClass.PostCustomMessage`. Help me and Keep run on a worker while the loop pumps `RhinoApp.Wait()`.
  The session and service are excluded from the test project (they reach `TerrainController` and `UI/`);
  the wording in `RouteRelaxReadout` and the math in Core are what is tested.
- `CurveReviewService.cs` / `CurveReviewForm.cs` / `CurveReviewAnalysis.cs` / `CurveReviewConduit.cs` /
  `CurveReviewPalette.cs` - the `mhInspectCurve` plan-station inspector. **It reports; it never edits** -
  see `docs/architecture.md` for why the profile-editing stack was removed rather than restyled. The
  resizable document-owned form is a reading order of titled blocks: elevation profile, checks,
  measurements, events, display. Rule thresholds sit behind a "Rule limits" disclosure under Checks, since
  limits are set rarely and checks are read constantly; a failing check row and any event row are click
  targets that zoom the viewport to the occurrence. `CurveReviewRules` (Core, `MoleHill.Core.Analysis`) supplies Off/Report/Warn results;
  the Rhino-side store persists thresholds per user and stores radius in metres.
  `CurveReviewThresholdInput` turns a threshold into field text and back: the maximum grade is a slope,
  shown and typed in the user's slope unit through `SlopeInput`; the vertical grade change stays in
  percentage points (a grade difference, not a slope). Empty or unparseable text reverts the field —
  "no limit" is the rule's Off mode, never a threshold of zero.
  `CurveReviewMetricSeries` (in `CurveReviewPalette.cs`) is the single source of colour: the panel chart
  and the viewport ribbon both build one for the selected metric - grade, elevation, cut/fill or plan
  radius - so they cannot drift. Plan radius is coloured by *tightness*, not raw radius, so a straight
  (infinite) and a true corner (NaN) land at opposite ends of the ramp instead of collapsing every real
  curve into one bucket. An over-limit stretch stays red whatever the metric is set to. The conduit draws
  its whole pass with depth testing and writing off **and** in the `DrawOverlay` channel: an inspected
  curve that grades the terrain lies inside the mesh it generated, and the terrain preview is itself a
  conduit (surfaces in `PostDrawObjects`, linework in `DrawForeground`), which painted straight over the
  overlay while they shared a channel. One exact World-XY projection supplies all plan lengths and parameter
  lookups; endpoint discontinuities are excluded, real plan corners remain distinct from finite radii, and
  adjacent vertical-break samples merge into one PI event.
- `CurveReviewLabeller.cs` - the inspector's `Label` button. Picks points constrained to the inspected
  curve and drops text dots reading any combination of elevation, grade, station and cut/fill. Station
  and cut/fill are read at the picked point itself (plan length to its curve parameter, terrain projected
  under it), not at the nearest analysis sample; grade is the analysis stretch containing that station. Dots go to the `Labels` role's layer via
  `LayerRoleService.EnsureRoleLayer`, so they inherit its print width, and the whole run is one
  undo record. Replaces the removed `mhSlopeCheckAndMark` command. The terrain mesh is peeked (`TerrainController.PeekFinalTerrainMesh`,
  read-only, no copy) and the analysis is rebuilt only when the object serial, terrain mesh, or a limit
  changes, so the 4 Hz refresh timer stays cheap.
- `ProjectBaseCPlaneService.cs` - reversible project-local/real-world transform storage and ModelSpace
  orientation; PageSpace layout content is left unchanged. Reorientation post-composes the new local inverse.
  The modern plane is validated as a horizontal XY-only frame; confirmed Python `FOTM` migrations invert
  their old world-to-local convention, while confirmed legacy C# `Georef` planes retain local-to-world.
  Legacy planes are never deleted by save/clear.
- `GeoreferenceImportPlanner.cs` - complete before/after object-table differencing so Paste/File import
  remaps all newly added ModelSpace objects rather than only Rhino's selected subset; failed remaps remove
  every newly added object and restore the prior selection.
- `GeoreferenceExportService.cs` - selected file writes through the saved transform,
  with Rhino's export-format options; omits bitmap tables, plug-in data, history and cached meshes.
  `.3dm` output retains object attributes, units and tolerances while stripping document views, CPlanes
  and user text. Do not use WriteGeometryOnly: it also discards object names, layers and units.
  Clipboard transfer uses transformed temporary duplicates and native CopyToClipboard, purges the
  duplicates in `finally`, and restores the selection and modified flag.
- `RasterGeoreference` / `GeoTiffMetadataReader` / `GeoTiffLinearUnitReader` (now `MoleHill.Core.IO`;
  `RasterGeoreferenceExtensions.cs` keeps the one RhinoCommon `Transform`) - dependency-free
  affine raster placement from embedded GeoTIFF model tags or full six-value world files. Projected EPSG
  linear-unit keys are converted into document units; unlabelled rasters prompt for source units with
  document units as the default. CRS reprojection is intentionally out of scope.
- `ClassicTiffTagReader` (Core) / `GeoTiffMetadataReader` (Core) / `GeoTiffElevationReader.cs` - direct classic-
  TIFF placement/GDAL tag parsing plus numeric single-band decoding through LibTiff.Net. The DEM path
  does not depend on GDI image conversion; it preserves integer/floating-point samples, applies
  scale/offset, skips NoData, and rejects RGB imagery. The Triangulate card references a planar Rhino
  surface carrying that GeoTIFF as its bitmap texture; snapshot capture maps pixel centres through the
  surface, so ordinary Rhino transforms control project placement without persistent sampled points.
- `LandXmlSurfaceService.cs` - transactionally imports every LandXML TIN surface, converts units and
  project-base coordinates, and keeps MoleHill exports as exact TINs with separate drawing curves.
- `LandXmlTerrainExport.cs` converts the current interop snapshot to metres, applying one project-base
  transform to double-precision vertices, breaklines and enabled plan outlines before the Core writer runs.
- `CommandScriptRunner.cs` - replacement-aware batch transforms with locked-layer preflight and inverse
  rollback if an unexpected object transformation fails.
- `TerrainCoreCaseRecorder.cs` / `TerrainCoreCaseTestExporter.cs` / `TerrainCaseBundleExporter.cs` -
  the "Copy Case" repro-bundle exporters (generate the `*_CopiedCase.cs` Core tests).
