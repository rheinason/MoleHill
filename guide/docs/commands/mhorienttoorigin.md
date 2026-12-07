# mhOrientToOrigin

Moves the whole document to local coordinates near the origin and saves the way back to the project's real-world coordinates (the project base).

!!! reference "Reference"
    Command
    :   `mhOrientToOrigin`

    Rhino toolbar button
    :   **Orient To Origin** (Document tab). Right-click runs [mhClearProjectBase](mhclearprojectbase.md).

    Related panel
    :   Affects every terrain in the document

## Usage

1. At **Select project XY base point (elevation will be preserved)**, click the point that becomes the local origin.
2. At **Select project X-axis reference point in XY or press Enter to keep World X**, click a point along the project's X direction, or press ++enter++ to keep World X.
3. The whole document is moved and rotated to match.

If a project base is already saved, the new move is composed with it. If only an older saved plane (`FOTM` or `Georef`) exists, the command first asks whether to migrate it: `Found legacy named CPlane '<name>' (<convention>). Press Enter to migrate it`, with the options `Migrate`, `IgnoreOnce` and `DisableLegacy`.

## Results

All geometry in the document moves, including hidden and locked objects and objects on locked layers (those stay locked afterwards), terrains update their sources and baked objects, and the mapping is saved as the construction plane `MoleHill_ProjectBase`. Heights are not changed. Orientation is only translation in XY and rotation about Z.

## Tips and limitations

- The X-axis point must be further from the base than the document tolerance, otherwise the orientation is unstable.
- A project base is a single saved mapping. [mhConvertToRealWorldCoordinates](mhconverttorealworldcoordinates.md) and its companions use it.
- Only horizontal moves are saved; there is no vertical datum shift.

## See also

- [mhClearProjectBase](mhclearprojectbase.md)
- [mhConvertToRealWorldCoordinates](mhconverttorealworldcoordinates.md)
- [Georeference](../concepts/georeference.md)
