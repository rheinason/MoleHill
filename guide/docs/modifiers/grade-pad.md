# Grade Pad

Levels a pad inside a closed boundary curve and batters the ground away from its edge, cut or fill, out to daylight.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add Modifier ‣ Grade Pad

    Command
    :   `mhBalancePad` ([balance the pad's cut and fill](../commands/mhbalancepad.md))

    Grasshopper
    :   Grade Pad, Balance Grade Pad

![Grade Pad card expanded with one boundary assigned, Fill Slope 50 percent and Max Distance 0.](../images/modifiers/grade-pad-card.webp){ .screenshot }

## Usage

1. Draw a closed curve for the pad edge, at the finished pad height. The **curve's Z defines the finished pad plane**; use a planar curve at one height for a level pad.
2. Add **Grade Pad** and assign the curve under **Boundaries**.
3. Set **Fill Slope** (and **Cut Slope** if it should differ). Slopes display in your slope unit.
4. Rebuild. The terrain inside the boundary becomes the pad; outside it, a batter runs away from the edge until it meets the ground (daylight).

To find the pad height at which cut and fill cancel, run `mhBalancePad` on the pad curve.

![Hillside with the pad curve drawn on it, then the same view with the pad levelled and batters running out to daylight.](../images/modifiers/grade-pad-before-after.webp){ .screenshot }

## Properties

Boundaries
:   Closed curves, one per pad. Each pad is graded separately.

Fill Slope
:   Fill slope, used where terrain sits below the pad. This is the main slope; the cut slope inherits it unless overridden. Default 33 degrees (about 65% or 1:1.5, shown in your unit). Flatter slopes extend farther.

Cut Slope
:   Cut slope override, used where terrain sits above the pad. Left unset, it inherits **Fill Slope** and the field shows that inherited value.

Max Distance
:   Maximum grading reach away from the pad, model units. `0` (default) means unlimited; smaller values stop the batter sooner.

Grade Through Breaklines
:   Off (default): breaklines and graded edges from cards above are lines this pad may not cross. On: the pad regrades across them, and the parts it regraded are dropped.

## Results

Summary: `1 boundary · Fill 65%` (in your slope unit). With no boundary assigned the card shows *Not applied — no boundaries selected.* The card has no result rows of its own; measure the effect with the Earthworks or Cut / Fill [analysis](../analysis/cut-fill.md). Failure and daylight messages appear as card diagnostics.

## Tips and limitations

- **Order.** The stack builds bottom-up. Put a Retaining Wall the pad meets *below* the Grade Pad, so the wall is in place before the pad is graded to it. See [Recommended order](../concepts/build-stack.md#recommended-order).
- A boundary curve whose Z varies gives a sloped pad.
- Very flat slopes reach very far; use **Max Distance** to stop them.

## See also

- [Grade Path](grade-path.md), [Grade Line](grade-line.md), [Retaining Wall](retaining-wall.md)
- [mhBalancePad](../commands/mhbalancepad.md)
- [Cut and fill](../analysis/cut-fill.md)
- [Slope units](../concepts/slope-units.md)
