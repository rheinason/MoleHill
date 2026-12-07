# Grade Callout

Draws the grade between the two ends of each curve you give it, as a connector line, a downhill arrowhead and a label such as `1:12 (8.3%)`.

!!! reference "Reference"
    Panel
    :   Annotation ‣ Add Annotation ‣ Grade Callout

![The Grade Callout card with two curves assigned and Results showing two callouts.](../images/annotation/grade-callout-card.webp){ .screenshot }
![Plan view with one line across the slope labelled 1:10 (10.0%) and one level line labelled level.](../images/annotation/grade-callout-plan.webp){ .screenshot }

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
- A curve gives no callout when either end is off the terrain, or when its ends land on the same point in plan (no run, so no grade). It still counts in **Lines**, so **Lines** higher than **Callouts** means some curves were skipped.
- For many labels at once, use [Spot Slope](spot-slope.md) on a grid or along curves instead.

## See also

- [Spot Slope](spot-slope.md)
- [Slope units](../concepts/units-and-slopes.md)
