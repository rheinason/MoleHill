# Annotation

Annotations draw what is already on the terrain: contour lines, elevation and slope labels, grade callouts, sections, a legend and a quantity table. They are the drawing you put on a sheet.

!!! reference "Reference"
    Panel
    :   **Annotations** tab ‣ **Add Annotation**

<!-- shot: annotation/tab-overview | Annotations tab of a terrain with a Contours card and a Spot Heights card collapsed above the Text Style row, default width -->

## Annotation or analysis

An [analysis](../analysis/index.md) *evaluates* the terrain: its result is a measurement, such as a slope colouring or a cut and fill volume. An annotation *describes* the terrain: its result is drawing. The two live on separate tabs and never depend on each other, with two deliberate exceptions that read an analysis's result without changing it. The [Legend](legend.md) keys the analysis that colours the terrain, and the [Report Table](report-table.md) draws what the analyses measured.

## The types

| Annotation | What it draws |
|---|---|
| [Contours](contours.md) | Contour lines at a fixed interval, with major and minor levels and optional labels. |
| [Spot Heights](spot-heights.md) | Elevation labels at points, along curves or on a grid. |
| [Spot Slope](spot-slope.md) | Slope labels with downhill arrows at points, along curves or on a grid. |
| [Grade Callout](grade-callout.md) | The grade between the two ends of a curve, as `1:n` and a percentage. |
| [Section Cut](section-cut.md) | The terrain profile cut along a line. |
| [Section Along Curve](section-along-curve.md) | An unrolled profile that follows a curve. |
| [Cross-Sections](cross-sections.md) | Unrolled cuts across a path at regular stations, laid out in a grid. |
| [Report Table](report-table.md) | The terrain's measured quantities, drawn as a table. |
| [Legend](legend.md) | A key to the colours on the terrain. |

Older documents may also carry [markers](markers.md), the predecessor of the spot label cards.

## Adding and managing cards

Click **Add Annotation** at the top of the tab. A list opens with a search box: type to filter, use ++up++ and ++down++ to move, ++enter++ to add and ++esc++ to close. The new card goes to the top of the stack. Every card has the usual header controls: a name you can edit, a checkbox, a drag handle to reorder, **Duplicate** and **Delete**. See [The panel](../interface/index.md) for how cards work.

Until a card has what it needs, a warning at the top of its body says so, for example "Needs a curve to cut along". The card shows **Rebuild required** under **Results** until the terrain has been built once.

## Visibility

An annotation is the drawing, so it has no terrain-level eye button. The checkbox on each card is the only visibility control: untick it and that card's output is not drawn or baked. The eye on the Analysis tab hides analysis colours and outputs only; it never hides an annotation.

## Text style

Every label, section and table on a terrain is drawn in one Rhino annotation style (a dimension style), chosen in the **Text Style** row under the Add button.

Text Style
:   The annotation style the terrain's text is drawn in. The row below it reads out the style's current text height and font, for example "2.5 m text · Arial". Choosing another style redraws the terrain. The style belongs to the layer template, so every terrain on the same template is redrawn.

**Edit…**
:   Opens Rhino's Document Properties. Choose **Annotation Styles** and edit the style there.

MoleHill stores no text size of its own. Change the height in the style and the whole terrain redraws. Each card's **Text Size** row only reports which style it follows and how big that is. The style also fixes the *alignment* of generated text, but a label that is meant to sit against an edge, such as a right-aligned figure in a table column, keeps its own alignment.

Because the style sets the size, text on a bake is exactly the size you saw in the preview. Spacing and rules in a card, such as a table's **Column Gap**, are written as multiples of the text height so a drawing stays in proportion when you change the style.

!!! note "Older documents"
    A card saved before schema 27 keeps the fixed text height it had. Its **Text Size** row says "Fixed height from an older document." (or "Fixed: Block Scale is absolute." on a label card) and offers **Follow Style** to hand sizing back to the style.

## Layers and baking

Each annotation draws on a layer chosen by its role, inside the terrain's own layer tree (for example the contours go to `Contours::Major` and `Contours::Minor`). A card's **Color** row overrides the layer colour for that card; clear it to take the colour from the layer. See [Layers](../concepts/layers.md).

Annotations bake like the rest of the terrain's output: the objects keep the layer, colour and annotation style they previewed with. Blocks used by spot labels are created in the document on bake.

## See also

- [Analysis](../analysis/index.md)
- [Layers](../concepts/layers.md)
- [Markers](markers.md)
