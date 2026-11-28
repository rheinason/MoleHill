# mhSplitAtIntersections

Splits selected curves at every point where they cross each other.

!!! reference "Reference"
    Command
    :   `mhSplitAtIntersections`

    Rhino toolbar button
    :   **Split at Intersections** (Geometry tab)

    Related panel
    :   Breaklines and contours that cross; see [Triangulate](../modifiers/triangulate.md)

## Usage

1. Type `mhSplitAtIntersections`, or preselect the curves.
2. At **Select curves to split at intersections**, select at least two curves and press ++enter++.

The command has no options.

## Results

- Each selected curve is cut where it crosses one of the others. The pieces keep the original curve's layer and attributes.
- The originals are replaced. The command line reports `Split N curves into M segments.`
- If the curves do not cross, the command says so and changes nothing. If fewer than two curves are selected, it reports `Select at least two curves.`
- One Undo step (`Split Curves At Intersections`). If a piece cannot be added, the original curves are restored.

## Tips and limitations

- Use it when breaklines cross in plan and you want the crossing to be a vertex on both lines.
- Intersections are found in the curves as they lie in space, within the document's tolerance.

## See also

- [mhValidateTerrainInputs](mhvalidateterraininputs.md)
- [mhTrimBoundary](mhtrimboundary.md)
