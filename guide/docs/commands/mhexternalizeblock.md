# mhExternalizeBlock

Saves a block's definition to its own `.3dm` file and links the block to that file, so it can be shared and updated from one place.

!!! reference "Reference"
    Command
    :   `mhExternalizeBlock`

    Rhino toolbar button
    :   **Externalize Block** (Blocks tab)

    Related panel
    :   Blocks used by Scatter and annotation cards

## Usage

1. At **Select block to link**, pick a block instance (or preselect it).
2. The **Externalize Block** save dialog opens with `<block name>.3dm` suggested. Choose where to save it. An existing file of that name is replaced.

The command has no options.

## Results

The block definition is exported to the file and the document's definition becomes a linked block pointing at it. The command line reports `Block successfully linked to: <path>`. A linked block whose layers were set to reference is changed to use the active layer style. If the block is already linked, the command says `Block is already linked.`

## Tips and limitations

- Edit the file, then use [mhUpdateAllLinkedBlocks](mhupdatealllinkedblocks.md) in each document that links it.

## See also

- [mhUpdateAllLinkedBlocks](mhupdatealllinkedblocks.md)
- [Objects](../objects/index.md)
