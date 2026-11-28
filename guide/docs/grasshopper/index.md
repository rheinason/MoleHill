# Grasshopper

MoleHill ships a set of Grasshopper components for building and grading terrain procedurally. They
install with the same package as the Rhino plug-in, appear on a **MoleHill** tab, and use the same
terrain algorithms as the panel.

!!! reference "Reference"
    Tab
    :   MoleHill

    Sub-categories
    :   Terrain, Surface, Grading, Analysis (and, inside Rhino.Inside.Revit only, Revit)

    Requires
    :   The MoleHill package, Rhino 8 for Windows. **MoleHill Terrain Snapshot** also needs the MoleHill Rhino plug-in loaded.

<!-- shot: grasshopper/tab-overview | Grasshopper ribbon with the MoleHill tab selected, showing the Terrain, Surface, Grading and Analysis panels with their component icons -->

## How Grasshopper relates to the panel

The panel and the components are two front ends to the same terrain code, with different jobs.

- **The panel is a document.** A terrain lives in the Rhino file as a stack of cards. It rebuilds
  when its source geometry changes, and it can bake its result.
- **A component is a function.** It reads its inputs, produces outputs, and keeps no document state.
  Wire it to other Grasshopper components and it solves like any other.

The two meet in **[MoleHill Terrain Snapshot](terrain-snapshot.md)**, which reads a finished terrain
out of the panel into your graph. Everything else works on its own, with no terrain in the panel.

Not every card has a component. **Sculpt** is Rhino-only by design, because it records brush strokes.
**Displace**, the object scatter, the zones and every analysis and annotation except those listed
below have no component today. If you need one of those results in a graph, build it in the panel and
bring the terrain over with Snapshot.

Grasshopper components take slopes as **degrees** in plain number inputs. The panel shows slopes in
your chosen slope unit instead. The one exception is
[Balance Grade Pad](balance-grade-pad.md), whose slope inputs accept `25%`, `1:3` and other units
as text.

## The components

### Terrain

Exchange terrain with the panel and with ordinary Grasshopper geometry.

| Component | What it does |
|-----------|--------------|
| [MoleHill Terrain Snapshot](terrain-snapshot.md) | Reads the latest finished terrain from the Rhino panel. |
| [Construct Terrain](construct-terrain.md) | Packages a mesh, breaklines and zone outlines as MoleHill Terrain. |
| [Deconstruct Terrain](deconstruct-terrain.md) | Opens MoleHill Terrain back into a mesh, curves and zone data. |
| [Partition Terrain](partition-terrain.md) | Cuts one terrain along zone outlines into pieces that share exact seams. |
| [Add Geometry](add-geometry.md) | Adds points and breaklines to an existing mesh and rebuilds the TIN. |
| [Prepare Toposolid](prepare-toposolid.md) | Validates a terrain and reduces it to a point budget for Revit. |

### Surface

Build and reshape the terrain mesh.

| Component | What it does |
|-----------|--------------|
| [TIN Surface](tin-surface.md) | Builds a mesh from points and breaklines. |
| [Remesh](remesh.md) | Re-triangulates a mesh to a target edge length or quality. |
| [Mesh Smooth](mesh-smooth.md) | Smooths the mesh, optionally only inside boundaries. |
| [Mesh Simplify](mesh-simplify.md) | Reduces the vertex count within a deviation limit. |
| [Project To](project-to.md) | Blends the mesh vertically toward a target mesh. |
| [Retopo](retopo.md) | Produces a quad-dominant mesh. Its result is a plain mesh, not terrain. |

### Grading

Shape the ground to a design.

| Component | What it does |
|-----------|--------------|
| [Grade Pad](grade-pad.md) | Grades to a flat or angled pad with batters to daylight. |
| [Balance Grade Pad](balance-grade-pad.md) | Searches a height range for the pad level that balances cut and fill. |
| [Grade Path](grade-path.md) | Grades a road or path of a given width along a centerline. |
| [Grade Line](grade-line.md) | Grades away from a design line at width zero. |
| [Retaining Wall](retaining-wall.md) | Builds wall solids from rail pairs and inserts them into the terrain. |
| [In-Situ Stair](in-situ-stair.md) | Grades under a sloping surface and generates stair solids. |

### Analysis

| Component | What it does |
|-----------|--------------|
| [Slope Analysis](slope-analysis.md) | Colours a mesh by per-face slope. |
| [Mesh Areas](mesh-areas.md) | Cuts a mesh into one mesh per closed boundary. |
| [Mesh Collage](mesh-collage.md) | Colours a mesh, or flat areas, by area for planning views. |

### Revit

These two live on a separate **MoleHill ‣ Revit** tab that appears **only inside Rhino.Inside.Revit**
(Revit 2025 or later). They are not verified in a Revit host yet. See the notes on each page.

| Component | What it does |
|-----------|--------------|
| [Write Toposolids](write-toposolids.md) | Creates or updates Revit Toposolids from prepared terrain. |
| [Inspect Toposolids](inspect-toposolids.md) | Reads MoleHill identity and shape data back from Revit Toposolids. |

## The MoleHill Terrain data type

Most components exchange a **Terrain** value as well as plain meshes. A MoleHill Terrain is a small
bundle that travels along one wire:

- the final terrain mesh,
- its **breaklines**,
- its **zones** (named closed outlines, one tree branch each),
- a name, a stable key and a revision number,
- the model units it was built in, and the Project Base transform if the terrain has one,
- the build diagnostics.

A Terrain is an *open* type. It is not a locked editing session. It only carries information so that
a mesh does not lose its breaklines and zones when it passes through a chain of components.

Grade Pad, Balance Grade Pad, Grade Path, Grade Line, In-Situ Stair, Retaining Wall, Remesh, Mesh
Smooth, Add Geometry, Project To and Mesh Simplify all take an optional **Terrain** input and add a
**Terrain** output at the end of their ports. Wire a Terrain into one and its mesh is used, its
breaklines become the default Lock Curves, Breaklines or Constraints where the component has such an
input, and its metadata is carried to the output. The older **Mesh** ports are still there and still
work, so graphs saved before the Terrain type keep solving.

TIN Surface, Slope Analysis, Mesh Areas, Mesh Collage and Retopo work on plain meshes and have no
Terrain output. Retopo is deliberately terminal. Downstream terrain components need a triangle mesh
with one height per point, and a quad-dominant retopologised mesh is neither.

## Deconstruct, edit, construct

MoleHill does not try to be a closed editing system inside Grasshopper. The working pattern is:

1. **Deconstruct** the terrain into an ordinary mesh, curves and text.
2. **Edit** those with any Grasshopper components you like: move, join, cut, transform.
3. **Construct** a Terrain again from the result.

<!-- shot: grasshopper/deconstruct-edit-construct | Canvas with MoleHill Terrain Snapshot -> Deconstruct Terrain -> a Move component on the Breaklines wire -> Construct Terrain, groups labelled Deconstruct, Edit, Construct -->

Zones follow the same rule. Zone data rides along as region information and **never splits the
terrain by itself**. [Partition Terrain](partition-terrain.md) is the explicit step that turns zones
into separate pieces, so a definition can pass a terrain through untouched, partition it, or cut and
join it by hand.

Two example definitions ship in `examples/Grasshopper` in the MoleHill repository:

- `TerrainSnapshotBranches.gh` has two independent Terrain Snapshot branches feeding Deconstruct
  Terrain. Open it beside a Rhino file that contains completed MoleHill terrains.
- `ModifierRoutesInventory.gh` is an unwired inventory of the grading, surface, wall, stair and Retopo
  components, with their ports ready to connect.

## Messages, units and tolerance

- Every component refuses to solve when the Rhino document has no real **model units**, and shows
  the error *MoleHill requires model units. Set Rhino document units to a real length unit, then
  recompute.* Set **File ‣ Properties ‣ Units** and recompute.
- Lengths, areas and volumes are in model units, and the document's absolute tolerance is the working
  tolerance unless a component has its own **Tolerance** input.
- Mesh inputs may contain quads and duplicate vertices. Components convert quads to triangles, join
  coincident vertices and drop unused vertices and degenerate faces before working. Mesh outputs are
  therefore a cleaned copy and do not keep the input's vertex and face numbering. **Slope Analysis**
  is the exception: it reads the mesh as given, because its per-face output must line up with your
  faces.
- Messages that need your attention appear as orange (warning) or red (error) balloons on the
  component. Each component page lists the ones it can raise.

## See also

- [Interface](../interface/index.md): the panel these components mirror.
- [Modifiers](../modifiers/index.md): the cards behind the grading and surface components.
- [Zones](../zones/index.md): the regions that a Terrain carries and Partition Terrain cuts.
- [Troubleshooting](../troubleshooting/index.md): if the MoleHill tab does not appear.
