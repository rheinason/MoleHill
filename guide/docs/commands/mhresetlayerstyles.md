# mhResetLayerStyles

Re-applies a layer template's colours and print widths to layers that already exist, discarding your edits to them.

!!! reference "Reference"
    Command
    :   `mhResetLayerStyles`

    Rhino toolbar button
    :   **Reset Layer Styles** (Document tab)

    Related panel
    :   The **Output Layers** row in the Settings card

## Usage

1. Type `mhResetLayerStyles`.
2. If there is more than one template, the prompt reads **Choose layer template to reset styles from**. Pick one.
3. The confirmation reads `Reset N layer style(s) from '<template>'? This discards colour and print width edits made in the Layers panel`. Choose `Yes` or `No`. There is no default; ++enter++ does nothing.

## Results

Existing template layers get the template's colour, print colour and print width. Missing layers are created. The command line reports `Reset N layer style(s) from '<template>' (C created).` If none of the template's layers exist, it says there is nothing to reset.

## Tips and limitations

- Use it deliberately. The everyday rule is the opposite: a template seeds a layer once, and after that the layer wins.

## See also

- [mhApplyLayerTemplate](mhapplylayertemplate.md)
- [mhEditLayerTemplates](mheditlayertemplates.md)
