# Add Geometry

Adds extra points and breaklines to an existing terrain, without baking anything.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Terrain ‣ Add Geometry

    Nickname
    :   `AddGeometry`

    Panel
    :   Modifiers ‣ Add ‣ Add Geometry. See [Add Geometry](../modifiers/add-geometry.md).

![Add Geometry with a terrain mesh, a point list and one breakline curve; the Added Vertices count is shown in a Panel.](../images/grasshopper/add-geometry-canvas.webp){ .screenshot }

## Usage

1. Wire the existing **Terrain**, or a **Mesh**: a triangle mesh with one height per point in plan.
2. Wire **Points** and/or **Breaklines**: the survey points and hard edges to add.
3. Optionally wire a closed **Boundary** to rebuild the mesh to a new footprint.

What happens to the existing terrain depends on what you wire:

- **Terrain, no Boundary**: only the triangles the new geometry touches change. The Terrain's breaklines,
  outline and holes stay as they are, and points outside it are ignored with a warning.
- **Boundary**: everything is triangulated again inside the closed boundary curves. Use it to extend a
  terrain. A Terrain's own breaklines stay as edges.
- **Mesh only**: everything is triangulated again and the result fills the convex outline of everything,
  including holes. Wire a **Terrain** or a **Boundary** to avoid that.

Heights come from the geometry: a point keeps its own Z and a breakline keeps the Z along the curve.

If you wire a **Terrain**, the breaklines you add join the Terrain's own on the **Terrain** output.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Existing 2.5D triangle mesh. Optional when a Terrain is wired; when both are, this mesh is used. |
| Points | `P` | Point | List | | Additional survey points. Optional. |
| Breaklines | `B` | Curve | List | | Additional hard breakline or contour curves. Optional. |
| Tolerance | `T` | Number | Item | 0 | XY tolerance. 0 uses the document tolerance. Optional. |
| Terrain | `Tn` | Terrain | Item | | Optional typed Terrain. Its breaklines, outline and holes are kept, and its metadata is carried to the **Terrain** output. |
| Boundary | `D` | Curve | List | | Optional closed boundary curves. The mesh is rebuilt to this footprint. |

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Mesh | `M` | Mesh | Item | Mesh including the added geometry. |
| Added Vertices | `V` | Integer | Item | Number of vertices added. |
| Terrain | `Tn` | Terrain | Item | Terrain-aware output, when a Terrain was supplied. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| MoleHill requires model units. | Error | Set the Rhino document units to a real length unit. |
| Supply a Mesh or a Terrain. | Warning | Neither input is wired. |
| ... added point(s) lie outside the Terrain and were ignored. | Warning | Wire a **Boundary** to extend the terrain over them. |
| Could not add the geometry to this Terrain: ... | Error | The new geometry could not be fitted into the existing triangles. Clean up overlapping or crossing breaklines, or wire a **Boundary** to rebuild. |
| Could not tessellate a breakline; skipped. | Warning | A curve could not be turned into a polyline. It is left out. |
| Added geometry leaves fewer than three unique points. | Error | After merging duplicates there is not enough to triangulate. |
| Add Geometry triangulation failed. (or the triangulator's own message) | Error | The constrained triangulation failed. Try fewer or cleaner breaklines, and check the **Tolerance**. |

## Tips

- With a **Terrain** wired, the component works like the panel's Add Geometry card. A new breakline sets the
  height of existing vertices it passes through, except on walls and on the Terrain's own breaklines.
- With a bare **Mesh** or a **Boundary**, the whole mesh is triangulated again: the heights survive, but edges
  an earlier step made (a pad's crisp rim, a batter's toe) are not kept unless they are breaklines of the
  **Terrain**. Then add geometry *before* grading components in a graph.

## See also

- [TIN Surface](tin-surface.md)
- [Add Geometry card](../modifiers/add-geometry.md)
- [Grasshopper overview](index.md)
