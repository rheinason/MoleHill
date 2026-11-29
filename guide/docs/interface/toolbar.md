# Toolbar

The toolbar sits at the top of the MoleHill panel and acts on the **selected terrain**: the one named in
the terrain picker. It has two rows.

!!! reference "Reference"
    Panel
    :   Top of the MoleHill panel

![The top two rows of the panel: terrain picker, create, duplicate, delete and more buttons, then Rebuild, Reset Build, Live, Bake, visibility and lock.](../images/interface/toolbar.webp){ .screenshot }

## Row 1: the terrain

**Terrain** (picker)
:   An editable drop-down. Open the list to select another terrain in the document. To rename the active
    terrain, type in the box and press ++enter++ or click away. Renaming also renames the terrain's
    [layers](../concepts/layers.md). The **Terrain** caption beside it disappears when the panel is narrow.

**New** (tooltip: Create a new terrain)
:   Adds a terrain with a default name. Any points and curves you have selected in Rhino become the
    terrain's starting points and breaklines on its [Triangulate](../modifiers/triangulate.md) card.
    With nothing selected the terrain starts empty. The command-line equivalent is
    [`mhCreateTerrain`](../commands/mhcreateterrain.md).

**Duplicate** (tooltip: Duplicate selected terrain)
:   Copies the terrain with all its cards and settings under the name "*name* Copy". The copy gets its own
    output layers; nothing the original has already generated or baked is copied.

**Delete** (tooltip: Delete selected terrain)
:   Removes the terrain and the objects it generated, and removes its layers if they are left empty.
    Objects that [Plant](../objects/plant.md) or [Orient](../objects/orient.md) cards moved are put back
    where they were. If some cannot be restored (for example because they are locked), the terrain is
    kept and the command line says why. Delete is one undo step.
    <!-- verify: whether Delete removes objects previously baked from the terrain (BakedObjectIds) or only the live managed outputs; DeleteOwnedObjects was not traced -->
    To keep a terrain's geometry and drop the terrain, use [`mhConvertToRhino`](../commands/mhconverttorhino.md)
    instead.

**More**
:   A menu with **Import Terrain Definition...** and **Export Terrain Definition...**. A terrain
    definition is saved as a file you can share or reuse in another document. Only assigned *layers*
    travel with it; objects you picked by hand stay behind.

## Row 2: build, display, output

**Rebuild** (tooltip: Force rebuild terrain now)
:   Rebuilds the selected terrain immediately. Use it when **Live** is off, or when you want a fresh build.

**Reset Build** (tooltip: Cancel the current worker, clear queued rebuilds, and drop cached preview state)
:   A recovery button for a build that is stuck or far slower than expected. It asks first (**Force Reset
    Build**), cancels the running build, discards the cached preview and leaves your definition untouched.
    Press **Rebuild** afterwards. The command-line equivalent is `mhResetTerrainBuild`.

**Live** (tooltip: Automatically rebuild when referenced Rhino geometry or layers change)
:   When ticked, the terrain rebuilds as you edit cards or change the objects and layers a card
    references. When cleared, edits are stored but not built, and the terrain is marked as having unbuilt
    edits until you press **Rebuild**. See [Build stack](../concepts/build-stack.md). On a narrow panel only
    the checkbox is shown.

**Bake** (tooltip: Bake the terrain to document objects)
:   Writes the terrain's current output to the Rhino document as ordinary objects. See
    [Preview and bake](../concepts/preview-and-bake.md). Bake does nothing for a hidden terrain, so turn
    visibility on first.

**Visibility** (tooltip: Hide or show all generated terrain outputs)
:   Hides or shows everything the terrain draws in the viewport: mesh, zones, analysis colouring and
    annotation output. Your input geometry is not touched.

**Lock** (tooltip: Lock or unlock MoleHill-managed live document outputs)
:   Locks or unlocks the live document objects MoleHill manages for this terrain. Source geometry and
    previously baked objects are unaffected.
    <!-- verify: exact effect of the lock in the viewport (selection vs. editing); only the tooltip and the IsLocked flag were read -->
    

## Status

The toolbar has no status label of its own. Build state lives in the collapsible **Status** strip just
below [Terrain Settings](settings.md). It shows the outcome of the last build, the stage and elapsed time
of a running build, and a coloured line for the first error or warning.

**Copy Log**
:   Copies the full build log to the clipboard.

**Copy Case**
:   Exports a repro bundle of the selected terrain and copies its path (and, when one can be made, test
    source) to the clipboard. Attach the bundle to a bug report.

## Reset Terrain Data

If a document holds terrain data that cannot be read (it was cut off, or saved by a newer MoleHill), a
**Reset Terrain Data** button appears on row 2. The unreadable data is preserved untouched until you
press the button. Pressing it discards that data permanently and leaves the document with no terrains.
If you see the button, leave the file alone and read [Troubleshooting](../troubleshooting/index.md).

## See also

- [Tabs](tabs.md)
- [Build stack](../concepts/build-stack.md)
- [Preview and bake](../concepts/preview-and-bake.md)
