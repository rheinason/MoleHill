# Grade Callout

Draws the grade between the two ends of each curve you give it, as a connector line, a downhill arrowhead and a label such as `1:12 (8.3%)`.

!!! reference "Reference"
    Panel
    :   Annotation ‣ Add Annotation ‣ Grade Callout

<!-- shot: annotation/grade-callout-card | Grade Callout card with two straight line curves assigned under Curves, Decimals 1 decimal place; panel crop -->
<!-- shot: annotation/grade-callout-plan | Plan view: two lines across a terrain, each with its arrow and a "1:n (x%)" label at the midpoint -->

## Usage

1. Draw a line (or any curve) from the point where you want the grade to start to the point where it ends.
2. Add a **Grade Callout** card on the **Annotations** tab and assign the curves to **Curves**.
3. Rebuild. Both ends of each curve are projected onto the terrain, the grade between them is worked out, and one callout is drawn at the midpoint.

Each curve gives exactly one callout. Only the two end points matter; the curve's shape in between is ignored.

## Properties

Curves
:   Curves whose two endpoints, projected onto the terrain, define the grade. Each curve gives one callout.

Decimals
:   Decimal places on the percentage part of the callout: **Whole number**, **1 decimal place** (default), **2 decimal places**, **3 decimal places** or **Compact**.

Prefix
:   Text placed before the callout. Empty by default.

Suffix
:   Text placed after the callout. Empty by default.

Color
:   Overrides the colour of the callout. Clear it to take the colour from the Labels layer.

Text Size
:   Read-only, after the other rows. The annotation style and its text height; the label and the arrow are sized from it.

## Results

Lines / Callouts
:   "N line(s) -> M callout(s)".

Min / Avg / Max %
:   The smallest, mean and largest grade among the callouts, as percentages at the card's decimals, or "No samples".

## Tips and limitations

- The callout is plain text and lines, not a block, so it has no **Block** row.
- A curve whose ends project to the same point has no grade and gives no callout. <!-- verify: exact behaviour of a zero-length or off-terrain callout is not read from code -->
- For many labels at once, use [Spot Slope](spot-slope.md) on a grid or along curves instead.

## See also

- [Spot Slope](spot-slope.md)
- [Slope units](../concepts/units-and-slopes.md)
