# Grade Pad

Levels a pad inside a closed boundary curve and batters the ground away from its edge, cut or fill, out to daylight.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add Modifier ‣ Grade Pad

    Command
    :   `mhBalancePad` ([balance the pad's cut and fill](../commands/mhbalancepad.md))

    Grasshopper
    :   Grade Pad, Balance Grade Pad

<!-- shot: modifiers/grade-pad-card | Grade Pad card expanded, one closed pad curve assigned under Boundaries, Fill Slope 1:2, Cut Slope blank, Max Distance 0 -->

## Usage

1. Draw a closed curve for the pad edge, at the finished pad height. The **curve's Z defines the finished pad plane**; use a planar curve at one height for a level pad.
2. Add **Grade Pad** and assign the curve under **Boundaries**.
3. Set **Fill Slope** (and **Cut Slope** if it should differ). Slopes display in your slope unit.
4. Rebuild. The terrain inside the boundary becomes the pad; outside it, a batter runs away from the edge until it meets the ground (daylight).

To find the pad height at which cut and fill cancel, run `mhBalancePad` on the pad curve.

<!-- shot: modifiers/grade-pad-before-after | Viewport pair on a sloping site: ungraded terrain with the pad curve, then the graded pad with fill batter on the low side and cut batter on the high side, daylight line visible -->

## Properties

Boundaries
:   Closed curves, one per pad. Each pad is graded separately.

Fill Slope
:   Fill slope, used where terrain sits below the pad. This is the main slope; the cut slope inherits it unless overridden. Default 33 degrees (about 65% or 1:1.5, shown in your unit). Flatter slopes extend farther.

Cut Slope
:   Cut slope override, used where terrain sits above the pad. Blank inherits **Fill Slope**.

Max Distance
:   Maximum grading reach away from the pad, model units. `0` (default) means unlimited; smaller values stop the batter sooner.

Grade Through Breaklines
:   Off (default): breaklines and graded edges from cards above are lines this pad may not cross. On: the pad regrades across them, and the parts it regraded are dropped.

## Results

Summary: `1 boundary · Fill 65%` (in your slope unit). With no boundary assigned the card shows *Not applied — no boundaries selected.* The card has no result rows of its own; measure the effect with the Earthworks or Cut / Fill [analysis](../analysis/cut-fill.md). Failure and daylight messages appear as card diagnostics.

## Tips and limitations

- **Order.** The stack builds bottom-up. A Retaining Wall that builds *before* a Grade Pad (below it in the stack) can make the build very slow; put the Pad lower in the stack than the wall. <!-- verify: the wall-before-pad hang is recorded as an open issue; confirm current status before shipping this advice -->
- A boundary curve whose Z varies gives a sloped pad.
- Very flat slopes reach very far; use **Max Distance** to stop them.

## See also

- [Grade Path](grade-path.md), [Grade Line](grade-line.md), [Retaining Wall](retaining-wall.md)
- [mhBalancePad](../commands/mhbalancepad.md)
- [Cut and fill](../analysis/cut-fill.md)
- [Slope units](../concepts/slope-units.md)
