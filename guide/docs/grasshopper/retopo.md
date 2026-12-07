# Retopo

Produces a quad-dominant mesh that follows the terrain's flow. The result is a plain mesh, not a Terrain.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Surface ‣ Retopo

    Nickname
    :   `Retopo`

    Panel
    :   Modifiers ‣ Add ‣ Retopo. See [Retopo](../modifiers/retopo.md).

![TIN Surface feeding Retopo with a breakline and Edge Length 2, above the mesh before (left) and the quad-dominant result (right).](../images/grasshopper/retopo-canvas.webp){ .screenshot }

## Usage

1. Wire a triangle **Mesh** and optionally **Constraints** (breaklines and boundaries to keep).
2. Set **Edge Length** (0 chooses one automatically).
3. Read the **Mesh**. Mostly quads, with some triangles where quads cannot fit.

Constraints keep only lines the incoming mesh already has as edges. A curve drawn across the mesh's
triangles is not cut in. Run it through [TIN Surface](tin-surface.md) or [Add Geometry](add-geometry.md)
first so its edges exist, then give Retopo the same curve. Curved constraints are divided at about the edge
length, so they are followed as closely as straight ones.

Retopo is a terminal step. It has no Terrain output, because downstream terrain components need a
triangle mesh with one height per point in plan.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Triangle mesh to retopologize. Required. |
| Constraints | `C` | Curve | List | | Breaklines and boundaries to preserve. They must already be edges of the mesh. Optional. |
| Edge Length | `E` | Number | Item | 0 | Target quad edge length. 0 = automatic. |
| Crease Angle | `A` | Number | Item | 30 | Crease detection angle in degrees. |
| Wall Face Slope | `W` | Number | Item | 70 | Slope in degrees above which faces are treated as walls and frozen. |

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Mesh | `M` | Mesh | Item | Quad-dominant retopologized mesh (terminal). |
| Quad Count | `Q` | Integer | Item | Number of generated quads. |
| Triangle Count | `T` | Integer | Item | Number of remaining triangles. |
| Warning | `W` | Text | Item | Retopology warning text. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Retopology failed. Output equals input mesh. (or the retopologiser's own message) | Warning | The input mesh passes through. Check the constraints. |
| Any non-empty warning text from the retopologiser | Warning | Also placed on the **Warning** output. |
| Could not discretise a constraint curve. Skipping. | Warning | One curve could not be turned into a polyline. The others are still used. |

## See also

- [Retopo card](../modifiers/retopo.md)
- [Remesh](remesh.md)
