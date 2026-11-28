# mhTwoPointInterpolation

Places spot points whose heights are interpolated between a low point and a high point.

!!! reference "Reference"
    Command
    :   `mhTwoPointInterpolation`

    Rhino toolbar button
    :   **2 Point Interpolation** (Geometry tab)

    Related panel
    :   Point input for a [Triangulate](../modifiers/triangulate.md) card

## Usage

1. At **Low point**, click a point (snap to an existing spot with Rhino's point snaps if needed).
2. At **High point**, click the second point.
3. At **Place point or press Enter to finish**, click anywhere. A dot follows the pointer showing the height the new point will get. Each click adds a point and the prompt repeats.
4. Press ++enter++ to finish.

The command has no options.

## Results

Each click adds a Rhino point object at the clicked XY with an interpolated height: the nearer a point is to the high point, the closer its height is to the high point's height, and the same toward the low point. The points are ordinary point objects, ready to be assigned to the **Points** row of a **Triangulate** card.

## Tips and limitations

- Height is blended by plan distance to the two points, not by projection onto the line between them, so points off to the side get a height too.
- Clicking beyond the two points does not extrapolate beyond the end heights in a straight slope; heights are weighted between the two values. For a constant slope, use [mhGradientInterpolation](mhgradientinterpolation.md).

## See also

- [mhGradientInterpolation](mhgradientinterpolation.md)
- [Triangulate](../modifiers/triangulate.md)
