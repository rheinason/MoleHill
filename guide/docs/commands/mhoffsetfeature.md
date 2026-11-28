# mhOffsetFeature

Offsets a feature line sideways in plan and raises or lowers it, either by a height difference or at a slope. Typical uses are the top and toe of a bank, a kerb or a swale edge.

!!! reference "Reference"
    Command
    :   `mhOffsetFeature`

    Rhino toolbar button
    :   **Offset Feature** (Geometry tab)

    Related panel
    :   Curves you assign to a [Grade Path](../modifiers/grade-path.md) or [Retaining Wall](../modifiers/retaining-wall.md) card

## Usage

1. At **Select a feature line to offset**, pick a curve.
2. At **Offset distance**, type the distance and press ++enter++. The first default is 1 metre, converted to model units.
3. At **Pick offset side or type distance**, click on the side you want. A preview line and a dot (for example `1.000 Left  dZ 0.500`) follow the pointer. When the vertical is a slope the prompt reads `Pick offset side or type distance (slope <value>)`.
4. Change options before clicking if needed. Typing a number changes the distance and the prompt repeats.

## Options

Distance
:   The plan offset. Model units. Greater than zero.

Vertical
:   `Elevation` or `Slope`. Default `Elevation`. How the height change is given.

DeltaZ
:   Shown when **Vertical** is `Elevation`. The height difference between the offset line and the original, in model units. Default 0. Positive raises.

Slope
:   Shown when **Vertical** is `Slope`. The grade of the offset line, as a rise or fall over the plan distance. Type a number in the unit shown. Default 0. The height change is the slope times the distance.

Units
:   Shown with **Slope**. `Percent`, `Promille`, `Ratio1toN` or `Degrees`. Shared with the panel. See [Units and slopes](../concepts/units-and-slopes.md).

Layer
:   `Current` or `Source`. Default `Current`. `Source` puts the new line on the source line's layer with its attributes; `Current` uses the current layer.

## Results

The offset is added as a new polyline; the original is untouched. The offset is made in plan, so the source line's own heights are carried across and shifted by the vertical amount.

## Tips and limitations

- The side is chosen by where you click relative to the line.
- Offsets with a sharp inner corner and a large distance can fail; the command then reports `Failed to offset the selected feature line.`

## See also

- [mhCreateWall](mhcreatewall.md)
- [mhSlopeCurve](mhslopecurve.md)
- [Units and slopes](../concepts/units-and-slopes.md)
