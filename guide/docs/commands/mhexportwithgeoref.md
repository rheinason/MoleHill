# mhExportWithGeoref

Exports selected local geometry to a file at real-world coordinates, without moving anything in your document.

!!! reference "Reference"
    Command
    :   `mhExportWithGeoref`

    Rhino toolbar button
    :   **Export With Georef** (Document tab). Right-click runs [mhCopyWithGeoref](mhcopywithgeoref.md).

    Related panel
    :   None

## Usage

1. At **Select geometry to export with georef**, select objects and press ++enter++. A project base must be saved.
2. Rhino's own export file picker opens (title **Export With Georef**), listing every export format Rhino has, including those from installed plug-ins. Choose a name and format.
3. The format's normal options dialog may appear, for example DWG version or mesh settings.

A scripted form, `-mhExportWithGeoref`, takes a file name and uses the writer's current defaults without further prompts.

## Results

The file is written through the project base mapping. The command line reports `exported georeferenced geometry to '<file>'.` Your document, active construction plane, file path and selection are not changed.

The export carries only the selected geometry. A `.3dm` keeps object names, layers, units and tolerances, and drops source views, saved construction planes (including the project base), document notes and plug-in data. Selected block instances keep their definitions.

## Tips and limitations

- Nothing is moved in your document. To move geometry itself use [mhConvertToRealWorldCoordinates](mhconverttorealworldcoordinates.md).
- Embedded images and unrelated blocks are not packaged with the export.

## See also

- [mhCopyWithGeoref](mhcopywithgeoref.md)
- [mhImportWithGeoref](mhimportwithgeoref.md)
- [Georeference](../concepts/georeference.md)
