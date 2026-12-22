# Mesh Simplify

Reduces the number of vertices in a terrain mesh while keeping the surface within a height deviation, and keeping chosen edges.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Surface ‣ Mesh Simplify

    Nickname
    :   `Simplify`

    Panel
    :   Modifiers ‣ Add ‣ Simplify. See [Simplify](../modifiers/simplify.md).

![Mesh Simplify in Maximum deviation mode at 0.05, with its Status in a Panel, above the mesh before (left) and after (right).](../images/grasshopper/mesh-simplify-canvas.webp){ .screenshot }

## Usage

1. Wire the **Mesh** (or a **Terrain**).
2. Set **Mode** to one of three texts and fill the matching input:

| Mode text contains | Behaviour | Uses |
|--------------------|-----------|------|
| anything else, such as `Maximum deviation` (default) | Remove vertices while no point moves vertically more than the limit | **Maximum Deviation** |
| `count`, such as `Target vertex count` | Reduce to about this many vertices | **Target Vertex Count** |
| `percentage`, such as `Retain percentage` | Keep this percentage of the used vertices | **Retain Percentage** |

3. Optionally wire **Required Edges**: straight curves whose endpoints sit on mesh vertices. Those edges survive.

If a Terrain is wired, its breaklines are kept as required edges wherever the mesh still carries them.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Triangle terrain mesh. Optional when a Terrain is supplied. |
| Mode | `Mo` | Text | Item | `Maximum deviation` | Maximum deviation, Target vertex count or Retain percentage. Optional. |
| Maximum Deviation | `D` | Number | Item | 0 | Maximum allowed vertical deviation in model units. Optional. |
| Target Vertex Count | `N` | Integer | Item | 0 | Target vertex count in count mode. Optional. |
| Required Edges | `E` | Curve | List | | Straight curves whose endpoints coincide with mesh vertices and must survive. |
| Retain Percentage | `P` | Number | Item | 50 | Percentage of used vertices to retain in percentage mode. Optional. |
| Terrain | `T` | Terrain | Item | | Optional typed Terrain input; its metadata is carried to the **Terrain** output. |

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Mesh | `M` | Mesh | Item | Simplified triangle mesh. |
| Maximum Deviation | `D` | Number | Item | Measured maximum deviation from the input. |
| Protected Vertices | `P` | Integer | Item | Number of vertices protected by required edges. |
| Status | `S` | Text | Item | Why simplification stopped, with a short explanation. |
| Terrain | `T` | Terrain | Item | Simplified Terrain. Breaklines that no longer lie on mesh edges are left off it. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Supply a Mesh or a Terrain. | Warning | Nothing is wired. |
| Required Edges must be straight curves whose endpoints are mesh vertices. | Warning | A curve was not a straight line and is skipped. |
| A Required Edge endpoint does not coincide with a mesh vertex; it was skipped. | Warning | Snap the curve ends to mesh vertices. |
| *n* Terrain breakline(s) do not lie fully on mesh edges; only the parts that do were kept, and they are left off the Terrain output. | Warning | The mesh was changed upstream, for example by Remesh. |
| Retain Percentage must be between 0 and 100. | Error | Fix the value. |

## See also

- [Simplify card](../modifiers/simplify.md)
- [Remesh](remesh.md)
