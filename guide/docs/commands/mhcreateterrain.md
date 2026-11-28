# mhCreateTerrain

Creates a new terrain from the points and curves you have selected, then opens the panel.

!!! reference "Reference"
    Command
    :   `mhCreateTerrain`

    Rhino toolbar button
    :   None on the toolbar. The command is registered as a macro (**Create Terrain**) that you can drag onto a toolbar of your own.

    Related panel
    :   The **Create a new terrain** button at the left of the terrain toolbar does the same without seeding from the selection. The terrain's base card is [Triangulate](../modifiers/triangulate.md).

## Usage

1. Select the point objects and curves that describe the ground (optional).
2. Type `mhCreateTerrain` and press ++enter++.
3. A terrain is added with the next free name and becomes the selected terrain. The panel opens.

Selected point objects are assigned to the **Points** row of the **Triangulate** card, and selected curves to its **Breaklines** row. With nothing selected you get an empty terrain whose **Triangulate** card you fill in from the panel.

The command has no prompts and no options.

## Results

- A new terrain, selected in the panel. If **Live** is on, it starts building at once.
- One Undo step (`Create MoleHill Terrain`) removes it again.

## Tips and limitations

- Every selected curve goes to **Breaklines**. If some of them are contours, move them to the **Contours** row in the card.
- The document needs a supported model unit; if it does not, the command stops with a message.
- A terrain in a new document starts with the panel's defaults for tolerance and layers; see [Interface](../interface/index.md).

## See also

- [mhPanel](mhpanel.md)
- [mhImportGeoTiffTerrain](mhimportgeotiffterrain.md), which creates a terrain from a DEM
- [mhValidateTerrainInputs](mhvalidateterraininputs.md), to tidy the inputs first
- [Triangulate](../modifiers/triangulate.md)
