# In-Situ Stair

Grades the terrain to a sloping support surface and generates separate stair solids from a riser height.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Grading ‣ In-Situ Stair

    Nickname
    :   `InSituStair`

    Panel
    :   Modifiers ‣ Add ‣ In-Situ Stair. See [In-Situ Stair](../modifiers/in-situ-stair.md).

![In-Situ Stair with a terrain mesh and a sloped reference surface, its step counts and tread depths in Panels, above the stair it cut into the terrain.](../images/grasshopper/in-situ-stair-canvas.webp){ .screenshot }

## Usage

1. Wire the **Mesh** (or a **Terrain**) and a **Reference Surface**: a mesh, Brep, extrusion or surface
   that describes the stair run.
2. Set **Riser Height**. Tread depth is worked out from the surface's slope and this riser height.
3. Read **Stair Breps** and the graded **Mesh**.

The terrain is graded under the stair to a daylight **Slope Angle** (degrees), only within reach of the stair. The rest of the terrain passes through untouched.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Existing terrain mesh. Optional when a Terrain is supplied. |
| Reference Surface | `R` | Geometry | List | | Mesh, Brep, extrusion or surface describing the stair run. Required. |
| Riser Height | `H` | Number | Item | 0.15 m | Vertical rise per step. 0.15 metres in the document's units when empty. |
| Slope Angle | `S` | Number | Item | 33 | Daylight slope angle in degrees. |
| Max Distance | `D` | Number | Item | 0 | Maximum grading reach away from the stair. 0 = unlimited. |
| Terrain | `T` | Terrain | Item | | Optional typed Terrain input; metadata is carried to the **Terrain** output. |

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Mesh | `M` | Mesh | Item | Terrain mesh graded to the support surface beneath the stair. |
| Stair Breps | `B` | Brep | List | Generated stair solids that stay visible above the graded support surface. |
| Tread Depths | `Td` | Number | List | Tread depth for each interpreted stair surface. |
| Step Counts | `Sc` | Integer | List | Tread count for each interpreted stair surface. |
| Cut Volume | `Cv` | Number | Item | Total excavation volume. |
| Fill Volume | `Fv` | Number | Item | Total embankment volume. |
| Net Volume | `Nv` | Number | Item | Cut minus fill. Positive means net cut. |
| Warning | `W` | Text | Item | Surface interpretation or grading warning text. |
| Terrain | `T` | Terrain | Item | Terrain-aware stair output, when a Terrain was supplied. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Riser Height must be positive. | Error | Fix the value. |
| No usable reference surface geometry was supplied. | Error | The wired geometry cannot be read as a surface. |
| Could not derive an in-situ stair from the reference surface. (or a more specific reason) | Error | The surface is not a walkable slope MoleHill can read. |
| In-situ stair grading failed. (or the grader's message) | Error | Grading did not complete. |
| Surface or grading warnings, joined with " \| " | Warning | Also on the **Warning** output. |

## See also

- [In-Situ Stair card](../modifiers/in-situ-stair.md)
- [Grade Pad](grade-pad.md)
