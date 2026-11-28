# mhConvertToProjectCoordinates

Moves selected geometry from real-world coordinates into local project coordinates, using the saved project base.

!!! reference "Reference"
    Command
    :   `mhConvertToProjectCoordinates`

    Rhino toolbar button
    :   **Convert to Project Coordinates** (Document tab)

    Related panel
    :   Terrain sources that are moved are updated

## Usage

1. At **Select geometry to convert to local project space**, select objects and press ++enter++.

The command has no options.

## Results

The selected geometry is moved by the inverse of the project base mapping. Heights do not change. Object IDs change, and terrain sources follow.

## Tips and limitations

- Use it for geometry pasted or drawn at real-world coordinates in a document that has been oriented. [mhImportWithGeoref](mhimportwithgeoref.md) does this for whole imports.
- Objects on locked layers fail with a message to unlock and retry.

## See also

- [mhConvertToRealWorldCoordinates](mhconverttorealworldcoordinates.md)
- [mhOrientToOrigin](mhorienttoorigin.md)
- [Georeference](../concepts/georeference.md)
