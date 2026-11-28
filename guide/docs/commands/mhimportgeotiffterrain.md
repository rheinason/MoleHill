# mhImportGeoTiffTerrain

Builds a terrain from a GeoTIFF elevation model (DEM): places the raster and creates a terrain from its elevation samples.

!!! reference "Reference"
    Command
    :   `mhImportGeoTiffTerrain`

    Rhino toolbar button
    :   None of its own. It is the right-click macro of the **ImportGeoTiff** button (Document tab), tooltip "Import GeoTIFF as Terrain".

    Related panel
    :   The new terrain's [Triangulate](../modifiers/triangulate.md) card

## Usage

The prompts are the same as for [mhImportGeoTiff](mhimportgeotiff.md): file, then a world file or source units if the file does not carry them.

## Results

The picture frame is placed as for [mhImportGeoTiff](mhimportgeotiff.md), and a managed terrain named after the file is created from the raster's numeric elevation samples (the DEM is sampled to a manageable number of points). The command line reports `created a managed DEM terrain from N numeric raster samples.` If the file has too few valid elevation samples, nothing is created: `the DEM did not produce enough valid elevation samples for a terrain.` The whole import is one Undo step and is rolled back on failure.

## Tips and limitations

- The file must hold numeric elevations (a DEM), not only a colour image.
- The same DEM can instead be attached to an existing terrain from its **Triangulate** card.

## See also

- [mhImportGeoTiff](mhimportgeotiff.md)
- [mhCreateTerrain](mhcreateterrain.md)
- [Triangulate](../modifiers/triangulate.md)
