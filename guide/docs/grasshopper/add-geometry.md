# Add Geometry

Adds extra points and breaklines to an existing terrain mesh and rebuilds one constrained triangulation, without baking anything.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Terrain ‣ Add Geometry

    Nickname
    :   `AddGeometry`

    Panel
    :   Modifiers ‣ Add ‣ Add Geometry. See [Add Geometry](../modifiers/add-geometry.md).

![Add Geometry with a terrain mesh, a point list and one breakline curve; the Added Vertices count is shown in a Panel.](../images/grasshopper/add-geometry-canvas.webp){ .screenshot }

## Usage

1. Wire the existing **Mesh**. A triangle mesh with one height per point in plan.
2. Wire **Points** and/or **Breaklines**: the survey points and hard edges to add.
3. Optionally wire a closed **Boundary** to set the footprint of the rebuilt terrain.

The mesh's own vertices, the added points and the stations along the breaklines are merged and
triangulated again as one constrained mesh. The breaklines stay as edges. Without a **Boundary** the
result fills the convex outline of everything. With one, the closed boundary curves define the
footprint.

Heights come from the geometry: a point keeps its own Z and a breakline keeps the Z along the curve.

If you wire a **Terrain**, the breaklines you add join the Terrain's own on the **Terrain** output.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Existing 2.5D triangle mesh. |
| Points | `P` | Point | List | | Additional survey points. Optional. |
| Breaklines | `B` | Curve | List | | Additional hard breakline or contour curves. Optional. |
| Tolerance | `T` | Number | Item | 0 | XY tolerance. 0 uses the document tolerance. Optional. |
| Terrain | `Tn` | Terrain | Item | | Optional typed Terrain input. Its metadata is carried to the **Terrain** output. |
| Boundary | `D` | Curve | List | | Optional closed boundary curves defining the footprint of the rebuilt mesh. |

!!! note
    **Mesh** is not marked optional on this component. Wire the mesh even when you also wire a
    **Terrain**. Take it from [Deconstruct Terrain](deconstruct-terrain.md) if you only have a Terrain.

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Mesh | `M` | Mesh | Item | Rebuilt mesh including the added geometry. |
| Added Vertices | `V` | Integer | Item | Number of unique added points and breakline stations. |
| Terrain | `Tn` | Terrain | Item | Terrain-aware output, when a Terrain was supplied. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| MoleHill requires model units. | Error | Set the Rhino document units to a real length unit. |
| Could not tessellate a breakline; skipped. | Warning | A curve could not be turned into a polyline. It is left out. |
| Added geometry leaves fewer than three unique points. | Error | After merging duplicates there is not enough to triangulate. |
| Add Geometry triangulation failed. (or the triangulator's own message) | Error | The constrained triangulation failed. Try fewer or cleaner breaklines, and check the **Tolerance**. |

## Tips

- This component never changes the heights of existing vertices. It only adds.
- The panel's Add Geometry card works on terrain that is already graded and carries extra rules for
  walls and held points. This component rebuilds the mesh from scratch, so add geometry *before* grading
  components in a graph.
<!-- verify: the panel Add Geometry card's behaviour on graded terrain versus this component's full rebuild; the claim "add before grading" is guidance from the component's design (it rebuilds the whole TIN), not stated in code -->

## See also

- [TIN Surface](tin-surface.md)
- [Add Geometry card](../modifiers/add-geometry.md)
- [Grasshopper overview](index.md)
