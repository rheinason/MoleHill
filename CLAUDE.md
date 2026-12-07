# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

**Navigation:** read `docs/architecture.md` first (high-level map — pipeline, grading tier cascade,
preview vs bake), then `docs/file-index.md` (path → one-line summary for every source file; regenerate
with `generate-file-index.ps1`) and the `README.md` in each source folder. `AGENTS.md` has the full
build/test/convention reference. For native Rhino UI work, also follow
`docs/rhino-live-testing.md`.

**User manual:** `guide/` is the user-facing manual (MkDocs Material, published to GitHub Pages per
release by `.github/workflows/guide.yml`); `docs/` stays developer documentation. A change to a card's
labels, rows or a command's prompts/options updates its manual page in the same change. Authoring rules
and the screenshot capture protocol are in `guide/README.md`.

**Keep the docs current:** for any architectural change (new/removed/renamed source file, new component
or service, changed pipeline/data flow, or a shifted convention), update the docs in the same change:
regenerate `docs/file-index.md` via `generate-file-index.ps1`, revise `docs/architecture.md` and the
relevant folder `README.md`, and refresh these entry docs (`CLAUDE.md`/`AGENTS.md`) when conventions move.

## Build & Test

```bash
# Only where the .NET SDK is installed per-user (the maintainer's machine); skip otherwise
export PATH="$HOME/.dotnet:$PATH"

dotnet build MoleHill.sln           # Debug build (default)
dotnet build MoleHill.sln -c Release
dotnet test                          # All test projects
dotnet test --filter "ClassName"     # Run a single test class
dotnet clean                         # Use before retry if ILRepack locks .gha
pwsh ./generate-icons.ps1           # Regenerate 24x24 PNG icon assets
pwsh ./generate-toolbar-icons.ps1   # Regenerate the Rhino toolbar button bitmaps in the .rui

pwsh ./validate.ps1 managed         # One validation lane; also native | perf | warnings | package | all
pwsh ./validate.ps1 hosted-perf     # Full-stack timings inside a spawned Rhino vs tests/perf-baselines/
```

Performance claims come from the `hosted-perf` lane: it runs the geometry-heavy, analysis-heavy and
interactive-scale builds inside a real Rhino (isolated Release Core), 5 samples each, and fails on a
per-stage regression over 20% and 25 ms. Re-baseline (`-UpdateBaseline`) in the same commit as a
deliberate speed change.

`dotnet test` alone is not acceptance: native tests skip without Rhino and benchmarks return early
without `MOLEHILL_PERF`. Use `validate.ps1` and read `docs/validation-lanes.md` before quoting a test
result as evidence. Build inputs are declared — `global.json` pins the SDK floor, and
`Directory.Build.props` holds `RhinoInstallDir`/`WindowsDesktopRefPackDir`.

Close Rhino before rebuilding — Rhino holds a lock on the `.gha` file in `%AppData%\Grasshopper\Libraries\`.

For live Rhino testing, the maintainer drives a disposable slot through a local `rhino-mcp` router (not part of this
repository; contributors can test by hand in Rhino instead). Drive a disposable `rhino-mcp` slot (`spawn_slot` → `run_csharp`/`run_command`
→ `close_slot`) as described in `docs/rhino-live-testing.md`. If desktop spawning fails with Windows
error 5, first run `tools/rhino-live-client.py` through approved unsandboxed shell execution and keep
the client alive for spawn/test/close. If that also fails, the user can start a dedicated test Rhino and run `MCPStart`;
call `list_slots` to adopt it and leave that user-started window open (§2 of the guide). `MCPConnect`
wires configuration, not proof of listener startup. Assert on document state, not on
keystrokes: never `SendKeys` a workflow, never terminate a broad set of Rhino processes, and never
use guessed desktop coordinates as evidence — window bounds come from `GetWindowRect` on the slot PID.

After a rebuild, Windows may block the new `.rhp` (Mark of the Web). If Rhino fails to load the plugin, unblock the file: right-click the `.rhp` → Properties → check **Unblock** → OK. The `.rhp` is at `src/MoleHill.Rhino/bin/Debug/net7.0/MoleHill.Rhino.rhp`.

The Grasshopper project builds two output dirs (`bin/Debug/net7.0/` and `bin/Debug/net7.0-windows/`). ILRepack merges `MoleHill.Core.dll` + `TriangleNet.dll` into the primary `MoleHill.gha` and deletes the intermediate DLLs. The Windows TFM also copies the merged `.gha` and `MoleHill.Interop.dll` to `%AppData%\Grasshopper\Libraries\`. It does **not** build a Yak package: `build-yak-package.ps1` is the only packaging path, because it is the only one that stages the `.rhp` beside the `.gha`. See AGENTS.md → Yak Release Notes.

## Project Structure

Six source projects (plus the `MoleHill.Shared` source folder), three test projects:

- **TriangleNet** (`src/TriangleNet/`, net7.0) — Triangle.NET constrained Delaunay library, nullable disabled, included as source and merged into the .gha
- **MoleHill.Core** (`src/MoleHill.Core/`, net7.0) — Pure terrain logic (no Rhino/GH dependency). Sub-namespaces: `Engine/`, `Processing/`, `Grading/`, `Analysis/`, `Scattering/`, `Sculpting/`, `Displacement/` (each has a `README.md`)
- **MoleHill.Grasshopper** (`src/MoleHill.Grasshopper/`, net7.0-windows + net7.0) — GH components, plugin metadata (`MoleHillInfo.cs`), icon resources, `RhinoConverter.cs`. No terrain logic here.
- **MoleHill.Interop** (`src/MoleHill.Interop/`, net7.0) — RhinoCommon-only contracts shared across separately loaded assemblies: the Rhino→GH terrain snapshot bridge and the `IToposolidPreparation` package. Shipped once, never merged.
- **MoleHill.Revit** (`src/MoleHill.Revit/`, net8.0-windows) — `MoleHill.Revit.gha`, the Rhino.Inside.Revit components (Write/Inspect Toposolids). The only assembly referencing `RevitAPI` (reference-only at build); its `GH_AssemblyPriority` aborts the load outside Revit. Only its Revit-free `Planning/` is tested.
- **MoleHill.Rhino** (`src/MoleHill.Rhino/`, net7.0) — Native Rhino plugin (.rhp). Dockable panel UI (Eto.Forms in `UI/`), commands in `Commands/` (`mhPanel`, `mhCreateTerrain`, `mhConvertToRhino` and the utility set), terrain definition model (`Model/`), `TerrainController`/`TerrainBuildService` pipeline (`Services/`). Persists terrain state as JSON in .3dm via WriteDocument/ReadDocument. 16×16 PNG icons in `Resources/` loaded via `PanelIcons.Load()`. Bake is an inline toolbar button beside visibility and lock; detaching a terrain from its sources is the `mhConvertToRhino` command, not a panel action.
- **MoleHill.Core.Tests** / **MoleHill.Grasshopper.Tests** / **MoleHill.Rhino.Tests** (`tests/`, xunit 2.9.2) — Test naming: `MethodName_Scenario_ExpectedResult`. The Rhino tests link `Model/`, `Registry/` and most of `Services/` as source; tests needing Rhino's native runtime use `[RhinoNativeFact]` and skip where it is unavailable.

All Rhino/Grasshopper API calls belong in `MoleHill.Grasshopper`. All reusable computation belongs in `MoleHill.Core`. All Revit API calls belong in `MoleHill.Revit`, behind `RevitHost/`.

## Data Flow

```
GH Inputs (points, curves)
  → BreaklineDiscretizer   (polylines → flat vertex array + segment index pairs)
  → PointCloudProcessor    (merge spots + breakline verts; Z-aware dedup)
  → TinEngine.Build()      (XY-hash cache → Z-only shortcut or incremental edit or full rebuild)
  → TriangulationHelper    (5-tier CDT fallback → IMesh)
  → TinResult              (flat XYZ verts, face indices, edges)
  → RhinoConverter         (TinResult → Rhino.Geometry.Mesh / Line[] / Point3d[])
  → GH Outputs
```

Grading components additionally call `PadGrader.Grade(PadGradeRequest)` or `PathGrader.Grade(PathGradeRequest)` (both return a `GradeOutcome`; there are no positional overloads), which re-triangulate ALL vertices (never stitch locally).

## Flat Array Format

All pipeline data uses flat arrays for cache-friendliness:

| Name | Layout | Length |
|------|--------|--------|
| XY coords | `[x0, y0, x1, y1, …]` | 2 × vertexCount |
| XYZ vertices | `[x0, y0, z0, x1, y1, z1, …]` | 3 × vertexCount |
| Z values | `[z0, z1, …]` | vertexCount |
| Faces | `[i0, i1, i2, …]` (all triangles) | 3 × faceCount |
| Edges / Segments | `[a0, b0, a1, b1, …]` | 2 × count |

## TinEngine Caching

`TinEngine` is persistent across GH solves. `InputSnapshot` fingerprints XY topology and Z values separately (XxHash64 via `MemoryMarshal.AsBytes`):

1. **Z-only change** → `TinResult.WithUpdatedZ()` — updates elevations, no re-triangulation
2. **Single point add/remove** → `TryApplyIncrementalEdit()` — lightweight topology change
3. **Full topology change** → `FullRebuild()` via `TriangulationHelper`

## 5-Tier Triangulation Fallback (`TriangulationHelper`)

Used everywhere (TinEngine, PadGrader, RemeshComponent, MeshAreaSplitter):

1. CDT + quality options
2. Non-CDT + quality options
3. CDT, no quality
4. Non-CDT, no quality
5. Plain Delaunay (no constraints)

`ConformingDelaunay=true` fails with tight parallel segments — use `false`.

## Steiner Point Z Interpolation (Priority Order)

When Triangle.NET inserts Steiner points, their Z must be interpolated. Check in order:

1. Input breakline segments (parametric projection)
2. Output mesh edges (parametric)
3. Containing face (barycentric)
4. Iterative propagation (chain of Steiners)
5. Nearest known vertex (last resort)

## Key Conventions

- **Nullable**: enabled in `MoleHill.*` projects; disabled in TriangleNet
- **Namespaces**: file-scoped
- **Naming**: `PascalCase` types/methods/properties, `camelCase` locals/parameters, `_camelCase` private fields
- **RhinoMesh alias**: use `using RhinoMesh = Rhino.Geometry.Mesh;` when `Mesh` is ambiguous with TriangleNet types
- **Normals**: orient every output Rhino mesh through `MoleHill.Shared.MeshNormalOrientation`, never by hand. `UnifyAndComputeNormals` unifies winding *before* computing vertex normals, so the normals always describe the final winding. `UnifyAndComputeNormalsWelded` also skips `UnifyNormals` when no directed edge repeats (~40 ms saved per 111k-face mesh), but only a **welded** mesh may use it: `UnifyNormals` works on topology, where coincident vertices are one, while the check reads raw indices, so on an unwelded mesh it always passes and a flipped face is never repaired. Only `RhinoGeometryConversions.NormalizeMeshInPlace` (welds first) and the Core-built TIN path use the welded variant. A mesh with per-vertex colours calls `UnifyAndComputeNormals`, because `NormalizeMeshInPlace` would renumber its vertices. `MeshNormalOrientationGuardTests` fails on any other `UnifyNormals` call. Do not normalize a mesh twice (`IsNormalizedMesh`), and duplicate stage meshes with `DuplicateWithCachedData`, not a bare `DuplicateMesh`, so the extracted arrays travel with the copy.
- **Edge-key hashing**: a `Dictionary`/`HashSet` keyed by a packed edge key (`(min << 32) | max`) MUST be constructed with `IndexedMeshTools.EdgeKeyComparer.Instance`. The default `long` hash is `lo ^ hi`, which for adjacent mesh indices collapses nearly every edge into a handful of buckets and turns an O(n) pass into a quadratic scan — it cost 7 s of a 10 s remesh on a 180k-face terrain. Prefer the factories `IndexedMeshTools.CreateEdgeKeySet` / `CreateEdgeKeyMap`, which attach the comparer while leaving the capacity explicit; a `ulong`-packed key (including the 3x21-bit face keys in `MeshTopologyOperations`) uses `IndexedMeshTools.PackedKeyComparer.Instance`. **Spatial-cell keys collapse too, and worse:** `(cx * 0x100000001) ^ (cy * K)` writes `cx` into both halves, so the default hash cancels it outright, and `(cx << 32) | cy` hashes to `cx ^ cy`. They take `IndexedMeshTools.CellKeyComparer.Instance` (a file outside Core carries its own, as `RetainingWallPlannerCore` does). Until 2026-09-26 cell keys were exempt on the belief that they were "already mixed". They were not: indexing 243k faces took ~1.7 s instead of ~0.1 s, and fixing every site halved Remesh and cut grading constraint resolution by two thirds. `PackedEdgeKeyComparerGuardTests` scans `src/` and fails the build on any default-comparer `long`/`ulong` collection. Its only exemption is a key the caller genuinely pre-mixes, listed with the reason. The same applies to per-vertex adjacency: prefer the flat CSR `MeshVertexAdjacency` over a dictionary of `List`/`HashSet` in any loop that rebuilds it per round.
- **Generated text is sized and aligned by the annotation style — so author it accordingly.** Baking
  stamps the terrain's dimension style onto every generated `TextEntity`, and a dimension style owns
  *both* size and justification: the stamp resets the entity's own values to the style's. Height following
  the style is the design, so never fight it — text drawn at a multiple of the style height previews large
  and bakes at 1×, and preview and bake disagreeing is the one thing this pipeline does not do (express
  hierarchy with spacing and rules instead). Alignment is the opposite case, because a producer *places*
  text according to it — a right-aligned figure sits at its column's right edge — so `AddTextEntity`
  (`TerrainController.Output.cs`) reads the alignment off before the stamp and sets it back after. Found
  live: without it every generated label baked top-left however it previewed.
- **Zone/area splitting:** construct face geometry on demand; do not retain an object for every
  terrain face. Index boundary intersections and map segments with face-owned parallel scratch,
  sorting candidates to preserve accumulation order. Clamp spatial queries to index extents.
  Classify through indexed rays with the original polygon predicate. Preserve insertion-order
  vertex lookup ties when compacting storage. Cut slots and output arrays still use linear memory;
  watertightness tests must reject single-use interior edges, not only edges used more than twice.
- **A terrain-level summary is persisted state, so it must be JSON-representable and it must be cloned
  in full.** `TerrainAnalysisSummary` is saved with the terrain (`LastAnalysisResults`) and served back
  through `TerrainRuntimeCacheCloner.CloneAnalysis`, a hand-written member-by-member copy. Two traps, both
  found live rather than by any test of the analysis itself: a field left out of the cloner reads back as
  **zero on every cached build**, indistinguishable from an analysis that measured nothing; and a field
  defaulting to `double.NaN` or an infinity stops `System.Text.Json` writing the document *at all*, so
  **every** terrain carrying **any** summary fails to save (and because every edit snapshots for undo, it
  surfaces as a failed edit, not a failed save). Use a nullable to mean "not measured" — null is what
  absence looks like in a document — and add the field to `CloneAnalysis`.
  `TerrainRuntimeCacheClonerTests` and `TerrainSummarySerializationTests` fail if you forget either.
- **Mesh counts must come from the same extraction as the mesh arrays.** `TryExtractMeshData` /
  `TryGetMeshData` normalize a *copy* (`ConvertQuadsToTriangles`, `CombineIdentical`, `CullUnused`,
  `CullDegenerateFaces`), so the arrays they return routinely describe a different vertex and face
  count than the Rhino mesh passed in. Pairing them with `mesh.Vertices.Count`/`mesh.Faces.Count`
  reads off the end — an `IndexOutOfRangeException` raised on a worker thread whose stack names no
  caller. Carry a mesh as one `IndexedTriMesh` (Core `Engine/`): its constructor rejects a count the
  arrays cannot hold, and `RhinoGeometryConversions.TryExtractMesh` (in `MoleHill.Shared`) returns one.
  The graders and the Core entry points take it; the count-less array-only extraction overload is gone.
- **The Legend annotation is drawn with the preview colouring, never by the build.** It keys whatever
  colours the terrain (`TerrainAnalysisPreviewBuilder.FindColoringAnalysis`), and ramp edits recolour
  without a rebuild, so `TerrainController.RefreshLegends` regenerates it inside `UpdateRuntimePreview`
  from the range just stamped. Its card rows are refresh-only; the annotation stage skips it. See
  `docs/architecture.md` → "Rhino: quantity reporting".
- **Z-aware dedup**: breakline-to-breakline vertex merge requires XY AND Z proximity — preserves parallel retaining walls at different elevations
- **2D primitives live in `MoleHill.Core.Geometry.Geometry2D`** (internal; cross/orient, segment tests, point-in-polygon, distance-to-polygon, interior point, signed area, Z interpolation). Call it; never write a private copy (`Geometry2DGuardTests` fails on one). `PadGrader` no longer carries wrappers for these
- **One face-cutting kernel.** `Grading/FaceCut/` (`FaceCutGeometry`, `FaceData`, `LocalPointBuilder`,
  `GlobalPointLookup`) serves both `MeshAreaTopologySplitter` and `MeshConstraintTopologyInserter`; they were
  forks that drifted. Fix face-cutting there, once. What legitimately differs is named, not copied:
  `EdgePointMerge` (line insertion merges same-edge points only), and the splitter's 8× conform snaps,
  which line insertion must never use (a wall rail moved 8 mm leaves needles). The splitter's snap is itself
  a choice, `MeshAreaSplitter.BoundarySnap`: grading and Outer/Hide/Show conform (`ConformToTerrain`, the
  default); zones and Partition Terrain follow the drawn line (`FollowDrawnLine`, snap within tolerance, wall
  faces take no cut of their own) - on a dense remesh a conform zig-zagged every zone seam by up to 7 cm.
- **Modifier build stages are classes.** Each lives in `Services/Build/Stages/XxxStage` (`Run(ModifierBuildContext)`
  plus its own helpers); its descriptor's `RunBuildStage` calls it. A helper a second stage needs is raised to
  `internal static` on `TerrainBuildService`, never copied.
- **Per-type behaviour lives on the descriptors.** Summaries (`Summarize`), analysis/annotation builds
  (`Build`) and card result rows (`DescribeResult`) are descriptor members, not switches in the panel or the
  build service. `ModifierTypeSwitchGuardTests` and `ContentTypeSwitchGuardTests` fail on a new
  `case`/`is` over a concrete definition type outside `Registry/` and `Model/`; their exemption lists only
  shrink.
- **Every `double` on a definition declares its unit.** `TerrainUnitScaler` scales by attribute:
  `[ModelLength]`, `[ModelArea]`, `[ModelVolume]`, `[InverseModelArea]`, `[InverseModelLength]`, or
  `[UnitFree("why")]`. `ModelUnitAttributeGuardTests` fails on an undeclared one, so a new length field
  cannot silently miss a model-unit change. An inherited unit-free colour range is promoted per type with
  `[ModelLengthMembers]` (elevation, cut/fill) or `[InverseModelLengthMembers]` (curvature, in 1/model-unit).
- **Schema migrations are ordered steps.** A document-shape change adds a step to `TerrainSchemaMigrations`
  (runs when the document's version is below the step's), with a characterization test; per-type load
  clean-up is `NormalizeAfterLoad` on the definition.
- **Daylight line**: detected as zero-crossing of `newZ - origZ` across edges
- **Volumes are exact: `SurfaceDifferenceVolume`, never a per-face sample.** Cut/fill comes from overlaying the
  mesh on its reference in plan (`ReferenceSurface`) and integrating the linear difference piece by piece.
  Reading the reference once per face (at its corners or centroid) is exact only where the reference is flat
  across the face. It is not under a pad top spanning a coarse terrain's creases: Earthworks read a balanced
  pad 9-16% off and the balance missed by 750 m3. `GradingResult` volumes are made exact by the public grader
  entry points (`MeasuredAgainst`, lazily); a new grader entry point must do the same. A search that balances
  a card's grading must grade exactly as the card builds (`GradeWindowed`, its locks, breaklines and tolerance
  profile), or the built terrain misses the balance.
- **Icons**: 24×24 PNG embedded resources (GH), 16×16 PNG for Rhino panel tabs and modifier badges. Generated by `generate-icons.ps1` (Blender-style: bold filled shapes, thick outlines, saturated colors). Loaded via `MoleHillInfo.LoadIcon()` (GH) and `PanelIcons.Load()` (Rhino).
- **UI styles are tokens, and design changes land on shared pieces.** Every colour the Rhino UI draws
  is named on `UiTheme`, and every padding/spacing value is a `UiMetrics` scale step or named alias
  (`StackGap`, `DialogPadding`, ...). Colours converted from data (layer, zone, ramp stop) are not
  literals. A card family's accent is its descriptor's `AccentArgb` (modifiers too), read through
  `UiTheme.TypeAccent`. `UiTokenGuardTests` fails on a literal anywhere else in `UI/`. Design-review
  decisions (`docs/ui-backlog.md`) are implemented on the shared primitives (card shell, editors,
  schema rows), never per card: an off-scale number is snapped to the scale, not added to it.
- **Rhino toolbar buttons** are a separate icon system, drawn entirely in code. Every button is a
  `$designs` entry in `generate-toolbar-icons.ps1`, in one flat, high-contrast language (ink `#231F20`,
  one green accent `#199D49`, white fills, strokes heavy enough to survive 16 px); the palette and the
  `InkPen`/`AccentPen` helpers and shared motifs at the top keep every icon in the same set. Every tile then
  gets a thin paper halo behind its ink (`InkHalo`, in `Render-Tile`), because Rhino's dark theme puts the
  icons on a near-black toolbar where ink alone vanishes; on the light theme the halo is invisible. Draw
  designs without it in mind, and never darken the background of a tile to compensate. There is no
  bitmap or vector source: the office toolset's artwork that earlier icons were rendered from is not
  MoleHill's and was removed. `generate-toolbar-icons.ps1`
  packs the result into the `.rui` as three base64 sprite strips (16/24/32 px), one tile per row,
  addressed by a macro's `bitmap_id` — rewriting only the base64 so layout, GUIDs and indices survive.
  **Every tile must resolve to a design**: the script throws rather than shipping a
  placeholder, because a fallback icon is indistinguishable from a real one.
  Adding a toolbar button means adding a `macro_item`, a `tool_bar_item`, a `bitmap_item` row in all
  three strips, and a `$designs` entry. A command that is a *variant* of
  another (`mhSlopeCurveSection`, `mhImportGeoTiffTerrain`, `mhClearProjectBase`) belongs on its
  sibling's `right_macro_id`, not on its own button. Note that Rhino paints a button from the **left**
  macro only: a right-click macro's own icon is never displayed, and when two macros share one
  `bitmap_id` the generator deliberately keys that tile to the left macro.

- **Slope input is a unit, not a number.** Slope is stored as an angle in degrees on the grading
  definitions, but never shown or typed that way by assumption: every slope field displays in the user's
  chosen unit (`SlopeUnitPreference`, a per-user preference in plug-in settings — not document state) and
  accepts any unit typed into it (`25%`, `150prom`, `14deg`, `1:3`, `1v:3h` — every unit has an ASCII
  spelling because `‰` and `°` are unreachable from a keyboard) via
  `MoleHill.Core.Analysis.SlopeInput`, the single parse/format point. `a:b` is read vertical:horizontal,
  so `1:3` is the flat batter — the same reading `OffsetVerticalMode.Ratio` has always used. Declare a
  slope row with the `Slope` / `OptionalSlope` / `SlopeSlider` parameter factories, never a plain
  `Number`; `ParameterSchemaGuardTests` fails the build otherwise — but it only sees *declared* rows, so
  a card needing unusual layout still declares the row and groups it with a `Section` entry - every card
  body is built from declared rows, with no hand-placed or hand-written rows left in the panel. Every other numeric row still declares
  a `ParameterUnit` (`ModelLength`, `Degrees`, `Percent`, `None`) so no card shows a bare unlabelled
  number. `ParameterUnit.Degrees` means a **true angle** — a dihedral crease, a rotation — and is never
  converted; a fold between two faces has no rise over run. Slope-taking commands share one
  `SlopeCommandOption` (value + `Units` list) so every prompt reads alike. See
  `docs/architecture.md` → "Slope units".
- **One vocabulary across the modifier cards.** A curve whose edges the mesh keeps is a **breakline**
  everywhere (Triangulate, Add Geometry, Remesh, Retopo, Retaining Wall); a closed plan curve
  that scopes a region is a **boundary**; the mesh's outer edge is its **border** (never "TIN boundary");
  a fold detected from the mesh is a **crease**; the stage input is the **incoming mesh** (never
  "upstream mesh"); **Protect** is a curve that shields terrain from an edit and adds no mesh edge — Sculpt's strokes, and
  Smooth's smoothing (whose **Height Protection** is how firmly those curves keep their height). "Constraint", "feature", "pinned" and "fixity" are
  retired from user-facing text — storage keys (`Constraints`, `BreaklineFixity`, `ConstraintFeather`)
  keep their names because they are JSON on disk. `ModifierVocabularyGuardTests` fails on a retired
  word in any modifier label, help or subtitle. Panel summaries (`GetCollapsedSummary`) use the row's
  label and full words, and show slopes in the user's unit. See `docs/architecture.md` → "Modifier vocabulary".
- **Stage cache keys carry no position, and only build inputs are fingerprinted.** A modifier stage is keyed
  `modifier:{type}:{id}`; never put a card's index into a key or a fingerprint, or inserting a card above it
  re-runs everything below. A definition property no build reads (a label, a preview-only toggle, a result
  written back) is `[NotBuildInput]`. A card that cannot change the terrain yet says why through its
  descriptor's `InertReason` and is skipped. See `docs/architecture.md` → "An edit that cannot change the
  terrain rebuilds nothing".
- **TIN Surface component**: pure CDT only — no quality refinement. Quality lives in the Remesh component.
- **Panel top toolbar**: 2 rows — (1) terrain picker/+/duplicate/delete/More, (2) Rebuild/Reset Build/Live/Bake/eye/lock. Build state is the collapsible **Status** strip under Terrain Settings, not a toolbar label. Tolerance (**Detail Size**), display/transparency and layer settings are not in the toolbar; output layers are named by one "Output Layers" row in the Settings card.
- **Output layer routing goes through `LayerRole`.** Never hardcode or plumb a layer path for generated output, and never append a suffix to build one. `GeneratedRhinoObject.Role` is `required` and `LayerRoleTable.Path` is never null, so every producer names a destination and every destination resolves — that is what stops output baking onto Rhino's current layer. Appearance (colour, print width, linetype, annotation style, hatch) comes from the same role, so preview and bake cannot drift apart. See `docs/architecture.md` → "Output layer roles". Layers are **per terrain**: the shipped template's root is `MoleHill {terrain}`, resolved through `LayerRoleTable.Build(template, terrainName)`, so never assume a literal `MoleHill::` path, and never rename, copy or delete a terrain's layers by hand — rename/duplicate/delete go through `TerrainLayerRenamer`, `TerrainController.Duplicate.cs` and `TerrainLayerCleanup`. Survey import is decoupled: it writes to a layer tree named after the file, outside every terrain root.
- **Analyses and annotations are separate content families.** An analysis *evaluates* the terrain (slope, elevation, cut/fill, earthworks, waterflow — the result is a measurement); an annotation *describes* it (contours, spot labels, callouts, sections — the result is drawing). They are peers, like modifiers/markers/objects: separate definition root, registry, type descriptor, JSON family, and collection on `TerrainDefinition`. Never add a member to one that only the other needs. The parameter vocabulary and the schema row builder are deliberately **not** separate: every family declares its card rows as `ParameterDescriptor<TDefinition>` and renders them through one generic `BuildSchemaRow`. The type parameter is what keeps the families apart — an analysis accessor cannot be handed an annotation — so they cannot be mixed and cannot drift. Annotations have **no** terrain-level visibility flag — an annotation is the drawing, so the per-card `IsEnabled` checkbox is the only control; `ShowAnalysisOutputs` governs analyses alone and must never gate annotation output. `ITerrainContentItem` is identity-only scaffolding, not a shared base. See `docs/architecture.md` → "Analysis vs annotation".
- **Zone cards**: no GroupBox border — `CreateZoneGroup` returns a plain `Panel`. Same for modifier cards.
- **Source editor pills**: **Objects** (reads `N Obj` once set) edits the input object set; **Layers** replaces input layers (not additive — tooltips clarify).
- **Layer assignment**: every source row (zones included) uses the shared **Objects**/**Layers** pills; the Layers popover offers **Find a layer...**, **Clear** and **Remove**.
- **Modifier name**: editable `TextBox` (collapsed state shows read-only bold label).
- **"Priority by elevation"**: checkbox on zone cards (was "Use input Z").
- **Sculpt modifier**: durable data = a sparse world-XY displacement field (tiles on the definition), never vertex indices — that's what makes it stackable. Brush prefs (radius/strength/falloff) live on `SculptSessionController`, NOT the definition (the stage fingerprint serializes the whole definition and would churn). The session GetPoint loop owns Ctrl+Z (stroke undo) because Rhino blocks its Undo accelerator inside a get.

## Coding Style

Plant/Orient bases belong to geometry (`ObjectPlacementReference` custom user data), independently of
card ownership. Never re-infer a known base from tilted geometry. Bake keeps placement live; Release
keeps the pose and excludes watched-layer matches. Solve absolute poses and verify geometry/base
fingerprints before applying deltas. Retain history on failed solves/restoration. External transforms
conjugate history; plugin transforms use the scoped left-multiply path. See architecture → Plant and Orient.

4-space indentation, one type per file. Geometry edge cases to prioritize in tests: collinearity, duplicate points, breakline intersections, tolerance boundaries, grading/slope regression.

## Commit Style

Short imperative subjects (e.g. `Add retaining wall component`, `Fix Steiner Z interpolation for parallel breaklines`). Keep commits focused.
