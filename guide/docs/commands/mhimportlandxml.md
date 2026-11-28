# mhImportLandXml

Imports the surfaces of a LandXML file as MoleHill terrains.

!!! reference "Reference"
    Command
    :   `mhImportLandXml`

    Rhino toolbar button
    :   **Import LandXML** (Document tab)

    Related panel
    :   Each imported surface becomes a terrain in the panel

## Usage

1. Type `mhImportLandXml`. The **Import LandXML Surface** file dialog opens, filtered to `.xml` and `.landxml`.
2. Choose a file.

The command has no prompts and no options.

## Results

One terrain per surface in the file. A surface that carries triangles is imported as an exact TIN mesh with its faces preserved; a surface of points only is imported as points. The file's linear unit is converted to the document's model unit. If the document has a saved project base, real-world coordinates are mapped into the local model. The command line reports `imported N LandXML surface(s) (P points, F preserved faces).` The import is one Undo step (`Import LandXML terrains`); if any surface fails, everything it created is removed.

## Tips and limitations

- No coordinate reprojection is done. The file's coordinates must already be in the project's system.
- Without a project base the surface is placed at its real-world coordinates. See [mhOrientToOrigin](mhorienttoorigin.md) if that is far from the origin.

## See also

- [mhExportLandXml](mhexportlandxml.md)
- [mhImportGeoTiffTerrain](mhimportgeotiffterrain.md)
- [Georeference](../concepts/georeference.md)
