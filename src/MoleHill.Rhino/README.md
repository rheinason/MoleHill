# MoleHill.Rhino

The native Rhino plugin (`.rhp`): the dockable panel, the commands, the terrain definition model, and
the controller/build-service pipeline that turns a terrain definition into geometry in a document.

All Rhino API calls belong here (or in `MoleHill.Grasshopper`); reusable computation belongs in
`MoleHill.Core`. The rule is load-bearing rather than stylistic — Core is what the test suite can
exercise without a host.

Standalone Python experiments live in [`examples/Rhino/`](../../examples/Rhino/README.md),
including moving a curve control point's elevation relative to a reference point and slope.
They run independently of the compiled plugin.

Plant/Orient in the Objects tab retain an object-owned base through Bake, transforms, copies and
file saves. Heading and Scale replace prior adjustments; Show Base/Change Base inspect or correct
the footprint, and Release keeps the pose while stopping live control. See
[object placement](../../docs/architecture.md#rhino-plant-and-orient-object-placement).
A live placement is its own undo record, paired with the edit that caused it so one native Undo/Redo
steps over both; see [object placement](../../docs/architecture.md#rhino-plant-and-orient-object-placement).

`mhSlopeControlPoints` is the compiled control-point workflow: turn PointsOn and select control points,
or Ctrl+Shift-select polyline/polycurve segments, before or after starting the command. Pick a reference,
then move vertically to preview/pick the
slope or set `Slope` / `Units` and press Enter. It supports multiple grips on NURBS curves, polylines
and lines, or multiple sections, shows the edited curves and signed slopes live, and changes only
elevations. A selected section moves all its control points; neighbouring
endpoints follow shared vertices so the curve stays connected. A selected arc section becomes NURBS;
an adjoining section that cannot move its endpoint must be converted to NURBS first. Esc cancels;
Undo restores the edit. Closed/periodic seam points remain coupled. The slope is between control
point locations, not a tangent slope along the curve.

`mhExportWithGeoref` exports a selection at the saved real-world origin using Rhino's full installed
export-format list and the chosen writer's options. Rhino exports contain geometry and its required
block/layer definitions, without embedded bitmap tables, plug-in data, history or cached render meshes.
`mhCopyWithGeoref`, also on the export button's right-click, copies at the same real-world coordinates:
use ordinary Paste in the real-world file, or `mhImportWithGeoref` → Paste in a local project. Both
commands leave the source geometry in place. See [project-base coordinates](../../docs/project-base-georeference.md).

`mhMergeControlPoints` accepts preselected curve grips or individual picks in order, including
grips on separate curves. Choose `Mode` (`AtCenter`, `ByDistance`, `First`, `Last`), adjust `Distance`
in model units for ByDistance, inspect the green curve/movement preview, and press Enter to apply.
Esc cancels. ByDistance clusters selected points transitively in full 3D; First/Last use individual
pick order or Rhino's returned preselection order (which is not historical click order). This merges
locations without removing control points or joining curves. Invalid collapses cannot be accepted.
Supports NURBS curves, polylines and lines; convert other curve types to NURBS first.

## Folders

`mhScanToTerrain` takes a Z-up photogrammetry mesh or Rhino point cloud. Ground review starts
automatically. Compare sections, crop, exclude, restore or remove regions and optionally insert
selected wall rails. Create terrain makes the reviewed mesh a hidden Exact TIN source by ID.
Export curves opens separate extraction settings on the original scan. Run starts extraction.
Stop ends a run without closing the panel. Keep validates native building solids before adding
editable curves, spots and context Breps under a fresh `MoleHill {source}` layer root, in one group and one
command Undo. Ground mesh output is an opt-in check. Length/area defaults and accepted settings stay
physical across model-unit changes; ground slope accepts the user's slope units.

In **Export curves…**, **Building context** checks the scan for walls and separate roofs. Under
**Advanced → Buildings**, **Footprint hints** optionally reads a layer of closed polylines.
It starts on **Scan only** for every command. The outlines supply XY evidence only.

The inferred ground excludes raised objects and harmonically fills beneath them. Walls contribute
measured top/toe breaklines with supported straight/arc plans and separately fitted heights. Short
inferred links retain evidence attributes. Colour and geometry produce shared paved/soft interfaces and measured
kerb pairs or single road edges. Contours are fitted within soft areas when colour classification is
available. Building roof shapes are closed context Breps with explicit fit evidence and flagged
median-height extrusion fallbacks; they do not become terrain inputs. Tolerance is measured against
inferred ground. Scan recovery prunes redundant generated inputs and can continue past the preferred
300 contours, with a combined input cap per hectare of measured ground (500) and explicit residual/termination. Bounded isolated-noise
cleanup reports its displacement and the recovery also measures the original reference. See
[Scan to Terrain](../../docs/scan-to-terrain.md) for the workflow, classification contract, validation
figures and known limits.

| Folder | What lives there |
|---|---|
| [`Model/`](Model/README.md) | The persisted terrain definition: modifiers, zones, markers, objects, analyses, annotations |
| [`Registry/`](Registry/README.md) | Type descriptors and the parameter schema that drives every card |
| [`Services/`](Services/README.md) | `TerrainController` / `TerrainBuildService`, the runtime cache, output and layer routing |
| [`UI/`](UI/README.md) | The Eto.Forms panel, split across partials, and its reusable card/editor primitives |
| `Commands/` | `MoleHillPanel`, `MoleHillCreateTerrain` and the command services |
| `Toolbars/` | The `.rui` toolbar file; its button bitmaps are drawn by `generate-toolbar-icons.ps1` |
| `Resources/` | 16x16 panel tab and modifier badge icons, loaded via `PanelIcons.Load()` |

## Before changing the build pipeline

- [docs/build-result-ownership.md](../../docs/build-result-ownership.md) — who owns which geometry, and
  which disposal paths currently have no endpoint. A worker cache borrows most of what it holds.
- [docs/architecture.md](../../docs/architecture.md) — output layer roles, preview vs bake, analysis vs
  annotation, document schema compatibility.
- [docs/rhino-live-testing.md](../../docs/rhino-live-testing.md) — how to test the panel for real. Close
  Rhino before rebuilding: it locks the `.rhp`.

State is persisted as JSON in the `.3dm` via WriteDocument/ReadDocument. A document written by a newer
build is refused rather than silently rewritten — see the schema-compatibility section of the
architecture doc.
