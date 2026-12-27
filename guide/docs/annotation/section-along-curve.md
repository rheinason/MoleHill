# Section Along Curve

Unrolls the terrain along a curve into a profile drawing: elevation against distance travelled, however much the curve bends. Use it for a road, a path or a wall line.

!!! reference "Reference"
    Panel
    :   Annotation ‣ Add Annotation ‣ Section Along Curve

![The Section Along Curve card with one path assigned and Vertical Scale 5.](../images/annotation/section-along-curve-card.webp){ .screenshot }
![Plan view of a curved path with two bends across the terrain and its unrolled profile drawn below.](../images/annotation/section-along-curve-plan.webp){ .screenshot }

## Usage

1. Draw the curve the profile should follow, from start to end.
2. Add a **Section Along Curve** card and assign the curve to **Path**. Until then the card says "Needs a curve to sample along".
3. Leave **Sample Interval** blank to sample as finely as the terrain, or type a distance.
4. Raise **Vertical Scale** if the relief is small compared with the length.
5. Rebuild.

Unlike [Section Cut](section-cut.md), which cuts along a straight line and draws the cut in place, this drawing follows the path's own length, so a curved route reads as one straight profile.

## Properties

### On the card

Path
:   Curves the terrain is sampled along. Elevation is read at every triangle edge the curve crosses and at every **Sample Interval**.

Insertion Point
:   Where the laid-out section is drawn. **Pick Point** to choose; clear it to place the drawing beside the terrain.

Sample Interval
:   Largest distance between elevation points along the curve. Every triangle edge the curve crosses is always read too, so a sharp crest or ditch between two samples is never cut off. The interval therefore only sets how closely a curved path is followed. Blank uses the terrain's Detail Size, shown greyed.

Vertical Scale
:   Vertical scale relative to horizontal. 1 is true to shape; 5 or 10 stretches elevations. Affects the drawing only. Default 1; minimum 0.1.

Section Marks
:   Marks the section in plan: A and A' at the ends of the path. Default on.

### Section Annotation

Closed by default.

Section Title
:   Prints a title beneath the section (its mark, A-A'). Default on.

Baseline
:   Draws the horizontal baseline (the zero-elevation reference) under the profile. Default on.

Distance Labels
:   Prints station distance text along the baseline. Default on.

Distance Interval
:   Spacing between distance labels. 0 is automatic, about a quarter of the total length. Default 0.

Elevation Labels
:   Labels real elevations up the left edge, one per elevation grid step. Default on.

Grid Lines
:   Draws horizontal grid lines at each elevation increment. Default on.

Elevation Interval
:   Vertical spacing of the horizontal grid lines. 0 is automatic. Default 0.

Text Size
:   Read-only. The annotation style and its text height.

### Comparison

Closed by default. **Compare To**, **Terrain**, **Geometry**, **Shade Cut / Fill** and **Also Draw** behave exactly as on [Section Cut](section-cut.md#comparison): the default compares against the **Original Terrain** with cut and fill shaded.

## Results

Curves / Terrains / C-F
:   "A / B / C-D": curves, available terrain profiles, and cut regions - fill regions from the last build. The tooltip gives the number of objects drawn.

## Tips and limitations

- A long path with a small **Sample Interval**, or over a very dense mesh, gives a heavy drawing.
- Where the path crosses a hole in the terrain, the profile has a gap.
- To compare a design against survey, set **Compare To** to **Rhino Geometry** and pick the survey mesh.
- The drawing is placed on the Sections layers like the other section types.
- Where the section crosses a zone with a [build-up](../zones/index.md#build-ups), its layers are drawn as bands under the profile, each outlined and hatched with its own pattern and colour, on `Sections::Build-ups`. The key under the title names them. The pattern's spacing follows the layer's thickness, so thin layers stay readable; a higher **Vertical Exaggeration** makes them deeper.

## See also

- [Section Cut](section-cut.md)
- [Cross-Sections](cross-sections.md)
- [Cut / Fill analysis](../analysis/cut-fill.md)
