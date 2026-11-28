# mhGradientInterpolation

Places spot points on a constant slope that rises or falls away from a base point.

!!! reference "Reference"
    Command
    :   `mhGradientInterpolation`

    Rhino toolbar button
    :   **Gradient Interpolation** (Geometry tab)

    Related panel
    :   Point input for a [Triangulate](../modifiers/triangulate.md) card

## Usage

1. At **Base point**, click the point whose height is the starting height.
2. At `Place point or press Enter to finish (slope <value>)`, click anywhere. A dot follows the pointer showing the height each point will get. Each click adds a point.
3. Change **Slope** or **Units** at any time; they apply to the next point.
4. Press ++enter++ to finish.

## Options

Slope
:   The grade. Type a number in the unit shown. Default 10%. Negative values fall away from the base. Remembered for the session.

Units
:   `Percent`, `Promille`, `Ratio1toN` or `Degrees`. Shared with the panel. See [Units and slopes](../concepts/units-and-slopes.md).

## Results

Each click adds a Rhino point object. Its height is the base height plus the slope times the plan distance from the base point, so heights rise (or fall) the same amount per unit of plan distance in every direction.

## Tips and limitations

- Slope is measured over plan distance, so a point 10 m away at 10% is 1 m higher than the base.
- The result is a cone, not a plane. For a single falling direction, place points along a line, or use [mhSlopeCurve](mhslopecurve.md).

## See also

- [mhTwoPointInterpolation](mhtwopointinterpolation.md)
- [mhSlopeCurve](mhslopecurve.md)
- [Units and slopes](../concepts/units-and-slopes.md)
