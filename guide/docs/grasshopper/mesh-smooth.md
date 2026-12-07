# Mesh Smooth

Smooths the heights of a terrain mesh, over the whole interior or only inside closed boundaries, while breaklines resist.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Surface ‣ Mesh Smooth

    Nickname
    :   `Smooth`

    Panel
    :   Modifiers ‣ Add ‣ Smooth. See [Smooth](../modifiers/smooth.md).

![Mesh Smooth with a circular boundary, Iterations 5, Strength 0.6 and a breakline, above the rough terrain before (left) and after (right).](../images/grasshopper/mesh-smooth-canvas.webp){ .screenshot }

## Usage

1. Wire the **Mesh** (or a **Terrain**).
2. Choose **Iterations** and **Strength**.
3. Optionally wire closed **Boundaries** to limit smoothing to those areas, and **Breaklines** to
   protect ridges and edges.

Without **Boundaries** the whole interior is smoothed with a single strength: the first value of
**Strength**, or 0.5 if it is empty. With boundaries you give one strength per boundary (the last one
repeats if the list is shorter), so different regions can be smoothed by different amounts.

Smoothing moves heights only. The mesh's outline and connectivity do not change. If you wire a
Terrain and leave **Breaklines** empty, the Terrain's own breaklines are used.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Triangle mesh to smooth. Optional when a Terrain is supplied. |
| Boundaries | `B` | Curve | List | | Closed curves defining regions to smooth. Leave empty to smooth the whole interior. |
| Iterations | `I` | Integer | Item | 3 | Number of smoothing passes. 0 or less returns the mesh unchanged. |
| Strength | `S` | Number | List | | Smoothing strength from 0 to 1. With boundaries, one value per boundary. Without, the first value sets the global strength (0.5 if empty). |
| Breaklines | `BL` | Curve | List | | Curves along ridges or edges whose vertices should resist smoothing. |
| Fixity | `F` | Number | Item | 1 | How fixed breakline vertices are: 0 is free, 1 is fully fixed. |
| Terrain | `T` | Terrain | Item | | Optional typed Terrain input; its metadata is carried to the **Terrain** output. |

Boundaries, Strength, Breaklines and Fixity are optional.

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Mesh | `M` | Mesh | Item | Smoothed mesh. |
| Terrain | `T` | Terrain | Item | Terrain-aware smoothed output when a Terrain was supplied. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Input mesh has no faces. | Warning | The mesh is empty. |
| Input mesh is already invalid (likely degenerate faces from triangulation). Smoothing will not fix this. | Warning | Rhino reports the mesh as invalid. Clean it first, for example with [Remesh](remesh.md). |
| No valid boundary curves. Curves must be closed. | Warning | Boundaries were wired but none was closed. The mesh passes through unchanged. |

## Tips

- This component corresponds to the card's **Smooth** mode. The card's **Round Creases** mode has no
  component.
- Raise **Iterations** for more smoothing; raise **Strength** for a stronger pass each time.

## See also

- [Smooth card](../modifiers/smooth.md)
- [Remesh](remesh.md)
