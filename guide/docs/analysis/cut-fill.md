# Cut / Fill

Colours the terrain by how far each point has moved from a reference surface, and totals the earth that was cut and filled.

!!! reference "Reference"
    Panel
    :   Analysis ‣ Add Analysis ‣ Cut / Fill

![The Cut / Fill card comparing to the original terrain with Balance Line and Delta Contours on at 0.5 m, and Results showing the volumes.](../images/analysis/cut-fill-card.webp){ .screenshot }

Cut / Fill answers "where did my grading move ground, and by how much". Every point of the terrain is
compared with the reference surface directly beneath it. Ground that was lowered is **cut**, ground
that was raised is **fill**, and unchanged ground sits at the middle of the ramp.

By default the reference is this terrain's own surface before any modifier moved it, so you do not need
a second model to see what a [Grade Pad](../modifiers/grade-pad.md) did. To compare against surveyed
ground or another terrain, see [Comparing terrains](comparing-terrains.md).

## Usage

1. Grade the terrain with one or more elevation-changing modifiers.
2. Add a **Cut / Fill** card. The terrain is shaded by depth.
3. Optionally tick **Balance Line** and **Delta Contours** to draw them in the model.
4. Read **Cut / Fill / Net** in Results.

![The site shaded cool to warm by cut and fill, with the balance line and delta contours drawn.](../images/analysis/cut-fill-viewport.webp){ .screenshot }

If nothing has moved the ground, the card says so and shows zero everywhere. Add a grading modifier, or set a
reference.

## Properties

### Comparison

Compare To
:   What cut and fill are measured against: **Original** (this terrain before its modifiers moved
    it), **Terrain** (another MoleHill terrain in this document) or **Geometry** (Rhino geometry, a
    survey mesh or surface). Default **Original**. Details in [Comparing terrains](comparing-terrains.md).

Terrain
:   The terrain to compare against. Shown when **Compare To** is **Terrain**.

Geometry
:   Mesh, surface or extrusion objects and layers to use as existing ground. Shown when **Compare To**
    is **Geometry**.

Boundary
:   Closed curves that limit the analysis in plan. Optional. A face counts when its centre lies inside
    (or on) any of the curves. Faces outside are left out of the volumes and drawn neutral grey instead
    of coloured.

### Colour

Colour
:   Default preset **Cool Warm**, **Linear**, range symmetric about zero, so unchanged ground sits
    mid-ramp. The ends are labelled **Cut** and **Fill**. **Auto-fit range** is on, with a starting
    range of -1 to 1 model units. See [colour ramps](index.md#colour-ramps).

### Drawn output

Balance Line
:   Draws the line where the difference crosses zero, which is where cut meets fill. A site that is
    all fill has none. Default off.

Balance Color
:   Explicit colour for the balance line. Clear it to take the colour from the layer the line is routed
    to. Shown when **Balance Line** is on.

Delta Contours
:   Draws contours of the depth itself, so "cut deeper than 1 m" is a line rather than a shade.
    Default off.

Delta Interval
:   Depth between delta contours. Levels step out from zero both ways, so 0.5 draws at ±0.5, ±1.0 and
    so on. Model length, default 0.5. Shown when **Delta Contours** is on.

Contour Color
:   Explicit colour for the delta contours. Clear it to take the layer's colour. Shown when
    **Delta Contours** is on.

## Results

Cut / Fill / Net
:   Total cut volume, fill volume and net volume (cut minus fill) from the last build, in the
    document's volume units. The figures are exact: they integrate the difference between the two
    surfaces, not a sample per face.

Drawn
:   Shown when a drawn output is on: "N delta contour(s) · balance: M curve(s)". The balance reads "None
    — no sign change" when there is no crossing and "Off" when the balance line is off.

## Tips and limitations

- Use **Earthworks** when you want the figures without the colouring, and
  [Earthworks](earthworks.md) per zone in the [Zones](../zones/index.md) tab.
- If the figures disagree between two surfaces you expected to match, check the comparison note under the
  card heading: it states which two surfaces are being differenced.
- The drawn lines are output geometry on their own layers, and the Analysis eye toggle hides them.

## See also

- [Earthworks](earthworks.md)
- [Comparing terrains](comparing-terrains.md)
- [`mhBalancePad`](../commands/mhbalancepad.md): sets a pad height that balances cut and fill.
- [Legend](../annotation/legend.md)
