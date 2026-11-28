# mhConvertToRhino

Detaches the selected terrain from MoleHill and leaves its result behind as ordinary Rhino objects.

!!! reference "Reference"
    Command
    :   `mhConvertToRhino`

    Rhino toolbar button
    :   None.

    Related panel
    :   The **Bake the terrain to document objects** button in the terrain toolbar bakes the result but keeps the terrain; this command bakes and then removes the terrain.

## Usage

1. In the panel, select the terrain you want to detach.
2. Type `mhConvertToRhino` and press ++enter++.

The command has no prompts and no options. It acts on the terrain selected in the panel and does not ask for confirmation.

## Results

- The terrain's output (mesh, generated curves, hatches and blocks) is baked to document objects, exactly as the bake button would do it.
- The terrain is removed from the panel. It no longer rebuilds, and its sources, modifiers, zones and objects are forgotten.
- Objects that were placed on the terrain stay where they are, in their current pose.
- The whole operation is one Undo step (`Detach MoleHill Terrain`).

## Tips and limitations

- After this there is no way to edit the terrain through MoleHill. To keep editing, use **Bake the terrain to document objects** in the panel instead.
- If no terrain is selected, nothing happens.
- Use ++ctrl+z++ straight away if you detached the wrong terrain.

## See also

- [mhCreateTerrain](mhcreateterrain.md)
- [mhResetTerrainBuild](mhresetterrainbuild.md)
- [Interface](../interface/index.md)
