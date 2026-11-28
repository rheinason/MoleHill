# mhReplaceCurveSection

Replaces a stretch of one curve with another curve, joining the result into a single curve.

!!! reference "Reference"
    Command
    :   `mhReplaceCurveSection`

    Rhino toolbar button
    :   **Replace Curve Section** (Geometry tab)

    Related panel
    :   Breaklines and grade curves that need a re-drawn stretch

## Usage

1. At **Select base curve**, pick the curve you want to change.
2. At **Select replacement curve**, pick the curve that takes over. Its two ends should lie on (or very near) the base curve. It must be a different curve from the base.

The command has no options.

## Results

The part of the base curve between the points nearest the replacement's two ends is cut out, and the replacement is joined in its place. The base curve is replaced by one joined curve and the replacement object is deleted.

The command stops with a message if the replacement is the same curve (`Select a different curve as the replacement section.`), if its ends cannot be placed on the base (`Failed to locate the replacement endpoints on the base curve.`), if both ends land at the same place (`Replacement endpoints collapse to the same location on the base curve.`), or if the pieces will not join into one curve (`Failed to join the replacement curve into the base curve.`). In each case nothing is changed.

## Tips and limitations

- Direction does not matter; the replacement is flipped to suit.
- For re-grading a stretch rather than re-drawing it, use [mhSlopeCurveSection](mhslopecurvesection.md).

## See also

- [mhSlopeCurveSection](mhslopecurvesection.md)
- [mhOffsetFeature](mhoffsetfeature.md)
