# Report Table

Draws the terrain's measured quantities into the model as a table, and keeps it up to date as the terrain changes.

!!! reference "Reference"
    Panel
    :   Annotation ‣ Add Annotation ‣ Report Table
    Command
    :   `mhExportTerrainReport` (writes the same report as a CSV file)

<!-- shot: annotation/report-table-card | Report Table card with Contents open: Terrain, Zone Schedule and Earthworks ticked, Appearance closed; panel crop -->
<!-- shot: annotation/report-table-plan | Plan view: terrain with two zones and an Earthworks analysis, the Report Table drawn beside it with a Terrain overview, a zone schedule with totals row and an Earthworks table, rules under headings -->

## Usage

1. Give the terrain something to report: add a [zone](../zones/index.md), or an Earthworks, Ponding or Catchments [analysis](../analysis/index.md). Until then the card says "Nothing measures this terrain yet".
2. Add a **Report Table** card on the **Annotations** tab.
3. Under **Contents**, tick the sections you want. A section appears only once the terrain has what it reports.
4. Optionally click **Pick Point** at **Insertion Point** to choose the table's top-left corner. Without one, the table is drawn beside the terrain.
5. Rebuild. The table is drawn as text and rules, one table per ticked section.

The table draws figures other parts of the build measured; it measures nothing itself. It is drawn after the zones and analyses, so a figure on the sheet is from the current design. Figures are in model units, and are the same as those `mhExportTerrainReport` writes to CSV.

## Properties

### On the card

Insertion Point
:   Top-left corner of the drawn table. **Pick Point** to pick it, or leave it to place itself beside the terrain.

### Contents

Open by default. A checkbox appears only when this terrain has something to report for it.

Terrain
:   Terrain name, the date the figures were measured, surface area and elevation range. Default on.

Zone Schedule
:   Area, levels, slope and earthwork per zone, with a totals row. Default on. Shown when the terrain has zones.

Earthworks
:   Cut, fill and net volume from each Earthworks analysis on this terrain. Default on.

Ponding
:   Pond count, impounded volume, depth and water area from each Ponding analysis. Default on.

Catchments
:   Basin and closed-depression counts from each Catchments analysis. Default on.

Gradient Compliance
:   Level area checked, the area over the limit and the steepest slope from each Gradient Compliance analysis, with the standard it was checked against. Default on.

Landforms
:   Plan area and share of each landform (ridge, valley, shoulder and the rest) from each Curvature analysis, with the landform size it was measured at. Default on.

Planting
:   Placed block and species counts and actual percentages from each enabled Scatter card. Default on.

### Appearance

Closed by default.

Units
:   **Percent** (default), **Promille**, **Ratio** or **Degrees**: the unit the drawn slope columns are written in. This belongs to the drawing and is stored with the terrain, unlike the slope unit you type into fields, which is a per-user preference.

Rules
:   Draws a rule under each heading row and below each table. Off leaves text only. Default on.

Column Gap
:   Space between columns, as a multiple of the text height, so the table stays proportioned when the annotation style is rescaled. Default 1.5; minimum 0.25.

Row Spacing
:   Line spacing, as a multiple of the text height. Default 1.8; minimum 1.

Color
:   Overrides the colour of the table. Unset draws it in the Report Table layer's colour.

Text Size
:   Read-only. The annotation style and its text height.

## Results

Drawn
:   "N table(s) · M row(s)" drawn by the last build, or "Nothing measured yet". A section that measured nothing is not drawn.

The collapsed card shows "N tables · M rows".

## Tips and limitations

- If every box under **Contents** is unticked, the card warns "Nothing is selected to report".
- Slopes in the table follow the card's **Units**; `mhExportTerrainReport` follows your own slope unit preference instead.
- The card's note reads "Figures come from the last build, in model units."

## See also

- [Earthworks](../analysis/earthworks.md)
- [Zones](../zones/index.md)
- [`mhExportTerrainReport`](../commands/mhexportterrainreport.md)
- [Legend](legend.md)
