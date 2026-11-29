# Aspect

Colours the terrain by the compass direction each face drains towards.

!!! reference "Reference"
    Panel
    :   Analysis ‣ Add Analysis ‣ Aspect

![The Aspect card expanded, showing the Flat Below threshold and Results with Facing and Flat.](../images/analysis/aspect-card.webp){ .screenshot }

Aspect tells you which way a slope faces: where the sun lands on a garden, which banks shed water
towards the street. It is the direction water would run down the face, measured from the document's
north (see [`mhSetSunNorth`](../commands/mhsetsunnorth.md) if your model north is not Y).

## Usage

1. Add an **Aspect** card.
2. The terrain is coloured in eight compass sectors. Flat ground is grey.
3. Raise **Flat Below** if survey noise on a level pad shows as a hillside.

![The site coloured by aspect, with the mound split into direction sectors and the flat pad grey.](../images/analysis/aspect-viewport.webp){ .screenshot }

## Properties

### Colour

Colour
:   Default preset **Aspect Wheel**, in **Constant** mode with a 45 degree interval, which gives eight
    crisp sectors (north, north-east and so on). Switch to **Linear** for a continuous wheel. The
    wheel closes on itself, so there is no seam at north. The range is the full compass and cannot be
    narrowed.

### Flat Below

Flat Below
:   Ground flatter than this has no direction to report and is drawn neutral grey. Shown and typed in your
    slope unit. Default 1 degree (about 1.7%). Raise it to stop survey noise on a level pad reading as
    a hillside.

## Results

Facing
:   The plan-area-weighted mean direction the terrain drains towards, for example "SW (225°)", or
    "None — no mean direction" when the faces cancel out.

Flat
:   How many faces were too flat to have an aspect, for example "1,204 of 18,960 (6%)".

## Tips and limitations

- Aspect follows the document's north. After you change it, aspect rebuilds by itself.
- Grey faces are not "north". They are simply too flat to read.

## See also

- [Slope](slope.md)
- [Legend](../annotation/legend.md)
