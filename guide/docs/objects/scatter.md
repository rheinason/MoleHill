# Scatter

Fills boundaries, or lines curves, with instances of one or more blocks, placed on the terrain surface.

!!! reference "Reference"
    Panel
    :   Objects ‣ Add Object ‣ Scatter
    Command
    :   `mhExternalizeBlock` (link a block to its own file), `mhUpdateAllLinkedBlocks` (refresh linked blocks)

![Scatter card with Distribution and Block Mix open, three tree blocks mixed, Count 100, and the Results rows showing 100 placed.](../images/objects/scatter-card.webp){ .screenshot }

Unlike [Plant](plant.md) and [Orient](orient.md), Scatter does not move your objects. It creates new block
instances, shows them as a preview in the viewport, and turns them into real Rhino blocks only when
you bake. Use it for trees, shrubs, rocks, street furniture along a path, or anything that repeats.

## Usage

Planting a region:

1. Draw closed boundary curves around the planting areas.
2. Choose **Add Object ‣ Scatter**. **Source** is **Within region** by default.
3. In **Boundaries**, assign the curves or their layers.
4. In **Block Mix**, click **Add**, tick the block definitions you want in the selector and confirm.
5. Set **Count**, or switch **Density Mode** to **Per Area** or **Min Spacing**. The preview updates
   as you drag.
6. When you are happy, click **Bake this scatter**.

Planting along a path:

1. Set **Source** to **Along curve** and assign open curves in **Curves**.
2. Choose **Density Mode**: **Count**, **Centre Spacing** or **Edge to Edge**.
3. With more than one block, choose **Random** or **Sequence** under **Order** in **Block Mix**.
4. Tick **Align to tangent** if blocks should face along the path.

## Properties

The card is divided into five sections. **Distribution** and **Block Mix** start open; **Placement**,
**Filters** and **Preview** start closed. A closed **Filters** section still names what is filtering,
for example "Setback, Slope", and a closed **Block Mix** shows how many blocks it holds.

### Distribution

Source
:   **Within region** fills inside closed boundaries. **Along curve** distributes along open curves.
    Changing it adjusts the density mode if the old one does not apply: **Per Area** becomes
    **Count** along a curve, and **Edge to Edge** becomes **Min Spacing** in a region.

Boundaries / Curves
:   The row is named after the **Source**: closed boundary curves, or open curves, and layers.
    In a region this row is hidden while **Use terrain zones** is on.

Use terrain zones
:   Plants into the chosen zones' resolved areas instead of drawn boundaries, including holes in a
    zone and the zone priority. Edges shared by two selected zones are not treated as borders, so
    planting runs across them. Region only.

Zones
:   Tick the [zones](../zones/index.md) to plant into. A disabled zone is listed as "(disabled)" and
    cannot be ticked. A note appears if a selected zone no longer exists, and "Add terrain zones
    first." if the terrain has none. Shown when **Use terrain zones** is on.

Pattern
:   How instances are arranged inside a region: **Random**, **Grid**, **Jittered Grid** or **Poisson**.
    Default **Random**. Region only.

Density Mode
:   Shown as segments. In a region: **Count**, **Per Area**, **Min Spacing**. Along a curve:
    **Count**, **Centre Spacing**, **Edge to Edge**. Default **Count**.

Density unit
:   Display unit for **Per Area**: **Plants / m²** (default), **Plants / 100 m²**,
    **Plants / hectare**, **Plants / square model unit**. It changes how the number is shown, not the
    planting density.

Per Area
:   Instances per unit area, shown in the **Density unit**. Default 0.1 per square model unit. Below
    it the card gives a gross-area estimate, "Gross-area estimate: N before filters", or "Build to
    estimate the planting area." before the first build.

Spacing
:   Minimum centre-to-centre distance between instances, for **Min Spacing** and **Centre Spacing**.
    Model length, default 1.

Edge Gap
:   Gap left between block footprints. Model length, default 0. **Edge to Edge** along a curve only.

Count
:   Total number of instances to scatter. Slider 1 to 1000, default 100.

Randomness
:   Along a curve, how far each instance may move along the curve: 0 is even, 1 is up to half a
    spacing step. Slider 0 to 1, default 0. Not shown for **Edge to Edge**.

### Block Mix

Order
:   Along a curve with more than one block. **Random**: each spot picks a block at random in
    proportion to the weights. **Sequence**: blocks take turns in the order listed, repeating. Drag
    a row by its grip to reorder, and untick a block to leave it out of the sequence. In a
    sequence the weights are hidden and ignored but kept, so switching back to **Random** restores them.

Blocks
:   The list of blocks, with a block count and an **Add** button that opens the block selector.
    Each row has an include checkbox, a thumbnail, the block name, a remove button and how many were
    placed. In **Random** each row also shows its share (for example "30% mix") and a weight slider
    with a typed box: double-click the number, type a ratio, and press ++enter++ (++esc++ cancels).
    Weights are relative, so 70 and 30 mean the same as 7 and 3. In **Sequence** each row shows
    its place in the cycle, or a dash if it is left out.

An empty mix shows "No blocks selected" and places nothing. A mix entry that points at source objects
rather than a named block definition (from an older document) is shown with its own **Objects** /
**Layers** picker and an "Include this source entry" checkbox.

### Placement

XY Jitter
:   Along a curve, random sideways offset of each instance. Model length, slider 0 to 5, default 0.

Align to tangent
:   Turns instances to follow the curve direction. Intended for **Along curve**.
    <!-- verify: the row has no visibility rule, so it also shows in Within region mode; confirm whether it has any effect there -->

Align to slope
:   Tilts instances to the terrain normal. Off, they stand upright (World Z). Default off.

Offset
:   Lifts instances along World Z, or sinks them when negative. Model length, default 0.

Rotate Min / Rotate Max
:   Range of random rotation, 0 to 360 degrees. Defaults 0 and 0.

Scale Min / Scale Max
:   Range of random uniform scale, 0.25 to 2 on the slider. Defaults 1 and 1.

Seed
:   Whole number that fixes the random choices. Default 0. The same seed always scatters the same way.

### Filters

Filters remove samples. They do not refill the count, so you can end up with fewer instances than
**Count** asks for.

Exclusions
:   Closed curves and layers to keep empty. Region only.

Exclusion clearance
:   Extra distance kept clear around every exclusion. Model length, default 0. Region only.

Boundary setback
:   Distance kept empty inside the boundary. Model length, default 0. Region only.

Boundary feather
:   Width over which planting rises from empty to full density after the setback. Model length,
    default 0. Region only.

Keep whole blocks inside
:   Keeps the whole block within the boundary in plan, not only its insertion point. It checks the
    block's bounds after rotation, scale, tilt and offset, and respects holes, exclusions and
    setbacks. Blocks that do not fit are dropped rather than replaced. Default off. Region only.

Slope filter
:   Only places instances where the terrain is inside the range below. Default off.

Slope Min / Slope Max
:   Flattest and steepest terrain that still gets an instance. Shown and typed in your slope unit
    (for example `15%` or `1:4`). Defaults 0 and 90 degrees. Shown when **Slope filter** is on.

Elevation filter
:   Only places instances inside the elevation range below. Default off.

Elevation Min / Elevation Max
:   Lowest and highest terrain elevation that gets an instance. Model length. Both default to 0, so
    set them when you switch the filter on. Shown when **Elevation filter** is on.

### Preview

Preview
:   How the scatter draws while you edit. Bake always produces every instance.

    - **Point cloud**: a point per instance.
    - **Shape points**: points shaped like the block (default).
    - **Bounding boxes**: one box per instance.
    - **Real (capped)**: real block geometry, up to **Preview Cap**.
    - **Enscape / native blocks (experimental)**: temporary document instances up to **Preview
      Cap**, so renderers that only see document objects can show them.
      <!-- verify: this preview has not been checked inside Enscape (CHANGELOG known limitation) -->

Preview Cap
:   Maximum instances drawn in live preview. 0 means no cap. Default 2000.

## Results

Placed
:   What the last completed build placed, for example "Requested 100 · 130 samples → 87 placed". Before
    a build it reads "Build to update quantities".

Removed
:   Why samples were dropped before placement, as counts: outside region, exclusions, setback,
    feathered, terrain misses, slope, elevation and whole-block fit.

Show rejected samples
:   A checkbox that appears when some samples were rejected. It marks the rejected spots in the
    viewport and changes nothing else.
    <!-- verify: CHANGELOG calls this "Show Issues" but the Scatter card labels the checkbox "Show rejected samples" -->

Bake this scatter
:   Bakes this card's result and replaces the blocks it baked before, without touching the rest of the
    terrain.
    <!-- verify: the tooltip says "Replace Previous Bakes"; the Terrain Settings checkbox is "Replace Previously Baked" - confirm this is the one that governs replacement -->

For a quantity schedule, add a [Report Table](../annotation/report-table.md): its **Planting** section
lists the count and percentage per block, and
[`mhExportTerrainReport`](../commands/mhexportterrainreport.md) includes it in the CSV.

## Tips and limitations

- Work on **Shape points** and bake once at the end.
- Nested blocks (a block made of other blocks, such as a tree canopy) bake and render correctly.
- Scatter stays live until baked: change a boundary and the preview follows.
- A planting library kept in separate files can be linked with
  [`mhExternalizeBlock`](../commands/mhexternalizeblock.md) and refreshed everywhere with
  [`mhUpdateAllLinkedBlocks`](../commands/mhupdatealllinkedblocks.md).

## See also

- [Zones](../zones/index.md)
- [Report Table](../annotation/report-table.md)
- [Plant](plant.md), [Orient](orient.md)
