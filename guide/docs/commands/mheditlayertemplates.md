# mhEditLayerTemplates

Opens the layer template editor: the layers generated output goes on, and how they look.

!!! reference "Reference"
    Command
    :   `mhEditLayerTemplates`

    Rhino toolbar button
    :   None of its own. It is the right-click macro of the **Apply Layer Template** button (Document tab).

    Related panel
    :   The **Output Layers** row in the Settings card

![The Layer Templates dialog with the layer tree expanded, one layer selected, and its colour, print width and routing settings below.](../images/commands/layer-templates-dialog.webp){ .screenshot }

## Usage

1. Type `mhEditLayerTemplates`. The **Layer Templates** dialog opens.
2. Choose a template, edit its layer tree and settings, then press **Save**.

## The dialog

Templates
:   **New**, **Rename** and **Delete** manage your templates.

Layer tree
:   **+ Child**, **+ Sibling** and **Delete Layer** edit the tree. Select a layer to set its display and print colours (**Pick**), and open its output settings (**Output for <layer>**). A button offers to add missing role layers.

Import…, Export…
:   Load or save a template as a file.

Reset to Defaults, Open Settings Folder
:   Restore the shipped template, or open the folder where your templates are saved.

Save, Cancel
:   Keep or discard your changes.

## Results

Templates are saved with your Rhino settings. Nothing in the document changes until you run [mhApplyLayerTemplate](mhapplylayertemplate.md) or a terrain next builds its output.

## Tips and limitations

- Layers are per terrain. The shipped template's root is `MoleHill {terrain}`, so the terrain's name fills the token. Do not rename or delete a terrain's layers by hand.

## See also

- [mhApplyLayerTemplate](mhapplylayertemplate.md)
- [mhResetLayerStyles](mhresetlayerstyles.md)
