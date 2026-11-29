# Contours

Draws contour lines across the terrain at a fixed vertical interval, with major and minor levels and optional elevation labels.

!!! reference "Reference"
    Panel
    :   Annotation ‣ Add Annotation ‣ Contours

![The Contours card with Interval 1, Base Elevation 0, Major Every 5, labels on every fifth contour, and Results showing curves and levels.](../images/annotation/contours-card.webp){ .screenshot }
![Plan view of the terrain with minor and major contours and labels on the major ones.](../images/annotation/contours-plan.webp){ .screenshot }

## Usage

1. Select a terrain and open the **Annotations** tab.
2. Click **Add Annotation** and choose **Contours**.
3. Set **Interval** to the vertical distance between lines.
4. Tick **Label Contours** if you want elevation text on the lines.
5. Rebuild the terrain. The contours appear in the viewport and **Results** reports the number of curves and the lowest and highest level.

Contours are cut from the terrain's final mesh, so they follow every modifier above them. Changing a row on this card updates the contours without rebuilding the rest of the terrain.

## Properties

The card's rows, in order. The card has no heading before **Appearance**.

Interval
:   Vertical spacing between contour levels, in model units. Default 1 m (converted to the document's units). Smaller values give more lines and more work.

Base Elevation
:   The elevation the levels are stepped from: one level falls exactly on it and every **Interval** above and below. It is not a lower cut-off, so levels continue below it. Default 0.

Major Every
:   How often a level is major (an index contour). 5 makes every fifth level major, the usual survey convention; 1 makes every contour major. Default 5.

Label Contours
:   Places elevation text along the contour curves. Off by default. **Label Interval**, **Label Every**, **Label Decimals** and **Text Size** appear only while this is on.

Label Interval
:   The distance along a contour between repeated labels. 0 places one label per contour curve. Default 0.

Label Every
:   How often a level is labelled: 5 labels every fifth level, 1 labels every level. Default 1.

Label Decimals
:   Decimal places in the label: **Whole number**, **1 decimal place**, **2 decimal places** (default), **3 decimal places** or **Compact**.

Text Size
:   Read-only. Names the annotation style and its text height; the labels are drawn at that height. See [Text style](index.md#text-style).

### Appearance

Closed by default.

Color
:   Overrides the colour of the contour lines. Clear it to take the colour from the contour layers.

Separate Layers
:   On by default. Sends major and minor contours to separate `Contours::Major` and `Contours::Minor` sublayers, so print width and linetype are set per layer in Rhino. Off puts them on one layer.

## Results

Curves
:   "N curve(s) across M level(s)" from the last build.

Levels
:   The first and last contour elevations drawn, or "No contour levels intersected the terrain".

The collapsed card summarises the same, for example "42 curves · 1 @ 0" (interval @ base elevation).

## Tips and limitations

- Separate major and minor layers are how a contour drawing gets its hierarchy: set a heavier print width on the major layer and a lighter one on the minor layer, rather than changing colour on the card.
- Labels are text, so their size comes from the annotation style, not from the card.
- A very small **Interval** on a large terrain produces many curves. Raise the interval to keep the drawing readable and the build quick.

## See also

- [Spot Heights](spot-heights.md)
- [Layers](../concepts/layers.md)
- [Terrain to Curves](../commands/mhterraintocurves.md), which converts a terrain into editable contour and crease curves
