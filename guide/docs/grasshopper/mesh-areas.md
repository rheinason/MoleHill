# Mesh Areas

Cuts a terrain mesh along closed boundary curves into one mesh per area, plus a remainder.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Analysis ‣ Mesh Areas

    Nickname
    :   `Areas`

    Panel
    :   Zones tab. See [Zones](../zones/index.md). For separate terrain pieces that keep their breaklines and share exact seams, use [Partition Terrain](partition-terrain.md).

![Mesh Areas splitting a terrain with two closed boundaries; the two area meshes are coloured against the remainder, and Face Counts is shown in a Panel.](../images/grasshopper/mesh-areas-canvas.webp){ .screenshot }

## Usage

1. Wire a **Mesh** and closed **Boundaries**.
2. Read **Area Meshes**, one mesh per boundary, and **Remainder**, the faces inside no boundary.

Each area is a separate mesh, so it can take its own material or be baked to its own layer.
**Max Area** and **Min Angle** optionally refine the triangles at the cut. Leave them at 0 for no refinement.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Terrain mesh. Required. |
| Boundaries | `B` | Curve | List | | Closed curves defining area boundaries. Required. |
| Max Area | `A` | Number | Item | 0 | Maximum triangle area for refinement. 0 = no constraint. |
| Min Angle | `N` | Number | Item | 0 | Minimum triangle angle in degrees for refinement. 0 = no constraint. |

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Area Meshes | `M` | Mesh | List | One mesh per boundary area. |
| Remainder | `R` | Mesh | Item | Faces not inside any area. |
| Face Counts | `F` | Integer | List | Number of faces per area. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Input mesh has no faces. | Warning | The mesh is empty. |
| Boundary curve is not closed. Skipping. | Warning | Close the curve. |
| Could not tessellate boundary curve. Skipping. | Warning | That curve is left out. |
| No valid boundary curves. | Error | Every boundary was skipped. |
| Mesh area split failed. (or the splitter's message) | Error | The cut could not be done. |
| any splitter note | Warning | The split finished with a note. |

## See also

- [Partition Terrain](partition-terrain.md)
- [Mesh Collage](mesh-collage.md)
