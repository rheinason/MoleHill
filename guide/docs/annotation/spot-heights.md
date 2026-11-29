# Spot Heights

Labels the terrain's elevation at points you pick, at regular stations along curves, or on a plan grid.

!!! reference "Reference"
    Panel
    :   Annotation ‣ Add Annotation ‣ Spot Heights

![The Spot Heights card in Points placement with three points assigned, Label Settings open and Results below.](../images/annotation/spot-heights-card.webp){ .screenshot }
![Plan view of the terrain with spot height labels on a 10 m grid, two decimal places.](../images/annotation/spot-heights-plan.webp){ .screenshot }

## Usage

1. Add a **Spot Heights** card on the **Annotations** tab.
2. Choose a **Placement**: **Points**, **Curves** or **Grid**.
3. Assign the sources the placement asks for (points, curves or closed boundaries). A grid with no boundaries covers the whole terrain.
4. Rebuild. Each label is a block carrying the terrain elevation as its text. The elevation is read from the terrain, not from the source, so a point above or below the surface is projected onto it first.

## Properties

### Placement

These rows have no heading; they sit at the top of the card.

Placement
:   **Points**, **Curves** or **Grid**. Each placement keeps its own sources, so switching to another and back finds them again. Only the active placement's sources are drawn.

    - **Points**: labels at picked points, and at the edit points of picked curves.
    - **Curves**: labels at regular stations along picked curves.
    - **Grid**: labels on a regular plan grid, inside closed boundaries or across the whole terrain.

Points
:   (Placement **Points**.) Points, and curves whose edit points are labelled, projected onto the terrain.

Curves
:   (Placement **Curves**.) Curves sampled at regular stations for elevation labels.

Interval
:   (Placement **Curves**.) Distance along each curve between stations. Default 10 m.

Boundaries
:   (Placement **Grid**.) Closed plan curves limiting the grid. Leave empty to cover the whole terrain.

Grid Spacing
:   (Placement **Grid**.) Distance between grid nodes. Smaller spacing gives more labels. Default 5 m.

### Label Settings

Closed by default.

Block
:   The block drawn at each label. Leave on the built-in block, pick any block in this document, or copy the built-in one to make your own and edit it with Rhino's block editor. See [Label blocks](markers.md#label-blocks).

Decimals
:   Decimal places in the label: **Whole number**, **1 decimal place**, **2 decimal places** (default on this card), **3 decimal places** or **Compact**.

Prefix
:   Text placed before the value in the block's Display field. Empty by default.

Suffix
:   Text placed after the value and unit in the Display field. Empty by default.

Block Scale
:   Multiplies the block's size, which is derived from the annotation style. Default 1; minimum 0.01.

Color
:   Overrides the colour of the label blocks. Clear it to take the colour from the Markers layer.

Text Size
:   Read-only. The annotation style and its text height. Labels are sized from it, and **Block Scale** multiplies that.

## Results

Points / Labels
:   (**Points**) "N source(s) -> M label(s)".

Curves / Labels
:   (**Curves**) "N curve(s) -> M label(s)".

Grid / Labels
:   (**Grid**) "N boundary(ies) -> M label(s)", or "Whole terrain -> M label(s)".

Min / Max
:   The lowest and highest elevation among the labels, at the card's decimals, or "No samples".

## Tips and limitations

- To add a bracket or a unit to the value, use **Prefix** and **Suffix**. To add or remove brackets on blocks already drawn, see [`mhAddMarkerParentheses`](../commands/mhaddmarkerparentheses.md).
- A grid labels every node on the terrain, so keep **Grid Spacing** a sensible multiple of the text size or the labels overlap.
- The labels sit on the Markers layer of the terrain's layer tree.

## See also

- [Spot Slope](spot-slope.md)
- [Markers](markers.md)
- [Elevation analysis](../analysis/elevation.md)
