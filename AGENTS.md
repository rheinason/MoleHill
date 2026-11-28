# Repository Guidelines

## Project Structure & Module Organization
`MoleHill.sln` is the solution entry point. Active source projects live under `src/`:
- `src/TriangleNet/`: vendored triangulation engine and meshing internals.
- `src/MoleHill.Core/`: reusable terrain logic in `Engine/`, `Processing/`, `Grading/`, `Analysis/`, and `Scattering/`.
- `src/MoleHill.Grasshopper/`: Grasshopper plugin code in `Components/`, `Utilities/`, `Resources/`, and plugin metadata in `MoleHillInfo.cs`.
- `src/MoleHill.Interop/`: contracts shared by separately loaded assemblies (terrain snapshot bridge, `IToposolidPreparation`).
- `src/MoleHill.Revit/`: `MoleHill.Revit.gha`, the Rhino.Inside.Revit components; the only `RevitAPI` reference, hidden outside Revit by its `GH_AssemblyPriority`.
- `src/MoleHill.Rhino/`: Rhino plugin code in `Commands/`, `UI/`, `Services/`, `Model/`, `Resources/`, and `EmbeddedResources/`.

Automated tests live in `tests/MoleHill.Core.Tests/` and `tests/MoleHill.Grasshopper.Tests/`. Utility scripts remain at repo root, including `generate-icons.ps1`, `generate-toolbar-icons.ps1`, `generate-new-icons.ps1`, `build-yak-package.ps1`, and `generate-file-index.ps1`.

**Start here for navigation:** `docs/architecture.md` (the high-level map — pipeline, grading tier
cascade, preview vs bake), `docs/file-index.md` (path → one-line summary for every source file;
regenerate with `generate-file-index.ps1`), and the `README.md` in each source folder. `docs/` holds
only reference docs, the backlog, and plans for work still open. When a plan ships, fold what a reader
needs into `architecture.md` or the folder README and delete the plan; git history keeps it.

**Keep the docs current:** any architectural change (new/removed/renamed source file, new component or
service, changed pipeline/data flow, or a shifted convention) must update the docs in the same change —
regenerate `docs/file-index.md` with `generate-file-index.ps1`, revise `docs/architecture.md` and the
relevant folder `README.md`, and update `CLAUDE.md`/`AGENTS.md` when conventions move.

**Load-bearing conventions** an agent must know:
- Build inputs are declared, not discovered: `global.json` pins the SDK floor (rolls forward), and
  `Directory.Build.props` holds `RhinoInstallDir`/`WindowsDesktopRefPackDir` so no absolute developer
  path sits in a csproj. A newer SDK is never a reason to retarget the plugin TFMs.
- `MoleHill.Core` is pure and unit-tested; `MoleHill.Rhino`/`MoleHill.Grasshopper` are thin hosts. Put
  reusable math in Core (with a test), Rhino/GH API calls in the host projects.
- Large classes are decomposed into `partial class` files (`TerrainBuildService.*.cs`,
  `MoleHillPanel.*.cs`, `TerrainController.*.cs`). Moving members between partials is byte-identical:
  compile-clean ⟹ behavior-identical. The root file of `MoleHillPanel` and `TerrainController` holds only
  shared state, construction/lifecycle and the refresh or read API, and its header names every partial.
  Put new work in the partial that owns that concern, or in a new partial named for it. Do not add it
  to the root file.
- The `.gha`/`.dll`/`.rhp` is locked while Rhino is open, so the build's copy step fails (MSB3021/
  MSB3027) even after a clean compile — judge a build by `error CS`, not the copy error.
- Grading is always watertight 2.5D (no holes/spikes); see the tier cascade in `docs/architecture.md`.

The user manual lives in `guide/` (MkDocs Material; `guide/README.md` has the page template,
vocabulary and screenshot protocol). Keep a card's or command's manual page in step with its labels,
rows, prompts and options in the same change.

## Build, Test, and Development Commands
- `dotnet restore MoleHill.sln`: restore NuGet dependencies.
- `dotnet build MoleHill.sln`: build all projects in Debug.
- `dotnet build MoleHill.sln -c Release`: produce Release artifacts.
- `dotnet test MoleHill.sln`: run the full test suite.
- `dotnet test tests/MoleHill.Core.Tests/MoleHill.Core.Tests.csproj`: run core geometry/grading tests only.
- `dotnet test tests/MoleHill.Grasshopper.Tests/MoleHill.Grasshopper.Tests.csproj`: run Grasshopper smoke tests only.
- `dotnet clean MoleHill.sln`: useful before rebuilding if Rhino or Grasshopper is holding a plugin file lock.
- `pwsh ./generate-icons.ps1`: regenerate 24x24 Grasshopper component icons.
- `pwsh ./generate-toolbar-icons.ps1`: regenerate the Rhino toolbar button bitmaps inside
  `src/MoleHill.Rhino/Toolbars/MoleHill.Toolbar.rui`. Every button is drawn in code (`$designs`); the
  script fails if a tile has no design.
- `pwsh ./build-yak-package.ps1`: build the combined Rhino + Grasshopper Yak package in `.artifacts/yak/`.
- `pwsh ./build-yak-package.ps1 -Push`: build and publish the Yak package to the configured server.
- `pwsh ./validate.ps1 <managed|native|perf|warnings|package|hosted-perf|all>`: run one validation lane and record
  what it actually exercised (`.artifacts/validate/`). A green managed run is **not** native, packaged,
  or measured acceptance — native tests skip without Rhino and benchmarks return early without
  `MOLEHILL_PERF`. See [`docs/validation-lanes.md`](docs/validation-lanes.md).
- `pwsh ./validate.ps1 hosted-perf`: the full-stack benchmarks inside a disposable Rhino, per stage and
  per analysis, against the committed `tests/perf-baselines/hosted-perf.json`. It fails on a regression
  of more than 20% **and** more than 25 ms. **Quote a performance change from this lane, not from a
  single trace.** Use `-UpdateBaseline` to lock in a deliberate change. Needs a shell that may spawn Rhino;
  otherwise see `-HostedResult` in the lane doc.

Close Rhino before rebuilding when possible; the Grasshopper build copies `MoleHill.gha` to `%AppData%\Grasshopper\Libraries\`, and Rhino can keep that file locked. Grasshopper builds a merged plugin at `src/MoleHill.Grasshopper/bin/Debug/net7.0/MoleHill.gha`, and the Rhino plugin output is `src/MoleHill.Rhino/bin/Debug/net7.0/MoleHill.Rhino.rhp`.

## Rhino Live Testing

This section describes the maintainer's setup: the `rhino-mcp` router is a local tool, not part of the
repository. Without it, test by hand in Rhino 8 and describe what you checked.

Follow [`docs/rhino-live-testing.md`](docs/rhino-live-testing.md) for native UI testing. The short
version: build with Rhino closed, `spawn_slot` a disposable Rhino through the `rhino-mcp` router, load
the exact `.rhp` with `Rhino.PlugIns.PlugIn.LoadPlugIn` and confirm it was not blocked, build the
scene and the selection from `run_csharp`, invoke the command with `run_command`, and assert on
document state via `run_csharp`/`list_objects`/`get_context`. `close_slot` the exact slot when done.
If desktop `spawn_slot` fails with Windows error 5, use `tools/rhino-live-client.py` through approved
unsandboxed shell execution first (§2 of the guide). Keep that client alive for spawn, test and close;
it owns the disposable Rhino and can close it. If host execution also blocks launch, have the user
start a dedicated test Rhino and run `MCPStart`, then call `list_slots` to adopt it. `MCPConnect`
configures Codex but does not establish listener startup. Leave user-started Rhino open and clean up
only test-created objects.

Screenshots are supporting evidence only: `get_viewport_image` shows the viewport, and Eto forms must
be captured from real `GetWindowRect` bounds filtered by the slot PID. Never `SendKeys` a workflow,
never use a COM-created hidden Rhino server or blind `/runscript`, and never terminate a broad set of
Rhino processes. If a capture is blank or bounds are unavailable, report it as unverified and request
manual confirmation rather than claiming either success or a bug.

## Yak Release Notes
- `build-yak-package.ps1` is the **only** packaging path. The Grasshopper project's local Yak target
  has been removed, not merely deprecated: it ran `yak spec --input MoleHill.gha`, so yak described the
  *Grasshopper* assembly and produced a Grasshopper-only package over an output folder holding just the
  `.gha`. That package looked publishable, and 0.14.3-beta shipped from it to the production server on
  2026-09-09. It installed cleanly, gave Grasshopper its components, and left Rhino's PlugInManager
  empty, because the archive contained no `.rhp`. This guidance already said to use the script; a note
  was not enough, so the target is gone.
- **A Yak version can never be overwritten.** A bad publish is permanent and can only be corrected by
  bumping `MoleHillVersion` in `Directory.Build.props` and publishing again, so verify before pushing.
  The script now opens the built archive and refuses to push unless it contains `MoleHill.Rhino.rhp`,
  `MoleHill.gha`, `MoleHill.Revit.gha`, `MoleHill.Core.dll`, `MoleHill.Interop.dll` and `manifest.yml` — staging the right
  files is not evidence the archive holds them.
- The script stages a combined package under `.artifacts/yak/MoleHill-<version>/` with both
  `MoleHill.Rhino.rhp`, `MoleHill.gha` and `MoleHill.Revit.gha` under `net7.0/` (the last is net8.0-windows
  and aborts its own load outside Rhino.Inside.Revit; see `src/MoleHill.Revit/README.md`).
- Source the release version from `Directory.Build.props` (`MoleHillVersion`). Keep prerelease tags short, for example `0.5.0-beta` instead of `0.5.0-beta.1`, because longer version strings make the Package Manager listing wrap awkwardly inside Rhino.
- Keep the Yak package id as `MoleHill`. Yak will warn that the Rhino content name `MoleHill.Rhino` does not match the package id; this is acceptable for the current combined package.
- Do not rename the Rhino assembly to `MoleHill` unless the package layout changes too. The Rhino and Grasshopper builds would then collide on `MoleHill.deps.json` and `MoleHill.runtimeconfig.json` inside the same Yak package.

## Coding Style & Naming Conventions
Use C# with 4-space indentation, file-scoped namespaces, and one type per file. Follow existing naming:
- `PascalCase` for types, methods, and properties.
- `camelCase` for locals and parameters.
- `_camelCase` for private fields.

- **Stage cache keys carry no position, and only build inputs are fingerprinted.** A modifier stage is keyed `modifier:{type}:{id}`; never put a card's index into a key or a fingerprint, or inserting a card above it re-runs everything below. A definition property no build reads (a label, a preview-only toggle, a result written back) is `[NotBuildInput]`. A card that cannot change the terrain yet says why through its descriptor's `InertReason` and is skipped. See `docs/architecture.md` → "An edit that cannot change the terrain rebuilds nothing".
- **Edge-key hashing**: a `Dictionary`/`HashSet` keyed by a packed edge key (`(min << 32) | max`) MUST be constructed with `IndexedMeshTools.EdgeKeyComparer.Instance`. The default `long` hash is `lo ^ hi`, which for adjacent mesh indices collapses nearly every edge into a handful of buckets and turns an O(n) pass into a quadratic scan — it cost 7 s of a 10 s remesh on a 180k-face terrain. Prefer the factories `IndexedMeshTools.CreateEdgeKeySet` / `CreateEdgeKeyMap`, which attach the comparer while leaving the capacity explicit; a `ulong`-packed key (including the 3x21-bit face keys in `MeshTopologyOperations`) uses `IndexedMeshTools.PackedKeyComparer.Instance`. `PackedEdgeKeyComparerGuardTests` scans `src/` and fails the build on a default-comparer `long`/`ulong` collection unless it is listed there as a spatial-cell key — cell keys are a different encoding and must NOT take the comparer. The same applies to per-vertex adjacency: prefer the flat CSR `MeshVertexAdjacency` over a dictionary of `List`/`HashSet` in any loop that rebuilds it per round.

- **Zone/area splitting:** construct face geometry on demand; do not retain an object for every
  terrain face. Index boundary intersections and map segments with face-owned parallel scratch,
  sorting candidates to preserve accumulation order. Clamp spatial queries to index extents.
  Classify through indexed rays with the original polygon predicate. Preserve insertion-order
  vertex lookup ties when compacting storage. Cut slots and output arrays still use linear memory;
  watertightness tests must reject single-use interior edges, not only edges used more than twice.

- **Analyses and annotations are separate content families.** An analysis *evaluates* the terrain (slope, elevation, cut/fill, earthworks, waterflow — the result is a measurement); an annotation *describes* it (contours, spot labels, callouts, sections — the result is drawing). They are peers, like modifiers/markers/objects: separate definition root, registry, type descriptor, JSON family, and collection on `TerrainDefinition`. Never add a member to one that only the other needs. The parameter vocabulary and the schema row builder are deliberately **not** separate: every family declares its card rows as `ParameterDescriptor<TDefinition>` and renders them through one generic `BuildSchemaRow`. The type parameter is what keeps the families apart — an analysis accessor cannot be handed an annotation — so they cannot be mixed and cannot drift. Annotations have **no** terrain-level visibility flag — an annotation is the drawing, so the per-card `IsEnabled` checkbox is the only control; `ShowAnalysisOutputs` governs analyses alone and must never gate annotation output. `ITerrainContentItem` is identity-only scaffolding, not a shared base. See `docs/architecture.md` → "Analysis vs annotation".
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
  Smooth's smoothing (whose **Height Protection** is how firmly those curves keep their height).
  "Constraint", "feature", "pinned" and "fixity" are
  retired from user-facing text — storage keys (`Constraints`, `BreaklineFixity`, `ConstraintFeather`)
  keep their names because they are JSON on disk. `ModifierVocabularyGuardTests` fails on a retired
  word in any modifier label, help or subtitle. Panel summaries (`GetCollapsedSummary`) use the row's
  label and full words, and show slopes in the user's unit. See `docs/architecture.md` → "Modifier vocabulary".
- **Generated text is sized and aligned by the annotation style — so author it accordingly.** Baking
  stamps the terrain's dimension style onto every generated `TextEntity`, and a dimension style owns
  *both* size and justification: the stamp resets the entity's own values to the style's. Height following
  the style is the design, so never fight it — text drawn at a multiple of the style height previews large
  and bakes at 1×, and preview and bake disagreeing is the one thing this pipeline does not do (express
  hierarchy with spacing and rules instead). Alignment is the opposite case, because a producer *places*
  text according to it — a right-aligned figure sits at its column's right edge — so `AddTextEntity`
  (`TerrainController.Output.cs`) reads the alignment off before the stamp and sets it back after. Found
  live: without it every generated label baked top-left however it previewed.
- **Output layer routing goes through `LayerRole`**: never hardcode or plumb a layer path for generated output, and never append a suffix to build one. `GeneratedRhinoObject.Role` is `required` and `LayerRoleTable.Path` is never null, so every producer names a destination and every destination resolves — that is what stops output baking onto Rhino's current layer. Appearance (colour, print width, linetype, annotation style, hatch) comes from the same role, so preview and bake cannot drift apart. See `docs/architecture.md` → "Output layer roles". Layers are **per terrain**: the shipped template's root is `MoleHill {terrain}`, resolved through `LayerRoleTable.Build(template, terrainName)`, so never assume a literal `MoleHill::` path, and never rename, copy or delete a terrain's layers by hand — rename/duplicate/delete go through `TerrainLayerRenamer`, `TerrainController.Duplicate.cs` and `TerrainLayerCleanup`. Survey import is decoupled: it writes to a layer tree named after the file, outside every terrain root.

Keep nullable annotations intentional: `MoleHill.*` projects have nullable enabled, while `TriangleNet` does not. Keep reusable computation in `MoleHill.Core`, Grasshopper-specific component and conversion code in `MoleHill.Grasshopper`, and Rhino command/panel/document workflows in `MoleHill.Rhino`.

## Object placement convention

Plant/Orient bases belong to geometry (`ObjectPlacementReference` custom user data), independently of
card ownership. Never re-infer an already known base from tilted geometry. Bake keeps placement live;
Release keeps the pose and excludes watched-layer matches. Solve absolute poses, verify geometry and
base fingerprints before applying a delta, and retain history on failed solves/restoration. External
transforms conjugate history; plugin placement/restoration uses the scoped left-multiply path. See
`docs/architecture.md` → Plant and Orient object placement.

## Testing Guidelines
Use xUnit test projects under `tests/` (`MoleHill.Core.Tests`, `MoleHill.Grasshopper.Tests`, `MoleHill.Rhino.Tests`). Name files `<ClassName>Tests.cs` and test methods `MethodName_Scenario_ExpectedResult`. The Rhino tests link `Model/`, `Registry/` and most of `Services/` as source; tests needing Rhino's native runtime use `[RhinoNativeFact]` and skip where it is unavailable, so a green run there does not mean they executed. Prioritize geometry edge cases (collinearity, duplicate points, breakline intersections, tolerance boundaries), grading and slope regressions, and smoke tests for Grasshopper component behavior.

## Commit & Pull Request Guidelines
Use short, imperative commit subjects consistent with recent history (examples: `Add Rhino plugin and retaining wall workflows`, `Preserve remesh edges and planar smoothing`). Keep commits focused and logically grouped.

For PRs, include:
- a concise summary of behavior changes,
- linked issue(s),
- validation steps with the exact build/test commands used,
- screenshots for Grasshopper UI/icon changes and Rhino panel or command workflow changes.
