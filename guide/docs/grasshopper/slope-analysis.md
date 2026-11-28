# Slope Analysis

Colours a mesh face by face according to its slope and reports the minimum, maximum and average.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Analysis ‣ Slope Analysis

    Nickname
    :   `Slope`

    Panel
    :   Analysis tab, the slope analysis. See [Analysis](../analysis/index.md).

<!-- shot: grasshopper/slope-analysis-canvas | Slope Analysis with a terrain mesh, Unit 1 (percent), Low 0 and High 0; green-to-red coloured mesh in the viewport and Min/Max/Average in Panels -->

## Usage

1. Wire a **Mesh**.
2. Choose the **Unit**: `0` ratio, `1` percent, `2` degrees, `3` promille.
3. Optionally set **Low** and **High**, the slope values that map to green and red. When **High** is 0 (or not above **Low**) it is chosen automatically from the data, so a few very steep faces do not wash out the colours.

Green is flat, yellow moderate and red steep. The coloured mesh has separate vertices per face, so each face shows one flat colour.

This is the one component that reads the mesh exactly as given, without joining vertices or splitting
quads, so **Slopes** lines up face for face with your input. The mesh must be triangles only.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Terrain mesh to analyse. Required. |
| Unit | `U` | Integer | Item | 1 | Slope unit: 0 ratio, 1 percent, 2 degrees, 3 promille. |
| Low | `L` | Number | Item | 0 | Low end of the colour range (green). |
| High | `H` | Number | Item | 0 | High end of the colour range (red). 0 = automatic from the data. |

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Colored Mesh | `M` | Mesh | Item | Mesh coloured by slope. |
| Slopes | `S` | Number | List | Per-face slope values, in the chosen unit. |
| Min | `Mn` | Number | Item | Minimum slope. |
| Max | `Mx` | Number | Item | Maximum slope. |
| Average | `Av` | Number | Item | Area-weighted average slope. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Mesh has no faces. | Warning | The mesh is empty. |
| Mesh contains quad faces. Only triangle meshes are supported. | Error | Triangulate the mesh first. |

## Tips

- A **Unit** outside 0 to 3 falls back to percent.
- Unlike the panel, the **Unit** here is a plain number input and not your slope-unit preference.

## See also

- [Analysis](../analysis/index.md)
