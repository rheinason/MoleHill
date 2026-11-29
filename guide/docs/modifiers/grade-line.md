# Grade Line

Batters the terrain away from a single design line, with no flat width: a ditch, a bund, a swale or a terrace edge.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add Modifier ‣ Grade Line

    Grasshopper
    :   Grade Line

![Grade Line card expanded with Separate Left and Right Slopes on, showing the four side slope rows.](../images/modifiers/grade-line-card.webp){ .screenshot }

## Usage

1. Draw a 3D curve. **Its Z is the finished elevation along the line.**
2. Add **Grade Line** and assign it under **Design Lines**.
3. Set **Fill Slope** and **Cut Slope**. Rebuild.

The terrain grades away from the line on both sides. Where the terrain already meets the line there is nothing to grade.

For a ditch with a steep back and a flat front, tick **Separate Left and Right Slopes** and set each side.

![Hillside with a section cut across the line, then the same view with the ditch graded, steep on one side and flat on the other, and the section showing the cut.](../images/modifiers/grade-line-before-after.webp){ .screenshot }

## Properties

Design Lines
:   Curves; accept Rhino object picks and layers. Curve Z is the finished elevation along the line; the terrain grades away from it.

Fill Slope
:   Fill slope, used where terrain sits below the line. This is the main slope; the cut slope inherits it unless overridden. Default 33 degrees (about 65% or 1:1.5).

Cut Slope
:   Cut slope override, used where terrain sits above the line. Blank inherits **Fill Slope**.

Max Distance
:   Maximum grading reach away from the line, model units. `0` (default) means unlimited.

Grade Through Breaklines
:   Off (default): breaklines and graded edges from cards above are lines this grade may not cross. On: it regrades across them, and the parts it regraded are dropped.

Separate Left and Right Slopes
:   Off (default): both sides use the shared slopes. On: each side of the line takes its own cut and fill slope. Left and right are as seen looking from the start of the line toward its end. A blank side slope inherits the shared one.

Left Cut Slope, Left Fill Slope, Right Cut Slope, Right Fill Slope
:   *(Separate Left and Right Slopes on.)* The cut and fill slope on each side. Blank inherits the shared cut slope (or fill slope if there is no cut override).

## Results

Summary: `2 design lines · Fill 65%`, or `2 design lines · asymmetric sides`. With no line the card shows *Not applied — no lines selected.* No result rows.

## Tips and limitations

- There is no per-side off switch: a line sits at an authored elevation, so each side always resolves to some slope. Where terrain already meets the line there is nothing to grade; a side that should stay a bare face takes the steepest slope.
- Reverse the curve direction to swap left and right.

## See also

- [Grade Path](grade-path.md), [Grade Pad](grade-pad.md), [Retaining Wall](retaining-wall.md)
- [Slope units](../concepts/slope-units.md)
