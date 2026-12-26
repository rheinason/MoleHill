# mhScanToTerrain

Review the ground in a drone mesh or point cloud and create a MoleHill terrain. You can also export contours, spot heights, area outlines, walls, kerbs and buildings.

!!! reference "Reference"
    Command
    :   `mhScanToTerrain`

    Rhino toolbar button
    :   **Scan to Terrain** (Geometry tab)

    Related panel
    :   [Triangulate](../modifiers/triangulate.md) ‣ Additional Sources ‣ Exact TIN Mesh

![Ground review with a cross-section, correction tools and one accepted wall pair.](../images/commands/scan-ground-review.webp){ .screenshot }

## Usage

1. At **Select a scan mesh or point cloud (Z up)**, pick the source. It must be Z-up.
2. Ground review starts automatically. Switch **Show scan** on to compare the source with the shaded ground. Orange dots mark samples of **Inferred ground**. Move the slider to run a section across the site. The orange profile follows the scan top and the blue one follows the preview mesh. The height range adapts to each section.
3. Correct the ground where necessary. Optionally find and review wall pairs.
4. Press **Create terrain** or ++enter++ when ready. **Cancel** or ++esc++ exits without adding objects.

The new terrain reads a hidden copy of the reviewed mesh by object ID. The original scan stays in place. Subsequent changes to the scan do not rerun the review. Add your grading cards to the new terrain as usual. One Undo removes the terrain and its input mesh.

## Correct ground

Use a top view. Choose an action, draw at least three corners and press ++enter++ to close the region. Drawings are temporary. **Undo edit** removes the most recent region.

| Action | Effect |
|---|---|
| **Crop** | Keep only the site inside the region. Repeated crops keep the overlap. |
| **Exclude** | Cut out an area such as water. The opening stays empty. |
| **Keep ground** | Restore the scan top where usable observations exist, for example a terrace. |
| **Remove object** | Fill beneath a car or tree using surrounding ground. |

The last keep or remove action wins where regions overlap. Neither overrides a supplied ground return or brings back excluded ground. Edits follow raster samples. Check the preview for small gaps and narrow connections. Only the largest connected ground mesh is kept.

**Ground settings** contains **Raster cell (0 = automatic)**, **Ground spacing**, **Largest object width** and **Lower small standing objects**. The last option can also lower natural ledges and starts off. Press **Update** after changing a number. **Stop** interrupts preparation. Update runs ground review again and resets wall choices.

## Walls

Enable **Find wall pairs** after correcting the ground. Pick a pair from the list and use **Zoom**. The selected pair is yellow. Check against the source, especially around rock and water. **Use wall** inserts the two rails into the mesh. **Skip wall** removes their effect. All pairs start skipped. Changing the ground resets the choices.

## Export curves

**Export curves…** leaves the review and starts a separate extraction from the **original scan**. The review edits and wall choices do not carry over. Use this route when you want drawing objects and context instead of a terrain. Adjust settings and press **Run**. **Stop** ends a run. **Keep** or ++enter++ accepts a finished preview.

![The curve extraction panel with contours and building context over a scan.](../images/commands/scan-to-terrain-panel.webp){ .screenshot }

### Extraction settings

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
:   Leave **Footprint hints** on **Scan only** to find houses from roof shapes, straight walls and height changes. If you have closed building polylines aligned with the scan, choose their layer here. Layers named **Bygningar** appear first. Turn on **Building context** and press **Run**. The status reports matched footprints when there are matches. The layer choice resets when you start the command again.

    Hints can help separate neighbours under trees. Only the scan supplies heights. Check attached wings, roofs at the scan edge, red approximate roofs and yellow buildings before pressing **Keep**. Yellow means the scan does not say clearly whether it is a building, a tree or a bank; the status counts them as **to check**. The building solids record whether walls or a footprint hint supported each result and whether it came from a split.

    Adjust **Minimum footprint** (default 20 square metres), **Minimum height**, **Roof fitting tolerance**, **Minimum roof detail (0 = off)** and **Maximum roof faces** (12).

Walls and terrace edges
:   **Minimum height** (0.6 m) and **Minimum length** (3 m).

Paved and soft ground
:   **Preview classification samples**, **Minimum patch area** (10 square metres), **Excess green threshold** and **Maximum paving saturation**. They separate paving from soft ground by colour.

Kerbs and road edges
:   **Built-edge plan tolerance** (0.25 m), **Maximum bridge length (0 = off)**, **Road height tolerance**, **Minimum kerb height** (0.06 m) and **Maximum kerb height** (0.3 m).

Recovery details
:   **Natural-boundary plan tolerance** (0.5 m).

## Results

In curve extraction, Keep writes a fresh layer tree `MoleHill <source name>` (a numbered root if you run it again) in one group and one Undo step.

| Layer | Contents |
|---|---|
| `Input::Contours`, `Input::Spots` | Fitted ground contours and spot heights |
| `Input::Breaklines` | Paved outlines and recovered creases |
| `Input::Walls`, `Input::Walls::Kerbs` | Paired top and toe rails for a Retaining Wall card |
| `Input::Boundary` | Outer and inner loops of the ground found |
| `Input::Zones::Paved`, `::Soft` | Flat hatches of paved and soft areas, as zone input |
| `Context::Buildings`, `Context::Soft outlines`, `Context::Ground check` | Building solids, soft area outlines, optional check mesh |
| `Context::Buildings to check` | The yellow buildings. Move the real ones to `Context::Buildings` and delete the rest |

The command line reports buildings, walls, kerb stretches, contours and spots. The source stays in place.

## Tips and limitations

- Accuracy is measured on the ground MoleHill inferred, not on surveyed ground. Ground under buildings and trees is excluded. It is not a survey certificate.
- Red roofs in the preview are approximate fallbacks. Check them before use. Buildings are context, never terrain input.
- A very large building built into a slope can be taken for ground: no building is drawn, and its roof ends up in the terrain. Look for these in the preview before pressing **Keep**.
- Walls and kerbs need measured evidence in the scan; uncertain candidates are omitted.
- Output goes where the terrain of the same name already looks, so point a Retaining Wall card at `Input::Walls`, and a second one at the kerbs layer if you want kerbs.

## See also

- [mhTerrainToCurves](mhterraintocurves.md)
- [Triangulate](../modifiers/triangulate.md)
- [Retaining Wall](../modifiers/retaining-wall.md)
