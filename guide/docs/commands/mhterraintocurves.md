# mhTerrainToCurves

Turns a dense terrain (a DEM mesh, a point-cloud mesh or the active MoleHill terrain) into editable input: border curves, spot points and as few contours as rebuild the terrain within a tolerance.

!!! reference "Reference"
    Command
    :   `mhTerrainToCurves`

    Rhino toolbar button
    :   **Terrain to Curves** (Geometry tab)

    Related panel
    :   The output layers are the input layers a new terrain of the same name reads; see [Triangulate](../modifiers/triangulate.md)

![The Terrain to Curves panel with Contours and spots ticked, Vertical tolerance 0.1 and Contour interval 0.25; the viewport previews the recovered contours and one spot over the source mesh.](../images/commands/terrain-to-curves-panel.webp){ .screenshot }

## Usage

1. At **Select a terrain mesh to turn into curves**, pick a mesh, or choose the `ActiveMoleHillTerrain` option for the selected terrain's finished mesh (it must be built).
2. The **Terrain to Curves** panel opens and starts a preview. The prompt reads **Terrain to Curves — adjust the floating panel; Enter keeps a ready preview, Esc cancels**.
3. Adjust the settings. The preview updates (or, on a large terrain, waits for **Run**).
4. Press **Keep** or ++enter++ to write the layers. **Cancel** or ++esc++ discards everything.

The command line offers `Run` (or `Stop` while running) and `Keep` as options.

## The panel

Show source
:   Draws the source mesh behind the preview. On by default.

Preview reference mesh
:   Shows the mesh the accuracy is measured against. Off by default.

Contours and spots
:   Tick to write them. Its **Preview** box shows them in the viewport.

Vertical tolerance · (unit)
:   How far the rebuilt terrain may differ from the source, measured at the source's vertices. Default 0.1 metres, converted to model units. Looser tolerance gives fewer curves.

Plan tolerance · (unit)
:   How far the curves may stray sideways. Default 0.25 metres.

Contour interval · (unit)
:   Spacing of the contours. Default 0.25 metres.

Preview creases
:   Shows detected creases in the preview. On by default.

Recovery inputs per hectare
:   A cap on the number of contours and spots per hectare. Default 1000. The tolerance decides how many are used; the cap only stops a runaway. When it is spent, the status reports the remaining error.

Run / Recompute, Keep, Cancel
:   Buttons. A terrain of 100,000 vertices or more waits for **Run** after each change, because a preview can take a minute or more.

## Results

Keep writes new layers under `MoleHill <name> curves::Input`: Contours, Spots, Breaklines, Walls and Walls::Kerbs, Boundary and Zones. These are the layers a MoleHill terrain of that name reads. The command line reports the number of contours and spots and `Added to the layers under '<root>'.` Settings are remembered after a successful Keep. The source is left in place.

## Tips and limitations

- Accuracy is measured at the source's vertices. Walls are carried by their crease lines and are not measured.
- Detail finer than the tolerance is dropped on purpose.

## See also

- [mhScanToTerrain](mhscantoterrain.md)
- [mhCreateTerrain](mhcreateterrain.md)
- [Triangulate](../modifiers/triangulate.md)
