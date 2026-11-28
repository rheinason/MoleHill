# mhSlopeCurve

Gives a whole curve a constant slope between its ends, or reads the slope a sloping curve already has.

!!! reference "Reference"
    Command
    :   `mhSlopeCurve`

    Rhino toolbar button
    :   **Slope Curve** (Geometry tab). Right-click runs [mhSlopeCurveSection](mhslopecurvesection.md).

    Related panel
    :   Curves you assign to [Grade Path](../modifiers/grade-path.md) or [Triangulate](../modifiers/triangulate.md)

## Usage

1. At **Select curve to slope**, pick a curve (or preselect it).
2. What happens next depends on the curve.
    - **A level curve** (its two ends are at the same height). The prompt reads `Adjust slope options or press Enter to accept (slope <value>)`. Set **Slope**, watch the preview, and press ++enter++. The curve rises or falls at that slope along its length in plan, starting from its start point's height.
    - **A curve that already slopes.** The prompt reads **Curve already has slope; press Enter to use endpoints**. Press ++enter++ and the curve is re-elevated into a straight slope between its end heights. The command line then prints `Slope = <value>`.
3. The result is previewed in the viewport as you adjust options.

## Options

Slope
:   The grade to apply, shown only for a level curve. Type a number in the unit currently shown in the prompt. Default 5% (1:20), then the last value you accepted this session. Negative values fall. Under `Ratio1toN` the number is the run `n` of 1:n, so a flat batter is a large number.

Units
:   `Percent`, `Promille`, `Ratio1toN` or `Degrees`. Switches the unit the **Slope** number is read and shown in. This is the same per-user setting the panel uses, so changing it here changes it there. See [Units and slopes](../concepts/units-and-slopes.md).

ReplaceInput
:   `Copy` or `Replace`. Default `Replace`. `Copy` leaves the original and adds the sloped curve.

## Results

The curve's points are moved vertically so the curve follows the slope; its plan shape does not change. If the curve has too few control points to hold the grade exactly, the command line says how far the result strays: `The curve deviates up to <d> from the prescribed slope, at station <s>. Control points were moved to keep the curve editable; rebuild it with more points if that is too coarse.` No message means the grade is exact within the document tolerance.

## Tips and limitations

- On a long section drawn by [mhEditProfile](mheditprofile.md), the slope is a true grade: it is applied to the section as you read it.
- For only part of a curve, use [mhSlopeCurveSection](mhslopecurvesection.md). To slope individual control points, use [mhSlopeControlPoints](mhslopecontrolpoints.md).
- The slope is a grade over plan distance, not along the 3D length.

## See also

- [mhSlopeCurveSection](mhslopecurvesection.md)
- [mhSlopeControlPoints](mhslopecontrolpoints.md)
- [mhGradientInterpolation](mhgradientinterpolation.md)
- [Grade Path](../modifiers/grade-path.md)
- [Units and slopes](../concepts/units-and-slopes.md)
