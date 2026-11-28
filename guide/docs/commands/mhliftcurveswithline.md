# mhLiftCurvesWithLine

Raises curves in steps, in the order a picked line crosses them. It is a quick way to turn a flat set of contour curves into stepped heights.

!!! reference "Reference"
    Command
    :   `mhLiftCurvesWithLine`

    Rhino toolbar button
    :   **Lift Curves with Line** (Geometry tab)

    Related panel
    :   Contour input for a [Triangulate](../modifiers/triangulate.md) card

## Usage

1. At **Select curves to process**, select the curves and press ++enter++.
2. Rhino asks for a line. Pick its two points so that it crosses the curves in the order you want them lifted.
3. At **Adjust lift options or press Enter to accept**, change the options if needed, then press ++enter++.

## Options

LiftFactor
:   The height step. Model units. The first default is 2 metres, converted to model units. The first curve the line crosses is lifted by one step, the second by two steps, and so on.

AddOrderDots
:   `No` or `Yes`. Default `Yes`. Adds a text dot with the curve's number, at the line crossing at the new height.

## Results

Each curve crossed by the line is moved up by its number times the lift factor. Curves the line does not cross are left alone. If the line crosses nothing, the command reports `No curve intersections were found along the picked line.`

## Tips and limitations

- Order follows the line's direction, from its first point to its second.
- The curves are moved, not copied.

## See also

- [mhSoftEditCurves](mhsofteditcurves.md)
- [mhOffsetFeature](mhoffsetfeature.md)
