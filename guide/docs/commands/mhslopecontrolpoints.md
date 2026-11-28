# mhSlopeControlPoints

Moves chosen curve control points, or whole curve segments, onto a slope that rises or falls from a reference point.

!!! reference "Reference"
    Command
    :   `mhSlopeControlPoints`

    Rhino toolbar button
    :   **Slope Control Points** (Geometry tab)

    Related panel
    :   Curves you assign to [Grade Path](../modifiers/grade-path.md)

## Usage

1. Select control points first (turn them on with **PointsOn**), or select polyline or polycurve segments with ++ctrl+shift++. If something is already selected, the command uses it.
2. With nothing selected the prompt reads **Select curve control points, Ctrl+Shift-select curve segments, or select curves to show their control points**. If you pick a whole curve, its control points are turned on and you are asked **Select the control points to put on the slope**.
3. At **Reference point (Point object snap for another control point)**, click the point the slope is measured from. Use the Point object snap to pick another control point.
4. Set the slope in one of two ways. Move the mouse vertically and the slope follows the height you point at; or type a **Slope**. The prompt says which: `Move vertically to set the slope, or type Slope; click or Enter applies <slope>`. Once a slope is typed, the prompt becomes `Move above the reference to rise or below it to fall at <slope>; click or Enter applies <slope>`.
5. Click or press ++enter++ to apply.

## Options

Slope
:   The grade. Type a number in the unit shown. Default 2%. Remembered for the session.

Units
:   `Percent`, `Promille`, `Ratio1toN` or `Degrees`. Shared with the panel. See [Units and slopes](../concepts/units-and-slopes.md).

Through
:   Appears once a slope has been typed. Hands control back to the mouse, so the slope follows the pointer again.

## Results

The selected points are given heights on the slope measured from the reference point, along plan distance. The command line reports `Control point slope: <value>`. The change is previewed before you accept it and can be cancelled with ++esc++.

## Tips and limitations

- The selected points and the reference need different positions in plan; otherwise the command reports `The selected geometry and reference need different world XY positions.`
- Works on NURBS curve, polyline and line control points. Convert other curves to NURBS first.
- On a long section drawn by [mhEditProfile](mheditprofile.md), slope that section's points on their own, not together with other curves.
- If Rhino cannot replace a curve the edit is cancelled and the curve is left as it was.

## See also

- [mhSlopeCurve](mhslopecurve.md)
- [mhSlopeCurveSection](mhslopecurvesection.md)
- [mhMergeControlPoints](mhmergecontrolpoints.md)
