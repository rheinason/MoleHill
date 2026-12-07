# Project To

Blends a terrain vertically toward a target 2.5D mesh, with optional boundaries and a feathered edge.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Surface ‣ Project To

    Nickname
    :   `ProjectTo`

    Panel
    :   Modifiers ‣ Add ‣ Project To. See [Project To](../modifiers/project-to.md).

![Project To with a terrain mesh, a flat target, one closed boundary, Strength 1 and Feather Distance 3; Changed Vertices is shown in a Panel.](../images/grasshopper/project-to-canvas.webp){ .screenshot }

## Usage

1. Wire the **Mesh** to change (or a **Terrain**) and the **Target** mesh.
2. Set **Strength**: 1 moves heights fully onto the target, 0 leaves them alone.
3. Optionally wire closed **Boundaries** so only the inside is affected, and a **Feather Distance** so
   the effect fades in over that distance inside each boundary. Nested boundaries form holes.

Only heights change. The mesh's plan layout is unchanged.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Input triangle terrain mesh. Optional when a Terrain is supplied. |
| Target | `T` | Mesh | Item | | Target 2.5D mesh. Required. |
| Strength | `S` | Number | Item | 1 | Blend strength from 0 to 1. Optional. |
| Feather Distance | `F` | Number | Item | 0 | Blend distance inside each boundary, in model units. Optional. |
| Boundaries | `B` | Curve | List | | Optional closed XY loops; nested loops form holes. |
| Terrain | `Tn` | Terrain | Item | | Optional typed Terrain input; its metadata is carried to the **Terrain** output. |

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Mesh | `M` | Mesh | Item | Projected mesh. |
| Changed Vertices | `C` | Integer | Item | Number of vertices whose height changed by more than the tolerance. |
| Terrain | `Tn` | Terrain | Item | Terrain-aware projected output when a Terrain was supplied. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Boundaries must be closed curves; skipped one input. | Warning | An open curve was ignored. |

## See also

- [Project To card](../modifiers/project-to.md)
