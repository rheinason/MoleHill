# Georeference

Surveys use large real-world coordinates, which cause precision and display problems far from Rhino's
origin. MoleHill lets you **model near the origin** while keeping a reversible link to the real-world
coordinates.

## Project base

The link is the **project base**: a named construction plane, `MoleHill_ProjectBase`, saved in the
document. It is a horizontal plane (no tilt, no vertical offset) that records how local coordinates map to
real-world coordinates. Elevations are preserved; the project base moves and rotates in plan only. MoleHill
does not model a vertical datum offset.

## Setting it

[`mhOrientToOrigin`](../commands/mhorienttoorigin.md)
:   Pick a base point (and optionally a project X direction). The whole document moves to local
    coordinates and the inverse mapping is saved.

[`mhClearProjectBase`](../commands/mhclearprojectbase.md)
:   Deletes the saved mapping. It does not move any geometry. It is the right-click variant of the
    **mhOrientToOrigin** toolbar button.

If an older document has a legacy plane (`FOTM` or `Georef`), the commands offer to migrate it first.

## Converting coordinates

[`mhConvertToRealWorldCoordinates`](../commands/mhconverttorealworldcoordinates.md)
:   Applies the mapping to selected geometry, moving it into real-world coordinates.

[`mhConvertToProjectCoordinates`](../commands/mhconverttoprojectcoordinates.md)
:   The reverse: moves real-world geometry into local coordinates.

## Moving data in and out

[`mhExportWithGeoref`](../commands/mhexportwithgeoref.md)
:   Exports selected geometry through the mapping, in real-world coordinates, using Rhino's export formats.
    The document is not changed.

[`mhCopyWithGeoref`](../commands/mhcopywithgeoref.md)
:   Copies selected geometry in real-world coordinates to the clipboard (the right-click of Export With
    Georef). Paste it into a file that is already in real-world coordinates.

[`mhImportWithGeoref`](../commands/mhimportwithgeoref.md)
:   Imports or pastes real-world geometry and maps it into local coordinates.

Imports that carry placement, such as [`mhImportGeoTiff`](../commands/mhimportgeotiff.md), use the project
base too when one exists. MoleHill does not reproject between coordinate systems; data and project base
must already share one projected system.

## Terrains follow

Moving geometry this way moves terrain sources and placed objects together, so terrains stay attached to
their inputs.

## See also

- [Rhino toolbar](../interface/rhino-toolbar.md)
- [`mhSetSunNorth`](../commands/mhsetsunnorth.md)
