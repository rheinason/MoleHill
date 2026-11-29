# Waterflow from Points

Traces the downhill path water would take from each point you place, and draws it as a curve on the terrain.

!!! reference "Reference"
    Panel
    :   Analysis ‣ Add Analysis ‣ Waterflow from Points

![The Waterflow from Points card with three points assigned, Max Length at No limit and Results showing points and path ends.](../images/analysis/waterflow-card.webp){ .screenshot }

Use it to check where a downspout, a gully or a spring would run: does it reach the drain, or the
neighbour's boundary?

## Usage

1. Put Rhino point objects where water starts, on their own layer if you like.
2. Add a **Waterflow from Points** card and assign them in **Points**.
3. A curve is drawn from each point down the terrain to its end.

![Three blue flow paths running downhill from their start points across the site.](../images/analysis/waterflow-viewport.webp){ .screenshot }

## Properties

Points
:   Point objects or layers used as waterflow starts. Until set, the card warns "Needs start points to
    trace from — set “Points” below."

Max Length
:   Maximum plan length of each path. Blank reads **No limit**, and each path then continues to the
    terrain border or a low point where water cannot go on. Model length.

Color
:   Explicit colour for the curves. Clear it to take the colour from the layer the paths are routed to.

## Results

Points / Paths
:   "N point(s) -> M path(s)".

Ends
:   How the paths ended: "N boundary · N sink · N outside". **Boundary** left the terrain edge, **sink**
    stopped in a closed depression, **outside** means the start point was not over the terrain.

## Tips and limitations

- The card draws lines and never colours the terrain, so it works beside any colouring analysis.
- The eye toggle on the Analysis tab hides the curves.
- A path that ends in a **sink** points at a closed depression. [Ponding](ponding.md) measures it.

## See also

- [Catchments](catchments.md)
- [Ponding](ponding.md)
