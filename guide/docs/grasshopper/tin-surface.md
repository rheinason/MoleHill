# TIN Surface

Builds a triangulated terrain mesh from survey points and breaklines. The mesh edges follow the breaklines exactly.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Surface ‣ TIN Surface

    Nickname
    :   `TIN`

    Panel
    :   Triangulate card. See [Triangulate](../modifiers/triangulate.md).

<!-- shot: grasshopper/tin-surface-canvas | TIN Surface fed by a point list and two breakline curves with Max Edge at 0; Mesh output previewed in the viewport and Face Count shown in a Panel -->

## Usage

1. Wire **Points** and/or **Breaklines**. One of the two is enough.
2. Optionally wire a closed **Boundary** to trim the outline.
3. Read the **Mesh** output.

The result is a pure constrained Delaunay triangulation. There is no quality refinement, so the mesh
uses only your points and the stations along your curves. For an even, well-shaped mesh send it on to
[Remesh](remesh.md).

Heights come from the geometry: each point keeps its own Z, and a breakline keeps the Z along the curve.
Points closer together than **Tolerance** in plan are merged. Two breaklines at different heights are
kept apart where they run side by side, so parallel retaining walls at different elevations survive.

## The border

A TIN built from scattered points would otherwise join the outermost points into a skin of long thin
triangles. Three controls remove these from the **border only**. Interior triangles are never touched:

- **Max Edge** sets the length above which a border triangle may be removed. 0 chooses a threshold
  automatically from the mesh's edge lengths. A negative value switches border clean-up off.
- **Max Angle** removes border triangles that have an angle at or above this value, among those with a long edge. 170 degrees is the default.
- **Slope Limit** removes border triangles at or above this slope. 0 ignores slope.

If you wire a **Boundary**, the mesh is trimmed to it. Without one, MoleHill may infer a broad
footprint from the open ends of the breaklines.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Points | `P` | Point | List | | Survey points. Optional if breaklines are provided. |
| Breaklines | `B` | Curve | List | | Breakline or contour curves. Mesh edges follow these exactly. Optional. |
| Boundary | `D` | Curve | List | | Optional closed terrain boundary. |
| Tolerance | `T` | Number | Item | 0 | XY merge tolerance. 0 uses the document tolerance. Optional. |
| Max Edge | `L` | Number | Item | 0 | Maximum triangle edge length at the border. 0 = remove outlier border triangles automatically. Negative = keep all triangles. |
| Max Angle | `A` | Number | Item | 170 | Maximum interior angle, in degrees, for a border triangle. Larger angles are removed. |
| Slope Limit | `S` | Number | Item | 0 | Maximum slope angle for border triangles, in degrees. 0 ignores slope. |

All inputs are optional, but at least one point or curve is needed to produce a mesh. With neither the
component simply produces nothing.

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Mesh | `M` | Mesh | Item | The triangulated mesh. |
| Edges | `E` | Line | List | Every mesh edge. |
| Naked Edges | `NE` | Line | List | The border (naked) edges. |
| Vertices | `V` | Point | List | The mesh vertices. |
| Face Count | `F` | Integer | Item | Number of triangular faces. |

The output is a plain mesh. To carry it on as a MoleHill Terrain with its breaklines, wire it into
[Construct Terrain](construct-terrain.md).

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| MoleHill requires model units. Set Rhino document units to a real length unit, then recompute. | Error | Set **File ‣ Properties ‣ Units**. |
| Could not tessellate a breakline curve. Skipping. | Warning | A curve could not be turned into a polyline and is left out. |
| *n* duplicate points merged. | Remark | Points closer than **Tolerance** were merged into one. |
| TIN input: *n* spot points, *n* curves, *n* constraint vertices, *n* unique vertices; tolerance *t*; direct polylines *a*/*b* (*c* source vertices). | Remark | A summary of what went in. |
| Only *n* unique point(s) after deduplication (need 3+). Input: … Try reducing the tolerance (currently *t*). | Error | Fewer than three distinct points remain. Wire more points, or lower **Tolerance**. |
| Triangulation failed. (or the triangulator's own message) | Error | The mesh could not be built even after input clean-up. |
| Triangulation produced an invalid mesh. | Warning or error | The result failed Rhino's validity check. |
| Automatic input cleanup retry succeeded: … | Warning | The first attempt failed, so MoleHill removed problem input and retried. Check which input was changed. |
| Automatic input cleanup made no safe changes: … / reduced the dataset below three usable vertices: … / retry failed: … | Warning, after an error | Clean-up could not rescue the build. |
| (a message about invalid points) | Warning | Some points were not finite numbers and were skipped. |

## Tips

- The component remembers its merged input while the points, curves and tolerance stay the same, so
  changing only **Max Edge**, **Max Angle** or **Slope Limit** skips that merging step.
- For the panel's full set of sources (a TIN mesh, a DEM, field codes) use the
  [Triangulate](../modifiers/triangulate.md) card.

## See also

- [Remesh](remesh.md)
- [Add Geometry](add-geometry.md)
- [Triangulate](../modifiers/triangulate.md)
