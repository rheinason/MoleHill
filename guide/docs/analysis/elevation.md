# Elevation

Colours the terrain by height.

!!! reference "Reference"
    Panel
    :   Analysis ‣ Add Analysis ‣ Elevation

![The Elevation card with its colour ramp open, Auto-fit range ticked and Results showing area.](../images/analysis/elevation-card.webp){ .screenshot }

Elevation turns a terrain into a hypsometric map: low ground in one colour and high ground in another,
with as many bands as you choose. It is the quickest way to read the shape of a site.

## Usage

1. Add an **Elevation** card.
2. Choose a preset (for example **Terrain** for a natural map, or **Cool Warm**).
3. Switch to **Stepped** and set an **Interval** such as 1 m to see height bands.

## Properties

Colour
:   The colour ramp. Default preset **Terrain Spectrum**, **Linear**, **Auto-fit range** on. With
    auto-fit off, set **Min** and **Max** in model units, the lowest and highest elevation mapped.
    Elevation range and interval follow the document's model units. See
    [colour ramps](index.md#colour-ramps).

## Results

Area
:   Surface area of the terrain (3D area, not plan) from the last build.

The collapsed card shows the mapped range, for example "102.4 to Auto".

## Tips and limitations

- To label heights rather than colour them, see [Annotation](../annotation/index.md): contours and spot heights.
- Auto-fit ignores outliers, so a single spike does not flatten the ramp.

## See also

- [Slope](slope.md)
- [Legend](../annotation/legend.md)
