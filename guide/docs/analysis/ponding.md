# Ponding

Finds the closed depressions where water would stand, and measures how deep, how large and how much.

!!! reference "Reference"
    Panel
    :   Analysis ‣ Add Analysis ‣ Ponding

![The Ponding card with its default settings and Results showing standing water, deepest depth and volume, and wet area.](../images/analysis/ponding-card.webp){ .screenshot }

Ponding is the check that reports a mistake rather than describing the design: "did I build a bathtub?"
It is worth leaving on while you grade. Ground that drains is left alone, and depressions are coloured
by depth.

## Usage

1. Add a **Ponding** card.
2. Ponds are coloured by depth, outlined at the level they overflow, and marked with a spill point.
3. Raise **Ignore Below** if survey dimples show up as ponds.

![Two ponds coloured by depth with shorelines and spill points, one at the low spot in the south-east corner.](../images/analysis/ponding-viewport.webp){ .screenshot }

## Properties

Colour
:   Colours depressions by how deep the water stands. Default **Cool Warm**, range from zero.
    See [colour ramps](index.md#colour-ramps).

Ignore Below
:   Depressions shallower than this are not reported. A surveyed surface has millimetres of dimple,
    and reporting them makes the check one nobody reads. Model length, default 0.05.

Flat Below
:   As on [Catchments](catchments.md): ground flatter than this drains as one region. Slope unit.
    Default 0.3 degrees.

Shorelines
:   Draws each pond's edge at the level it overflows at. Default on.

Shoreline Color
:   Explicit colour for shorelines. Shown when **Shorelines** is on.

Spill Points
:   Marks where each pond overflows, which is where to cut a channel. Default on.

Spill Color
:   Explicit colour for the spill markers. Shown when **Spill Points** is on.

## Results

The **Results** section starts closed.

Standing water
:   "None — everywhere drains", or "N depression(s)".

Deepest / Volume
:   Deepest standing water, and the total water held in every depression.

Wet area
:   Total water-surface area at each depression's overflow level.

Deepest / Volume and Wet area appear only when there are ponds.

## See also

- [Catchments](catchments.md)
- [Waterflow from Points](waterflow-from-points.md)
