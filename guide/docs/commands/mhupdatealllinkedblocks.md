# mhUpdateAllLinkedBlocks

Reloads every linked block in the document from its file.

!!! reference "Reference"
    Command
    :   `mhUpdateAllLinkedBlocks`

    Rhino toolbar button
    :   **Update all linked blocks** (Blocks tab)

    Related panel
    :   Blocks used by Scatter and annotation cards

## Usage

Type `mhUpdateAllLinkedBlocks`. There are no prompts and no options. It runs Rhino's own `UpdateAllLinkedBlocks` command.

## Results

Linked block definitions are refreshed from their files. Terrains that place those blocks pick up the new geometry on their next build.

## See also

- [mhExternalizeBlock](mhexternalizeblock.md)
