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

3. If the file lies far from the origin and the document has no project base, answer **Place the LandXML surface** (see below).

## Results

One terrain per surface in the file.

- **A MoleHill export** with a MoleHill application header keeps the exact finished TIN. Breaklines, borders, contours and zone outlines come in as drawing curves on separate layers. Zone outlines lie at model Z = 0. You can assign them to zone cards.
- **Other surfaces that list breaklines** (Civil 3D writes them under the surface's source data) are rebuilt from them. The breaklines are joined first: a line written twice is kept once, a line that shares a stretch with another and then splits off becomes the shared stretch plus the branch, and pieces that run straight into each other across a gap of up to 0.2 m become one line. They come in as ordinary curves on a layer tree named after the file: `<file>::<surface>::Breaklines`, `::Boundary` (the surface's closed outline and any holes), `::Spot Heights` (every other surface vertex) and `::Source TIN` (the original surface, hidden, for comparison). The terrain is triangulated from those, so you can edit the curves like any other terrain input.
- **A surface without breaklines** that carries triangles is imported as an exact TIN mesh with its faces preserved. MoleHill also reads the lines the surface was built from back out of the file: Civil 3D numbers a surface's points in the order of the lines they came from, so consecutive points joined by a triangle edge are one line. Level lines come in on `::Contours` (when most of the surface sits on them), everything else on `::Breaklines`, and a road corridor's cross-sections are turned into the lines that run along the road (kerb top and bottom, edge of pavement, ditch, daylight). These are curves for you to use; the terrain itself stays the exact TIN, because re-triangulating recovered lines does not reproduce the surface. A file whose point order carries no such structure gets no recovered lines.
- **A surface of points only** is imported as points.

Faces the file marks as invisible (outside the surface's boundary) are left out. Civil 3D includes these to fill the space between a road's edges out to the convex hull. The file's linear unit is converted to the document's model unit. If the file lies far from the origin (over 100 km) and the document has a project base, its coordinates are mapped into the local model. With no project base, the command asks how to **Place the LandXML surface**: **SetProjectBase** (the default, press ++enter++) saves a project base at the surface's centre, **RealWorldCoordinates** leaves it where the file puts it. Far from the origin Rhino's display and some of its mesh tools round coordinates (about 0.1 m at 889 km), so set a project base. A file already near the origin is imported as it is. The command line reports `imported N LandXML surface(s) (P points, F preserved faces, H invisible faces left out).`, and for a surface rebuilt from its sources, how many breaklines were joined into how many lines. The import is one Undo step (`Import LandXML terrains`); if any surface fails, everything it created is removed.

## Tips and limitations

- No coordinate reprojection is done. The file's coordinates must already be in the project's system.
- A surface in several separate pieces (two carriageways, islands) keeps every piece: each outline is an outer boundary of the terrain.
- Where breaklines cross at different heights (common in Civil 3D road models) the build reports it: a terrain can take only one height at each place.

## See also

- [mhExportLandXml](mhexportlandxml.md)
- [mhImportGeoTiffTerrain](mhimportgeotiffterrain.md)
- [Georeference](../concepts/georeference.md)
