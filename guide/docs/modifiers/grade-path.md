# Grade Path

Builds a road or path corridor along a centerline curve, with batters to daylight on both sides.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add Modifier ‣ Grade Path

    Command
    :   `mhEditProfile` ([edit the long section](../commands/mheditprofile.md)), `mhSlopeCurve` ([set a curve to a grade](../commands/mhslopecurve.md))

    Grasshopper
    :   Grade Path

![Grade Path card expanded with one centerline, Width 6 m, Fill Slope 50 percent and Cut Slope 66.7 percent.](../images/modifiers/grade-path-card.webp){ .screenshot }

## Usage

1. Draw the centerline as a 3D curve. **The curve's Z is the finished road elevation profile.**
2. Add **Grade Path** and assign the curve under **Centerlines**.
3. Set **Width**, the finished width of the flat core, and the slopes.
4. Rebuild. A corridor of that width is cut into the terrain, with batters running out to daylight on each side.

### Profile mode

To adjust the road's grades without redrawing the curve, run `mhEditProfile` on the centerline. MoleHill draws its long section as an ordinary curve with a grid, the ground under the curve and each segment's true grade in your slope unit. Edit it with any Rhino tool, then accept. When the curve feeds a Grade Path card, the ground shown is the terrain that card grades, and the command says which cards will update. See [mhEditProfile](../commands/mheditprofile.md).

### Variable width

Tick **Variable Width** and assign **Width Edges**: roughly parallel plan curves, such as the drawn road edges. Each edge is matched to one side of a centerline and takes over that side. Where no edge is matched, **Width** is used.

![Hillside with a drawn centerline, then the graded road corridor with batters on both sides.](../images/modifiers/grade-path-before-after.webp){ .screenshot }
![Plan view of a centerline and two width-edge curves widening along the route, with the graded corridor following them.](../images/modifiers/grade-path-variable-width.webp){ .screenshot }

## Properties

Centerlines
:   Path curves; accept Rhino object picks and layers. Curve Z defines the finished road elevation profile.

Width
:   Finished path width, model units. The flat or controlled-width core before side grading starts. Default 2 m.

Variable Width
:   Off (default): the corridor keeps the constant **Width**. On: nearby plan curves take over each side, and **Width** becomes the fallback where no edge is matched.

Width Edges
:   *(Variable Width on.)* Roughly parallel plan curves. Each curve is matched uniquely to a centerline side; its Z is ignored and remapped from the centerline.

Edge Match Distance
:   *(Variable Width on.)* Maximum plan distance for matching a width edge to a centerline. Blank (**Auto**) uses four times **Width**, so a 2 m path matches edges within 8 m; enter a distance to match edges further out on wide sites.

Fill Slope
:   Fill slope, used where terrain sits below the road. This is the main slope; the cut slope inherits it unless overridden. Default 33 degrees (about 65% or 1:1.5). Flatter slopes spread the batter farther.

Cut Slope
:   Cut slope override, used where terrain sits above the road. Blank inherits **Fill Slope**.

Max Distance
:   Maximum grading reach away from the path, model units. `0` (default) means unlimited.

Grade Through Breaklines
:   Off (default): breaklines and graded edges from cards above are lines this path may not cross; it stops at them. On: it regrades across them, and the parts it regraded are dropped.

## Results

Summary: `2 centerlines · Width 6`, or with variable width `2 centerlines · variable width, 2 width edges · Width 6 fallback`. With no curve the card shows *Not applied — no paths selected.* No result rows of its own.

## Tips and limitations

- The centerline's own heights are the road's profile, so check them (`mhInspectCurve`) before expecting a particular grade. Use `mhSlopeCurve` or `mhEditProfile` to set them.
- **Order.** Put a Retaining Wall the path meets *below* the Grade Path in the stack, so the wall is in place before the path is graded to it. See [Recommended order](../concepts/build-stack.md#recommended-order).

## See also

- [Grade Pad](grade-pad.md), [Grade Line](grade-line.md)
- [mhEditProfile](../commands/mheditprofile.md), [mhSlopeCurve](../commands/mhslopecurve.md)
- [Slope units](../concepts/slope-units.md)
