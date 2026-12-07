# mhScanToTerrain

Turns a drone or photogrammetry mesh, or a point cloud, into editable ground curves and building context: contours, spot heights, area outlines, walls, kerbs and buildings.

!!! reference "Reference"
    Command
    :   `mhScanToTerrain`

    Rhino toolbar button
    :   **Scan to Terrain** (Geometry tab)

    Related panel
    :   The output layers are the input layers a terrain of the same name reads; see [Triangulate](../modifiers/triangulate.md)

![The Scan to Terrain panel after a run on a drone scan, its status line reporting two buildings and the contours; the viewport previews the contours, a spot height and the buildings' context boxes.](../images/commands/scan-to-terrain-panel.webp){ .screenshot }

## Usage

1. At **Select a scan mesh or point cloud (Z up)**, pick the source. It must be Z-up.
2. The **Scan to Terrain** panel opens while the scan is read in the background. The prompt reads **Scan to Terrain — set up the panel and Run; Enter keeps a ready preview, Esc cancels**.
3. Set up the panel, then press **Run**. The views stay free to pan, zoom and rotate. **Stop** ends a run.
4. When a preview is ready, press **Keep** (or ++enter++). **Cancel** or ++esc++ discards everything.

All settings are on the panel; the command line takes only `Run`, `Stop` and `Keep`.

## The panel

Show source
:   Draws the source behind the preview. On by default.

Outputs
:   Tick what to write, each with a **Preview** box: **Walls and terrace edges**, **Paved and soft boundaries**, **Kerbs and paving edges**, **Building context** and **Ground check mesh** (off by default).

Horizontal contours and spot heights
:   **Contours and spots**, **Terrain accuracy** (default 0.25 m, converted to model units), **Contour interval** (0.5 m) and **Paved accuracy** (0.5 m). Contours are drawn only as many as the accuracy needs; spot heights are added where the ground still misses it.

Advanced
:   A collapsed section with the filters. Its groups are listed below.

Recovery inputs per hectare
:   A cap on contours and spots, default 500.

### Advanced

Ground
:   **Raster cell (0 = automatic)**, **Ground spacing**, **Largest object width**, **Initial height allowance**, **Maximum height allowance**, **Object margin**, **Minimum noise feature (0 = off)** and **Ground slope allowance**. The slope accepts your preferred slope unit and typed alternatives such as `60%`, `1:3` or `14deg`.

Buildings
:   **Minimum footprint** (default 20 square metres), **Minimum height**, **Roof fitting tolerance**, **Minimum roof detail (0 = off)** and **Maximum roof faces** (12).

Walls and terrace edges
:   **Minimum height** (0.6 m) and **Minimum length** (3 m).

Paved and soft ground
:   **Preview classification samples**, **Minimum patch area** (10 square metres), **Excess green threshold** and **Maximum paving saturation**. They separate paving from soft ground by colour.

Kerbs and road edges
:   **Built-edge plan tolerance** (0.25 m), **Maximum bridge length (0 = off)**, **Road height tolerance**, **Minimum kerb height** (0.06 m) and **Maximum kerb height** (0.3 m).

Recovery details
:   **Natural-boundary plan tolerance** (0.5 m).

## Results

Keep writes a fresh layer tree `Scan <source name>` (a numbered root if you run it again) in one group and one Undo step:

| Layer | Contents |
|---|---|
| `Input::Contours`, `Input::Spots` | Fitted ground contours and spot heights |
| `Input::Breaklines` | Paved outlines and recovered creases |
| `Input::Walls`, `Input::Walls::Kerbs` | Paired top and toe rails for a Retaining Wall card |
| `Input::Boundary` | Outer and inner loops of the ground found |
| `Input::Zones::Paved`, `::Soft` | Flat hatches of paved and soft areas, as zone input |
| `Context::Buildings`, `Context::Soft outlines`, `Context::Ground check` | Building solids, soft area outlines, optional check mesh |

The command line reports buildings, walls, kerb stretches, contours and spots. The source stays in place.

## Tips and limitations

- Accuracy is measured on the ground MoleHill inferred, not on surveyed ground. Ground under buildings and trees is excluded. It is not a survey certificate.
- Red roofs in the preview are approximate fallbacks. Check them before use. Buildings are context, never terrain input.
- Walls and kerbs need measured evidence in the scan; uncertain candidates are omitted.
- Output goes where the terrain of the same name already looks, so point a Retaining Wall card at `Input::Walls`, and a second one at the kerbs layer if you want kerbs.

## See also

- [mhTerrainToCurves](mhterraintocurves.md)
- [Triangulate](../modifiers/triangulate.md)
- [Retaining Wall](../modifiers/retaining-wall.md)
