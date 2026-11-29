# Slope

Colours the terrain by how steep each face is, in the slope unit you choose.

!!! reference "Reference"
    Panel
    :   Analysis ‣ Add Analysis ‣ Slope

![The Slope card expanded with Units set to Percent, the ramp closed and Results showing Min / Avg / Max.](../images/analysis/slope-card.webp){ .screenshot }

Slope is the first thing to check on a design: where a road is too steep, where a lawn is too steep to
mow, where a bank needs a retaining wall. Each triangle of the terrain is coloured by its own gradient,
so a graded pad shows as a flat patch and a batter as a band.

## Usage

1. Add a **Slope** card. The terrain is coloured at once if no card above it already colours it.
2. Pick the display unit in **Units**.
3. Open **Edit ramp** under **Mapping** to change the colours, or switch to **Stepped** to
   see bands, for example one band per 5% (a **Stepped** ramp with Interval 5).
4. Read the extremes in the card's **Results**.

![The site coloured by slope in 5% bands, with the legend beside it.](../images/analysis/slope-viewport.webp){ .screenshot }

## Properties

### Units and colour

Units
:   How slope is shown on this card, in its ramp and results: **Percent** (default), **Promille**,
    **Ratio** or **Degrees**. **Ratio** is rise over run as a decimal, so 1:3 shows as 0.333. Switching unit
    converts the card's range and interval so the colouring does not change.

Colour
:   The colour ramp. Default preset **Terrain Spectrum**, **Linear**, with **Auto-fit range** on. The
    range always starts at zero. See [colour ramps](index.md#colour-ramps).

## Results

Min / Avg / Max
:   The flattest, area-weighted average and steepest slope of the terrain on the last build, in the
    card's unit.

The collapsed card shows the mapped range, for example "0.0% to Auto".

## Tips and limitations

- Slope is per face, so a coarse mesh shows a faceted result. A [Remesh](../modifiers/remesh.md)
  modifier above gives a smoother picture without changing the design.
- Use **Stepped** with **Interval** equal to a design limit (for example 5%) to turn the map into a
  pass/fail picture. For an actual standards check, use [Gradient Compliance](gradient-compliance.md).
- Only one card colours the terrain at a time. See [One colouring at a time](index.md#one-colouring-at-a-time).

## See also

- [Aspect](aspect.md)
- [Gradient Compliance](gradient-compliance.md)
- [Legend](../annotation/legend.md)
