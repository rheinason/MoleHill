# mhApplyLayerTemplate

Creates the layers of a layer template for every terrain in the document, without touching layers that already exist.

!!! reference "Reference"
    Command
    :   `mhApplyLayerTemplate`

    Rhino toolbar button
    :   **Apply Layer Template** (Document tab). Right-click runs [mhEditLayerTemplates](mheditlayertemplates.md).

    Related panel
    :   The **Output Layers** row in the Settings card

## Usage

1. Type `mhApplyLayerTemplate`.
2. If there is more than one template, the prompt reads **Choose layer template** with one option per template (its name with spaces removed). With one template it is used straight away.

## Results

For each terrain the template's layers are created under that terrain's root. The command line reports `Applied layer template '<name>' to N terrain(s) (C created, E already present).` Layers that already exist keep their colours and print widths, so your edits in the Layers panel are never discarded. A template whose paths use the terrain name needs at least one terrain; with none, the command says to create one first.

## Tips and limitations

- To re-apply the template's colours and print widths onto existing layers, use [mhResetLayerStyles](mhresetlayerstyles.md).

## See also

- [mhEditLayerTemplates](mheditlayertemplates.md)
- [mhResetLayerStyles](mhresetlayerstyles.md)
