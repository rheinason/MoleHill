# mhConvertToRealWorldCoordinates

Moves selected geometry from local project coordinates to real-world coordinates, using the saved project base.

!!! reference "Reference"
    Command
    :   `mhConvertToRealWorldCoordinates`

    Rhino toolbar button
    :   **Convert to Real-World Coordinates** (Document tab)

    Related panel
    :   Terrain sources that are moved are updated

## Usage

1. At **Select geometry to convert to real-world coordinates**, select objects and press ++enter++.

The command has no options. If no project base is saved it reports that, and offers to migrate a legacy plane if one exists.

## Results

The selected geometry is moved by the project base mapping. Object IDs change because Rhino replaces transformed objects; terrain sources, placement state and baked ids follow the replacement. Heights do not change.

## Tips and limitations

- To go the other way, use [mhConvertToProjectCoordinates](mhconverttoprojectcoordinates.md).
- To send geometry out without moving it, use [mhExportWithGeoref](mhexportwithgeoref.md) or [mhCopyWithGeoref](mhcopywithgeoref.md).
- Objects on locked layers fail with a message to unlock and retry.

## See also

- [mhOrientToOrigin](mhorienttoorigin.md)
- [Georeference](../concepts/georeference.md)
