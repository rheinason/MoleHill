# Cross-Sections

Cuts the terrain across a path at regular stations and lays the cuts out as a grid of small section drawings, the way a road or channel is documented.

!!! reference "Reference"
    Panel
    :   Annotation ‣ Add Annotation ‣ Cross-Sections

![The Cross-Sections card with one path, Station Interval 10, Section Width 30 and Plan Annotation open.](../images/annotation/cross-sections-card.webp){ .screenshot }
![Plan view with station cut lines across the terrain and a grid of cross-section drawings titled by station.](../images/annotation/cross-sections-plan.webp){ .screenshot }

## Usage

1. Draw the alignment (the centre line) as a curve.
2. Add a **Cross-Sections** card and assign the curve to **Paths**. Until then the card says "Needs a curve to cut across".
3. Set **Station Interval** (distance between cuts along the alignment) and **Section Width** (the total width of each cut, centred on the alignment).
4. Rebuild. A perpendicular cut is made at every station and each is drawn as its own section, titled with its station.

## Properties

### On the card

Paths
:   Curves cut across at every **Station Interval**; **Section Width** is the total width of each cut.

Insertion Point
:   Where the laid-out drawings start. **Pick Point** to choose; clear it to place them beside the terrain.

Station Interval
:   Distance between cross-section stations along the alignment. Default 10 m.

Section Width
:   Total perpendicular width of each cut, centred on the alignment. Default 10 m.

Vertical Scale
:   Vertical scale relative to horizontal. 1 is true to shape. Affects the drawing only. Default 1; minimum 0.1.

### Plan Annotation

Closed by default.

Cut Lines
:   Draws the perpendicular cut polylines on the terrain at each station. Default on.

Station Labels
:   Marks the station beside each cut in plan. (This is the **Section Marks** row, which reads **Station Labels** on this card.) Default on.

### Section Annotation

Closed by default.

Section Title
:   Prints each section's station beneath it. Default on.

Distance Labels
:   Prints station distance text on each unrolled cross-section. Default on.

Elevation Labels
:   Labels real elevations up the left edge of each section. Default on.

Grid Lines
:   Draws horizontal grid lines on each cross-section. Default off.

Elevation Interval
:   Vertical spacing of the grid lines. 0 is automatic. Default 0.

Text Size
:   Read-only. The annotation style and its text height.

### Layout Overrides

Closed by default. The drawings are laid out in a grid; these rows override the automatic cell sizing.

Columns
:   Number of columns in the grid. Default 4.

Cell Width
:   Overrides the width of a grid cell. 0 is automatic. Default 0.

Cell Height
:   Overrides the height of a grid cell. 0 is automatic. Default 0.

### Comparison

Closed by default. **Compare To**, **Terrain**, **Geometry**, **Shade Cut / Fill** and **Also Draw** behave exactly as on [Section Cut](section-cut.md#comparison).

## Results

Alignments / Terrains / C-F
:   "A / B / C-D": alignments, available terrain profiles, and cut regions - fill regions from the last build. The tooltip gives the number of objects drawn.

The collapsed card shows the number of objects and the station interval, for example "128 objects · 10 every".

## Tips and limitations

- Choose a **Section Width** wider than the area you care about: each section is cut only that wide.
- Many stations mean many drawings. A long alignment with a 1 m **Station Interval** produces a very large sheet; raise the interval or use **Columns** to keep the grid compact.
- To see how a design departs from existing ground at every station, set **Compare To** to **Rhino Geometry** or **Another Terrain**.
- Where the section crosses a zone with a [build-up](../zones/index.md#build-ups), its layers are drawn as bands under the profile, each outlined and hatched with its own pattern and colour, on `Sections::Build-ups`. The key under the title names them. The pattern's spacing follows the layer's thickness, so thin layers stay readable; a higher **Vertical Exaggeration** makes them deeper.

## See also

- [Section Cut](section-cut.md)
- [Section Along Curve](section-along-curve.md)
- [Grade Path](../modifiers/grade-path.md)
