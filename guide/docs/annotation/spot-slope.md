# Spot Slope

Labels the terrain's slope, with a downhill arrow, at points you pick, at regular stations along curves, or on a plan grid.

!!! reference "Reference"
    Panel
    :   Annotation ‣ Add Annotation ‣ Spot Slope

<!-- shot: annotation/spot-slope-card | Spot Slope card, Placement Grid, Grid Spacing 5, Units Percent, Label Settings open; panel crop -->
<!-- shot: annotation/spot-slope-plan | Plan view of a 40 x 40 m terrain falling about 8 percent to the east, Grid placement, arrows pointing downhill with percent labels -->

## Usage

1. Add a **Spot Slope** card on the **Annotations** tab.
2. Choose a **Placement** and assign its sources, as for [Spot Heights](spot-heights.md).
3. Choose the **Units** the labels are written in.
4. Rebuild. Each label is a block showing the slope and an arrow pointing downhill.

A grid placement does the job the old Flow Arrows card did.

## Properties

### Placement

These rows have no heading; they sit at the top of the card.

Placement
:   **Points**, **Curves** or **Grid**. Each placement keeps its own sources.

    - **Points**: labels at picked points, and at the edit points of picked curves.
    - **Curves**: labels at regular stations along picked curves.
    - **Grid**: labels on a regular plan grid, inside closed boundaries or across the whole terrain.

Points
:   (Placement **Points**.) Points, and curves whose edit points are labelled, projected onto the terrain before slope is read.

Curves
:   (Placement **Curves**.) Curves sampled at regular stations for slope labels.

Interval
:   (Placement **Curves**.) Distance along each curve between stations. Default 10 m.

Boundaries
:   (Placement **Grid**.) Closed plan curves limiting the grid. Empty covers the whole terrain.

Grid Spacing
:   (Placement **Grid**.) Distance between grid nodes. Default 5 m.

### Value and arrow

These rows follow the placement rows, before **Label Settings**.

Units
:   **Percent** (default), **Promille**, **Ratio** or **Degrees**. This unit belongs to the drawing and is stored with the terrain. It is separate from the slope unit you type into slope fields, which is a per-user preference.

Flip Arrow
:   Turns the arrows 180 degrees, to point uphill, for offices that draw them that way. Off by default, so arrows point downhill.

### Label Settings

Closed by default. **Block**, **Decimals**, **Prefix**, **Suffix**, **Block Scale**, **Color** and **Text Size** work as on [Spot Heights](spot-heights.md#label-settings). The default **Decimals** here is **1 decimal place**.

## Results

Points / Labels, Curves / Labels, Grid / Labels
:   Sources resolved and labels placed, as for Spot Heights.

Min / Avg / Max
:   The smallest, mean and largest slope among the labels, in the card's **Units**, or "No samples".

## Tips and limitations

- Put a grid over a [Slope analysis](../analysis/slope.md) colouring to show the colours and the numbers together.
- The **Units** row writes the value in the unit you pick for this card. See [Slope units](../concepts/units-and-slopes.md) for how slope is entered elsewhere.

## See also

- [Spot Heights](spot-heights.md)
- [Grade Callout](grade-callout.md)
- [Slope analysis](../analysis/slope.md)
