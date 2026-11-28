# Catchments

Splits the terrain into catchments, the areas that drain to the same outlet, and colours each one differently.

!!! reference "Reference"
    Panel
    :   Analysis ‣ Add Analysis ‣ Catchments

<!-- shot: analysis/catchments-card | Catchments card expanded: Flat Below default, Merge Below 1%, Boundaries ticked, Flow Paths ticked, Results showing Catchments and Closed depressions -->

Catchments shows where rain landing on any point goes. It is the map behind a drainage design: how
many separate outlets, which one is largest, and whether any ground has nowhere to drain.

The colours are categories, one per catchment, not a scale, so the card has no colour ramp.

## Usage

1. Add a **Catchments** card.
2. Each catchment gets its own colour on the terrain, with its boundary drawn.
3. If there are too many small ones, raise **Merge Below**.

<!-- shot: analysis/catchments-viewport | Terrain coloured in four categorical catchments with boundaries and one flow path per catchment -->

## Properties

Flat Below
:   Ground falling less steeply than this is treated as level and drains as one region, rather than
    face by face. Shown and typed in your slope unit. Default 0.3 degrees (about 0.5%). Raise it if a
    level pad breaks up into slivers; lower it if two areas that drain differently are merged. Shared
    with [Ponding](ponding.md): set them alike and the terrain is routed once.

Merge Below
:   Catchments smaller than this share of the terrain are absorbed into the one they spill into.
    Percent, 0 to 100, default 1. It is a share rather than an area so the same setting works on a
    plot and on a quarry. Zero keeps every catchment, which on a survey means hundreds of slivers.

Boundaries
:   Draws each catchment's boundary as a closed polygon. Default on.

Boundary Color
:   Explicit colour for the boundaries. Clear it to take the layer's colour. Shown when
    **Boundaries** is on.

Flow Paths
:   Draws each catchment's longest flow path, from its high point to its outlet. Default off.

Path Color
:   Explicit colour for the flow paths. Shown when **Flow Paths** is on.

## Results

Catchments
:   How many were resolved after small ones merged, and the largest area, for example
    "7 · largest 1,840 m²".

Closed depressions
:   "None", or "N — water has nowhere to go". A closed depression is a catchment with no outlet,
    which is usually a grading mistake.

Drawn
:   "N curve(s)", shown when boundaries or flow paths are on.

## See also

- [Ponding](ponding.md)
- [Waterflow from Points](waterflow-from-points.md)
