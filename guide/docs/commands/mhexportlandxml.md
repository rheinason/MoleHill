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

A LandXML file with one surface named after the terrain. Coordinates are written in metres. If the document has a saved project base, vertices are written at real-world coordinates. Quads are written as two triangles. The command line reports `exported LandXML surface '<name>'.`

## Tips and limitations

- Export needs a completed final build. Otherwise the command reports `export requires a completed final terrain build.`
- Only the terrain surface is exported, not curves, zones or objects.

## See also

- [mhImportLandXml](mhimportlandxml.md)
- [mhExportWithGeoref](mhexportwithgeoref.md)
- [Georeference](../concepts/georeference.md)
