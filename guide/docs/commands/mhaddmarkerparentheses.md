# mhAddMarkerParentheses

Wraps the text of selected marker blocks in parentheses, for example to show a level as `(12.50)`.

!!! reference "Reference"
    Command
    :   `mhAddMarkerParentheses`

    Rhino toolbar button
    :   **Add Marker Parentheses** (Blocks tab). Right-click runs [mhRemoveMarkerParentheses](mhremovemarkerparentheses.md).

    Related panel
    :   Marker annotations; see [Annotation](../annotation/index.md)

## Usage

1. At **Select marker blocks to add parentheses**, select one or more block instances and press ++enter++.

The command has no options.

## Results

Each selected block gets an opening parenthesis added to its prefix text and a closing one to its suffix text. A block that already has them is left as it is. The blocks are redrawn. If nothing could be changed the command reports no result.

## Tips and limitations

- The change is on the block instance, so other instances of the same marker are not affected.
- Use it for existing or proposed levels where the drawing convention puts one in brackets.

## See also

- [mhRemoveMarkerParentheses](mhremovemarkerparentheses.md)
- [Annotation](../annotation/index.md)
