# mhImportGeoTiff

Places a GeoTIFF as a picture frame at its real position in the model.

!!! reference "Reference"
    Command
    :   `mhImportGeoTiff`

    Rhino toolbar button
    :   **ImportGeoTiff** (Document tab). Right-click runs [mhImportGeoTiffTerrain](mhimportgeotiffterrain.md).

    Related panel
    :   A DEM can be assigned to a [Triangulate](../modifiers/triangulate.md) card

## Usage

1. Type `mhImportGeoTiff`. The **Select GeoTIFF file** dialog opens, filtered to `.tif` and `.tiff`.
2. Choose a file. MoleHill reads its placement.
3. If the file carries no placement, the dialog **GeoTIFF has no embedded placement; select a world file** asks for a `.tfw`, `.tifw` or `.wld` file. A world file beside the image is found automatically.
4. If the unit of the coordinates is not stored, the prompt reads `Raster coordinate units are not embedded. Press Enter for document units (<unit>) or choose source units`. Choose `DocumentUnits` (or press ++enter++), `Meters`, `Feet`, `USSurveyFeet` or `Millimeters`.

## Results

A picture frame is added at the raster's position, rotation and scale. If the document has a saved project base, the real-world placement is mapped into the local model. The command line says which placement source was used, how coordinates were interpreted, and `No CRS reprojection was applied.` One Undo step; failure removes everything it added.

## Tips and limitations

- Reprojection is not done. The raster and the project base must use the same projected coordinate system; reproject the raster in GIS software first if they differ.
- Geographic (latitude and longitude) rasters are not treated as linear.

## See also

- [mhImportGeoTiffTerrain](mhimportgeotiffterrain.md)
- [Georeference](../concepts/georeference.md)
