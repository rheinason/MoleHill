# mhValidateTerrainInputs

Cleans up selected terrain points and curves: duplicates, doubled segments, near-touching endpoints and tiny segments.

!!! reference "Reference"
    Command
    :   `mhValidateTerrainInputs`

    Rhino toolbar button
    :   **Validate Terrain Inputs** (Geometry tab)

    Related panel
    :   The inputs a [Triangulate](../modifiers/triangulate.md) card reads

![The Validate Terrain Inputs dialog with all four cleanups ticked, the tolerance set and a Preview summary showing.](../images/commands/validate-terrain-inputs-dialog.webp){ .screenshot }

## Usage

1. Type `mhValidateTerrainInputs`, or select the inputs first.
2. At **Select terrain points and curves to validate**, select points and curves, then press ++enter++.
3. The **Validate Terrain Inputs** dialog opens. Tick the cleanups you want, set the **Tolerance**, and press **Preview** to see what would change without changing anything.
4. Press **Apply** to write the result, or **Cancel** to leave the selection untouched.

## Options

The dialog has four checkboxes, all ticked by default. The checked operations are applied in a fixed order.

Remove duplicate/coincident objects
:   Deletes points and curves that sit on top of another one.

Join near endpoints (same layer only)
:   Joins curves whose ends are within the tolerance of each other. Only curves on the same layer are joined.

Collapse short segments
:   Removes segments shorter than the tolerance.

Clean duplicate curve vertices
:   Removes repeated vertices within a curve.

Tolerance
:   How close two points or endpoints must be to count as the same. Model units. The default comes from the document's tolerance.

Preview
:   Reports the number of output objects and what would be removed, joined or collapsed, without changing anything.

## Results

The command line summarises the run, for example: `Terrain input validation: 120 selected, 96 output; removed 4 duplicates and 2 duplicate segments, joined 7 curve links, collapsed 3 short segments, removed 5 duplicate vertices.`

Surviving objects keep their Rhino settings and object IDs, so terrains that read them by object keep working. The run is one Undo step (`Validate Terrain Inputs`). If an object cannot be replaced, the command restores the original selection.

## Tips and limitations

- Run it before building when a terrain shows slivers or fails to triangulate. Duplicate joined segments are a common cause.
- Joining only happens within one layer, so curves split across layers stay apart on purpose.
- Raising the tolerance cleans more but can collapse real detail. Check with **Preview** first.

## See also

- [mhSplitAtIntersections](mhsplitatintersections.md)
- [mhMergeControlPoints](mhmergecontrolpoints.md)
- [Triangulate](../modifiers/triangulate.md)
