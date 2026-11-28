# mhPanel

Opens the MoleHill panel, the dockable window where terrains, modifiers, zones, objects, analyses and annotations are edited.

!!! reference "Reference"
    Command
    :   `mhPanel`

    Rhino toolbar button
    :   None. Run the command by typing it.

    Related panel
    :   The whole MoleHill panel; see [Interface](../interface/index.md)

## Usage

1. Type `mhPanel` and press ++enter++.
2. The panel opens, docked where Rhino last had it. If it is already open, Rhino brings it forward.

The command has no prompts and no options.

## Results

The panel is shown. Nothing in the document changes. Opening the panel does not create a terrain; use [mhCreateTerrain](mhcreateterrain.md) or the **Create a new terrain** button in the panel for that.

## Tips and limitations

- The panel is a normal Rhino panel. You can also open it from Rhino's **Panels** list.
- The panel follows the active document. With several documents open, it shows the terrains of the one you are working in.

## See also

- [mhCreateTerrain](mhcreateterrain.md)
- [Interface](../interface/index.md)
