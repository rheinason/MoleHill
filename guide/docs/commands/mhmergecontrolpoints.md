# mhMergeControlPoints

Moves chosen curve control points to one shared location so that curves meet exactly.

!!! reference "Reference"
    Command
    :   `mhMergeControlPoints`

    Rhino toolbar button
    :   **Merge Control Points** (Geometry tab)

    Related panel
    :   Breaklines and boundaries that should share a corner

## Usage

1. Turn control points on for the curves (**PointsOn**) and select the points you want to merge, or start the command with none selected.
2. With no preselected points, the prompt **Pick curve control points in order; Enter when done** repeats. Click control points one at a time, then press ++enter++ with nothing picked.
3. At least two points are needed, otherwise the command reports `Select at least two curve control points.`
4. A preview shows the result and the prompt reads `Merge N control points: <mode>, M moved; Enter to accept`. Change the options if you want, then press ++enter++.

## Options

Mode
:   Where the merged points go. Choices: `ByDistance`, `AtCenter`, `First`, `Last`. Default `AtCenter`. `First` and `Last` use the first or last picked point.

Distance
:   Shown only when Mode is `ByDistance`. Model units. Default is the document's tolerance. Points within this distance of each other in 3D are grouped, and the grouping chains: if A is near B and B is near C, all three merge even when A and C are farther apart. Each group moves to its centre; a point with no neighbour stays put.

## Results

The control points move, and the curves keep their other points. The command line reports `Merged control point locations: M moved across N curves.` If nothing needed moving it reports `No control points moved.` One Undo step.

## Tips and limitations

- When the points were preselected, Rhino does not keep click order, so `First` and `Last` follow Rhino's grip order. The command warns about this. Pick the points inside the command when order matters.
- Works on NURBS curves, polylines and lines. Convert other curves to NURBS first.

## See also

- [mhSlopeControlPoints](mhslopecontrolpoints.md)
- [mhValidateTerrainInputs](mhvalidateterraininputs.md)
