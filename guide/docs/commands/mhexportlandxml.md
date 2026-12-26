# mhExportLandXml

Exports the selected terrain's finished surface as a LandXML file, in metres.

!!! reference "Reference"
    Command
    :   `mhExportLandXml`

    Rhino toolbar button
    :   **Export LandXML** (Document tab)

    Related panel
    :   The terrain selected in the panel

## Usage

1. Select the terrain in the panel and make sure it has a current build.
2. Type `mhExportLandXml`. The **Export LandXML Surface** save dialog opens with `<terrain name>.xml` suggested.
3. Choose a file name.

The command has no prompts and no options.

## Results

The LandXML 1.2 file contains one surface named after the terrain. The command reports face, breakline and zone outline counts, the coordinate placement and any declared EPSG code.

- The finished TIN includes triangles, plan area, surface area and minimum and maximum elevations. Each quad becomes two triangles.
- The surface source data includes 3D breaklines from the build and closed borders, holes and islands traced from the finished triangles.
- Each enabled zone outline becomes a named 2D plan feature with its stack position and any material and layer names. This includes soft and paved areas assigned to zones. These are the input outlines, so overlaps remain visible. They do not cut holes or change heights. Some readers only display the TIN.

## Coordinates

The file uses metres in northing, easting, elevation order. With a saved project base, MoleHill applies its rotation and offset to the model before converting to metres. Without one, it uses the model coordinates. An invalid saved base stops export.

If you know the projected coordinate system of the exported metre coordinates, set the Rhino document user text key `MoleHill.LandXml.EPSG` to its numeric code (1–32767). Leave it blank if unknown. This labels the coordinates without reprojecting them. A project base alone does not identify the coordinate system.

## Tips and limitations

- Export needs a completed final build. While the terrain is rebuilding, the command asks you to export again when the build has finished.
- Unassigned drawing curves, hatches, objects and analysis displays stay in Rhino.
- Reimporting this file keeps the finished triangles and adds the outlines and breaklines as curves. Zone cards and the modifier stack are not recreated.

## See also

- [mhImportLandXml](mhimportlandxml.md)
- [mhExportWithGeoref](mhexportwithgeoref.md)
- [Georeference](../concepts/georeference.md)
