# mhSetSunNorth

Sets the document's north direction (the Rhino sun's north) from a line you draw, and rebuilds the terrains that depend on it.

!!! reference "Reference"
    Command
    :   `mhSetSunNorth`

    Rhino toolbar button
    :   **Set sun north** (Document tab)

    Related panel
    :   Terrains with north-dependent analyses, such as aspect

## Usage

1. The command line says `Pick two points to define north direction.` Pick the start and end of a line that points north.

The command has no options.

## Results

The document's north is set to the line's direction, as an angle in degrees measured anticlockwise from the X axis (rounded to 0.1). The angle is printed on the command line. If the value changed, terrains whose results depend on north are rebuilt.

## Tips and limitations

- North is a document setting. It also moves Rhino's sun, so renderings follow it.

## See also

- [Analysis](../analysis/index.md)
