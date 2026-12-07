# Retaining Wall

Turns pairs of top and toe curves into wall solids, forces the curves into the terrain as breaklines, and optionally batters the ground away from them. Also builds kerbs and freestanding walls.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add Modifier ‣ Retaining Wall (searching for `kerb` or `rw` finds it)

    Command
    :   `mhCreateWall` ([draw a wall rail and its parallel partner](../commands/mhcreatewall.md))

    Grasshopper
    :   Retaining Wall

![Retaining Wall card expanded with two wall curves, Max Wall Width 1 m, Grade terrain mode and Fill Slope 50 percent.](../images/modifiers/retaining-wall-card.webp){ .screenshot }

## Usage

1. Draw the wall as two curves: a **top** rail and a **toe** rail, roughly parallel. Their heights are the wall's heights. `mhCreateWall` draws a rail and a parallel partner at a plan offset and a height difference, on the right or left.
2. Add **Retaining Wall** and assign both curves under **Wall Curves**. Curves are paired automatically.
3. Set **Max Wall Width**, the largest expected spacing between paired rails.
4. Choose a **Mode**. Rebuild.

**Rail elevations are authoritative.** The terrain is forced to the toe and top heights along the rails; nothing downstream moves a rail.

![A hillside with two wall rails drawn, then the same view with the wall solid standing between them and the terrain graded to meet top and toe.](../images/modifiers/retaining-wall-before-after.webp){ .screenshot }

### Modes

**Breaklines only** (default)
:   The wall rails are forced into the terrain and nothing else changes.

**Grade terrain**
:   The terrain also batters away from each rail out to daylight. Each rail grades one way only, away from its partner rail, so the wall face is never buried. Where the terrain already meets the rail nothing is added.

For a different slope on each side, tick **Separate Top and Toe Slopes**. A blank override inherits the shared pair.

### Freestanding walls (Wall Height)

Set **Wall Height** above 0 for freestanding walls: two curves sketched anywhere make a wall. Both curves are laid on the terrain as breaklines, **the ground is left as it is**, and the wall solid stands that height above the higher of the two. **Mode** and grading do not apply and their rows are hidden. `0` uses the curves' own heights.

![Plan and perspective of a freestanding wall standing on flat ground, with the Retaining Wall card showing Wall Height 1.2 m and no Mode row.](../images/modifiers/retaining-wall-freestanding.webp){ .screenshot }

For a top that steps or slopes, draw it: pick 3D curves at the height of the wall top under **Wall Tops**. A top curve may run along either face or the middle of the wall; only where it lies in plan matters. Each wall stands to the height of the top curve over it, and the wall is stationed under every point of that curve, so a straight wall drawn with two points can still take a stepped top. Draw a step as a short steep run rather than a vertical jump. Wall tops make the card freestanding just as **Wall Height** does: the ground is left as it is. A top covers a wall only as far as it is drawn: where it ends partway along a wall, the wall changes height there in a vertical joint, to **Wall Height** beyond it or, when that is `0`, to nothing. A wall with no top drawn over it at all stands by **Wall Height**, or, when that is `0`, is breaklines only and the card says so. Where a top drops to the ground, the wall is cut there.

### Kerbs, ends and cuts

A kerb is a low wall, and the same card builds it.

- **Shaped ends.** A wall whose two curves come together at the end, in a point or a round nose, builds. The wall solid follows the drawn end. The terrain's top breakline stops a few millimetres short of the tip, because a terrain cannot hold two heights at one point, and the terrain closes the nose with a steep face. The ground round the end wraps it smoothly in both modes.
- **Cuts.** A wall whose top curve drops to the toe's height for a crossing keeps its solid: it is built as one solid each side, tapering into the cut. A wall tapering to zero height at an end is a closed solid too.
- Rails closer together than the grade's snap distance, as on a narrow kerb, are inserted without grading where the graded terrain cannot hold them apart.

![Close-up of a kerb with a cut and a round nose, the wall solid standing on the terrain with the ground closing the nose.](../images/modifiers/retaining-wall-kerb-nose.webp){ .screenshot }

## Properties

Wall Curves
:   Open or closed 3D curves, in any order. Open curves pair with open curves and closed loops with closed loops.

Max Wall Width
:   Maximum expected spacing between paired wall rails, model units. Default 1 m on a new card. Wall cleanup uses an automatic internal tolerance derived from wall width and terrain detail size.

Wall Height
:   For freestanding walls. `0` (default) uses the curves' own heights. With **Wall Tops**, the height of any wall with no top drawn over it. See above.

Wall Tops
:   Optional curves at the height of the wall top, drawn over freestanding walls. Any wall top makes the card freestanding. See above.

Mode
:   **Breaklines only** or **Grade terrain**. Default **Breaklines only**. Hidden when **Wall Height** is above 0 or **Wall Tops** are set.

### Grade terrain rows

These rows show when **Mode** is **Grade terrain**, **Wall Height** is 0 and there are no **Wall Tops**.

Fill Slope
:   Fill slope, used where terrain sits below the rail. The cut slope inherits it unless overridden. Default 33 degrees (about 65% or 1:1.5, in your unit).

Cut Slope
:   Cut slope override, used where terrain sits above the rail. Blank inherits **Fill Slope**.

Max Distance
:   Maximum grading reach away from a rail, model units. `0` (default) means unlimited; smaller values stop the batter sooner.

Separate Top and Toe Slopes
:   Off: both faces of the wall use the slopes above. On: the toe side and the top side take their own slopes: a wall retaining a pad on one side and daylighting into the bank on the other.

Top Cut Slope, Top Fill Slope, Toe Cut Slope, Toe Fill Slope
:   *(Separate Top and Toe Slopes on.)* Cut or fill slope above the wall (running away from the upper rail) or below it (away from the lower rail). Blank inherits the shared slope.

## Results

Summary: `2 wall curves · breaklines only`, `2 wall curves · grade terrain, Fill 65%`, `2 wall curves · freestanding, Wall Height 1.2`, or `4 wall curves · freestanding, 2 wall tops`. With no curves the card shows *Not applied — no wall curves selected.* Diagnostics name curves that could not be paired (ambiguous pairs, mixed open and closed, self-intersecting rails, crossing walls, widths below tolerance) and focus on them in the viewport. The card has no result rows of its own.

## Tips and limitations

- Pairing is conservative: both rails must pick each other as best match, and a close second candidate makes the pair ambiguous and skipped. Sketch the two rails clearly nearest to each other and set **Max Wall Width** to suit.
- The wall batter ignores breaklines and contours from the cards below as barriers, so the edit reaches daylight; they are still preserved afterward.
- Walls and kerbs are output on their own layers, so they can be styled and shown separately.
- [Retopo](retopo.md) passes walls through untouched. A Remesh in **Even Triangles** mode may occasionally cross a shallow wall; **Full Rebuild** never does.

## See also

- [Grade Pad](grade-pad.md), [Grade Line](grade-line.md), [Grade Path](grade-path.md)
- [mhCreateWall](../commands/mhcreatewall.md)
- [Breaklines](../concepts/breaklines.md)
