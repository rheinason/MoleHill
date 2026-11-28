# Markers and label blocks

Markers are the older elevation and slope symbols. Spot Heights and Spot Slope have replaced them, but their label blocks, the commands that edit those blocks, and survey field codes are all still part of annotating a terrain. This page covers all three.

!!! reference "Reference"
    Panel
    :   Annotation ‣ Add Annotation ‣ Spot Heights / Spot Slope (**Label Settings** ‣ **Block**)
    Command
    :   `mhAddMarkerParentheses`, `mhRemoveMarkerParentheses`, `mhEditFieldCodes`

## Markers

There is no Markers tab and no **+ Elevation** or **+ Slope** button in the panel any more. Elevation and slope labels are now [Spot Heights](spot-heights.md) and [Spot Slope](spot-slope.md) annotation cards, which add curve and grid placement and share a visibility rule with the rest of the annotations.

A document saved with markers still opens, and its markers still build. A marker placed an editable block plus a value label at each source point:

- an **elevation** marker wrote the terrain's elevation, by default with two decimals;
- a **slope** marker wrote the slope, by default with one decimal, as a percentage or in degrees.

The output goes on the terrain's Markers layer. Old markers are not converted into Spot cards when the document opens, and the panel has no card for them. To change what such a document shows, add a Spot Heights or Spot Slope card for the same points, then switch off the old output in the layer tree. <!-- verify: update this paragraph once legacy markers are migrated to Spot cards on load (housekeeping item H1) -->

## Label blocks

The labels drawn by Spot Heights and Spot Slope are Rhino block instances, so you can restyle them. Each of those cards has a **Block** row in **Label Settings**.

<!-- shot: annotation/block-row | Spot Heights card, Label Settings open, Block row showing "Built-in" with Pick…, New…, Edit buttons and the "Fills: ..." status line below -->

Block
:   Shows the name of the block in use, or **Built-in** for MoleHill's own symbol, with these buttons:

    **Pick…**
    :   Choose any block definition in this document. The built-in blocks are not listed here; they have their own button.

    **New…**
    :   Copies MoleHill's built-in block into a new block of your own, after asking for a name (**New Annotation Block**, "Name for the new block:"), and uses it. MoleHill never rewrites your copy.

    **Edit**
    :   Opens the block in Rhino's block editor, and every label using it updates. On the built-in block it first makes a copy, because the built-in block is rewritten on every bake.

    **Built-in**
    :   Appears when a custom block is in use. Goes back to MoleHill's built-in block.

A line under the row says what the block does. For the built-in block: "MoleHill's built-in symbol (fills Prefix, VALUE, Suffix). Use New… or Edit to make one of your own." For your own block it lists the fields it fills, and warns, "but no VALUE or Display field, so no number is drawn", when the block would draw a symbol without a figure. A block name that does not exist in the document is drawn with the built-in symbol, and baking creates the block from it.

### Fields

Edit the block, add a text object, and type a field into it. The fields MoleHill fills are:

| Field | Contents |
|---|---|
| `Display` | Prefix, value and suffix together. |
| `VALUE` | The number alone. |
| `Prefix` | The card's **Prefix**. |
| `Suffix` | The card's **Suffix**. |
| `Unit` | The unit of the value. |
| `Name` | The card's name. |
| `Index` | The label's number in the card. |
| `Distance` | Distance along the curve, for curve placement. |

The text field's formula is `%<UserText("block","VALUE","","")>%`, with the field name in place of `VALUE`. The row's tooltip lists the exact formula for every field. Anything else a block declares keeps its default. <!-- verify: the meanings of Name, Index, Distance and Unit are inferred from their names, not read from the builder -->

A label's size is set by the text it contains: the block is scaled so its value text lands at the annotation style's height, and **Block Scale** multiplies that.

## Parentheses commands

Surveyors bracket a spot height to mark it as a proposed or derived level. Two commands do this on blocks already in the model, without rebuilding anything.

[`mhAddMarkerParentheses`](../commands/mhaddmarkerparentheses.md)
:   Prompts "Select marker blocks to add parentheses". Adds `(` to the start of each selected block's prefix and `)` to the start of its suffix. A block that already has them is left alone.

[`mhRemoveMarkerParentheses`](../commands/mhremovemarkerparentheses.md)
:   Prompts "Select marker blocks to remove parentheses". Removes the first `(` from the prefix and the first `)` from the suffix.

Both take any number of block instances, selected beforehand or at the prompt. They change the selected objects' prefix and suffix only; the Prefix and Suffix on the card still apply to the next rebuild.

## Field codes

Field codes are a separate thing: the table that tells [survey import](../commands/mhimportsurveypoints.md) what each code in a surveyed point file means (a breakline, a boundary, a contour, a spot). They are edited with `mhEditFieldCodes`, the right-click variant of `mhImportSurveyPoints`, in the **Field Codes** dialog.

[`mhEditFieldCodes`](../commands/mheditfieldcodes.md)
:   Opens **Field Codes**. A grid holds one rule per code, with columns **Code**, **Role**, **Layer**, **Closed** and **Note**. **Add** and **Remove** edit the rows; **Restore Defaults** replaces the table with the shipped one; **Import…** and **Export…** read and write a `.json` file; **Save** keeps your edits and **Cancel** discards them.

The **Markers** heading in that dialog is about survey runs, not map symbols: **Start**, **End**, **Arc** and **Close** are the spellings your crew types to begin, end, curve or close a run (several per box, separated by commas), **Continuation** is the suffix that continues a run on a later point, and **Unmatched Codes** is the layer for codes with no rule.

Field codes belong to the survey importer and have no effect on annotation cards. The table is saved per user, not in the document.

## See also

- [Spot Heights](spot-heights.md)
- [Spot Slope](spot-slope.md)
- [`mhImportSurveyPoints`](../commands/mhimportsurveypoints.md)
