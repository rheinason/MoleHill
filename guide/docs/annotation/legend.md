# Legend

Draws a key to the colours currently on the terrain, so the analysis colouring can go on a sheet with its scale.

!!! reference "Reference"
    Panel
    :   Annotation ‣ Add Annotation ‣ Legend

<!-- shot: annotation/legend-card | Legend card above a Slope analysis card that is colouring the terrain; card shows Colouring "Slope", Layout Vertical, Appearance closed; panel crop -->
<!-- shot: annotation/legend-plan | Plan view of a terrain coloured by a Slope analysis, with the Legend drawn beside it: title, swatch column and value labels, highest values at the top -->

## Usage

1. Turn on an [analysis](../analysis/index.md) that colours the terrain, such as Slope, Elevation, Cut / Fill, Aspect, Ponding, Gradient Compliance or Curvature.
2. Add a **Legend** card on the **Annotations** tab.
3. The **Colouring** row names the analysis the legend keys. Change the **Title**, **Layout** or **Insertion Point** if you want.

There is no analysis picker: the legend keys whatever colours the terrain, because that is the only colouring in the drawing. To key a different analysis, enable it, or move it above the others in the Analysis tab.

The legend follows the analysis's colour card. Edit the ramp there and the key redraws straight away, without a rebuild of the terrain.

## Properties

### On the card

Colouring
:   Read-only. The analysis currently colouring the terrain, or "None". The card says "Keys “Slope”, the analysis colouring the terrain, and follows its colour card" when it has one.

Title
:   Heading drawn above the key. Leave empty to use the analysis's name and unit, shown greyed.

Layout
:   **Vertical** (default) stacks the key with the highest values at the top. **Horizontal** runs it left to right, for a key along the foot of a sheet.

### Appearance

Closed by default.

Swatch Size
:   Size of each swatch, and the width of a gradient strip, as a multiple of the text height. Default 1.5; minimum 0.5.

Strip Length
:   Length of a gradient strip, as a multiple of the text height. Stepped and threshold colourings draw one swatch per band instead. Default 12; minimum 2.

Color
:   Override colour for the text and outlines. Unset draws them in the Legend layer's colour. The swatches always show the analysis's own colours.

Text Size
:   Read-only. The annotation style and its text height.

Insertion Point
:   Top-left corner of the drawn key. **Pick Point** to pick it, or leave it to place itself beside the terrain, level with its foot.

## Results

The Legend has no **Results** section: it is drawn with the preview colouring, not by the build. Its collapsed summary reads "keys" followed by the analysis name, or "nothing to key".

## Tips and limitations

- When nothing can be keyed the card says why:
    - "Nothing colours the terrain — enable a Slope, Elevation, Cut/Fill, Aspect, Ponding, Gradient Compliance or Curvature analysis for the legend to key."
    - "Analysis colours are hidden (the Analysis tab's eye), so there is nothing on the terrain to key."
    - A Catchments analysis colours each basin apart, so there is no scale; move a ramp-coloured analysis above it.
- Gradient Compliance and landform Curvature colourings are keyed with their own categories rather than a ramp.
- The legend is drawn in the terrain's annotation style, so its size follows the style.

## See also

- [Analysis](../analysis/index.md)
- [Slope analysis](../analysis/slope.md)
- [Text style](index.md#text-style)
