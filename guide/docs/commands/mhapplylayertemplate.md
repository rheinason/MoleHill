# mhApplyLayerTemplate

Creates the layers of a layer template for every terrain in the document, and restores the template's look on layers that already exist.

!!! reference "Reference"
    Command
    :   `mhApplyLayerTemplate`

    Rhino toolbar button
    :   **Apply Layer Template** (Document tab). Right-click runs [mhEditLayerTemplates](mheditlayertemplates.md).

    Related panel
    :   The **Output Layers** row in the Settings card

## Usage

1. Type `mhApplyLayerTemplate`.
2. If there is more than one template, the prompt reads **Choose layer template** with one option per template (its name with spaces removed). With one template it is used straight away. The document's own copy of a template is used rather than the one saved on your machine.

## Results

For each terrain the template's layers are created under that terrain's root. Layers that already exist get the template's colour, print colour, print width and linetype back, replacing edits made in the Layers panel. That includes the sub-layers under `Zones::Formation` and `Zones::Outlines`. The sub-layers of zone meshes, hatches and layer solids keep the colour that identifies the zone.

The command line reports `Applied layer template '<name>' (C layer(s) created, R restyled).` One **Undo** takes it all back. A template whose paths use the terrain name needs at least one terrain; with none, the command says to create one first.

## Tips and limitations

- Rebuilding and baking never restyle a layer from the template, so your edits in the Layers panel stay until you apply it.
- **Apply** beside **Output Layers** in [Terrain Settings](../interface/settings.md) does the same for the selected terrain only.

## See also

- [mhEditLayerTemplates](mheditlayertemplates.md)
