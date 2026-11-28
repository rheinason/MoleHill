# mhTrimBoundary

Trims curves against one or more closed boundary curves, keeping the part inside or outside.

!!! reference "Reference"
    Command
    :   `mhTrimBoundary`

    Rhino toolbar button
    :   **Trim Boundary** (Geometry tab)

    Related panel
    :   Inputs that must stay within a site boundary

## Usage

1. At **Select closed boundary curves for trimming**, select one or more closed curves and press ++enter++. All of them must be closed, otherwise the command reports `All boundary curves must be closed.`
2. At **Select curves to trim**, select the curves to cut and press ++enter++. The boundaries are locked while you pick, so they cannot be picked by mistake.
3. At **Side to trim away**, choose the side with the `Trim` option, then press ++enter++.

## Options

Trim
:   `Inside` or `Outside`. Chooses which side is removed. Default `Inside`: the parts inside the boundary are trimmed away and the parts outside are kept. The setting is remembered for the rest of the Rhino session.

## Results

Curves that cross a boundary are cut at the crossing. The pieces on the kept side replace the original and keep its layer and attributes. Curves entirely on the removed side are deleted. The trim is made in plan, projected to the active construction plane, so heights do not matter.

## Tips and limitations

- To limit a terrain rather than a set of curves, assign closed curves as a boundary on the **Triangulate** card instead.
- A boundary that is not flat to the construction plane is projected onto it before trimming.

## See also

- [mhSplitAtIntersections](mhsplitatintersections.md)
- [Triangulate](../modifiers/triangulate.md)
