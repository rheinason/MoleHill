# Mesh Collage

Colours areas for planning drawings. Without a mesh it draws flat coloured areas; with a mesh it colours the terrain by area.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Analysis ‣ Mesh Collage

    Nickname
    :   `Collage`

    Panel
    :   No direct equivalent. Compare [Zones](../zones/index.md).

![Mesh Collage with three area curves and three colours: flat in 2D mode (left), and draped on a terrain mesh in 3D mode (right).](../images/grasshopper/mesh-collage-canvas.webp){ .screenshot }

## Usage

**2D planning mode.** Wire closed **Areas** only. Each area becomes a flat mesh at its curve's height
(the middle of the curve's height range).

**3D mode.** Also wire a **Mesh**. The terrain is cut along the areas and each face is coloured by
the area it falls in. Faces in no area take **Base Color**.

**Areas** is a priority order: later areas override earlier ones where they overlap. **Colors** gives one colour per area; if there are fewer colours than areas they cycle. With no colours, a built-in palette of eight (grass, paving, asphalt, gravel, dark green, sand, wood, water) is used.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Areas | `A` | Curve | List | | Closed boundary curves. Curve Z is the area's height. Order is priority. Required. |
| Colors | `C` | Colour | List | built-in palette | One colour per area; cycles if fewer. Optional. |
| Mesh | `M` | Mesh | Item | | Optional terrain mesh. With it, colours the terrain; without, makes flat areas at curve Z. |
| Base Color | `BC` | Colour | Item | grey (200, 200, 200) | Colour for terrain outside every area. Only used with a mesh. |

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Colored Mesh | `M` | Mesh | Item | The combined mesh coloured by area. |
| Area Meshes | `AM` | Mesh | List | One mesh per area, for baking to separate layers. |
| Heights | `H` | Number | List | Target height (Z) per area. |
| Face Counts | `F` | Integer | List | Number of faces per area. |
| Hatches | `H` | Geometry | List | A solid hatch per area, for 2D drawings. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Area curve is not closed. Skipping. | Warning | Close the curve. |
| Could not tessellate area curve. Skipping. | Warning | That curve is left out. |
| Could not triangulate area *n*. Skipping. | Warning | 2D mode could not fill that area. |
| No valid area curves. | Error | Every area was skipped. |
| Mesh contains quad faces. Only triangle meshes are supported. | Error | Triangulate the mesh first. |
| Collage split failed. (or the splitter's message) | Error | The cut failed in 3D mode. |

## Tips

- **Heights** is one number per area. In 2D mode it is the height the area is drawn at. In 3D mode the area
  takes the terrain's heights, and **Heights** is only the middle of its curve's own height range, not a
  terrain height.

## See also

- [Mesh Areas](mesh-areas.md)
- [Slope Analysis](slope-analysis.md)
