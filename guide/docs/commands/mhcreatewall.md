# mhCreateWall

Draws a wall rail and generates its parallel companion rail, offset sideways and vertically. The pair is the input for a Retaining Wall card.

!!! reference "Reference"
    Command
    :   `mhCreateWall`

    Rhino toolbar button
    :   **Create Wall** (Geometry tab)

    Related panel
    :   [Retaining Wall](../modifiers/retaining-wall.md) card (it pairs open wall rails)

## Usage

1. At **Start wall rail**, click the first point.
2. At **Place wall rail point or press Enter to finish**, click further points. A preview shows both rails and a dot such as `1 Right, ΔZ 1` at the pointer.
3. Press ++enter++ to finish. At least two points are needed, otherwise the command reports `A wall requires at least two points.`

## Options

PlanOffset
:   Sideways distance from your rail to the generated rail. Model units. Default 1 metre, converted to model units. Greater than zero.

HeightOffset
:   Height difference between the two rails. Model units. Default 1 metre, converted to model units. Positive puts the generated rail above your rail; negative below.

Side
:   `Right` or `Left`. Default `Right`. Which side of your rail the generated rail goes, looking along the direction you drew.

## Results

Two polylines are added: the rail you drew and the generated rail. Both are ordinary curves; the command does not add a terrain card. One Undo step (`Create Wall Rails`). Assign the two rails to the Retaining Wall card as its top and toe.

## Tips and limitations

- Options can be changed between points and apply to the whole wall.
- Run [mhOffsetFeature](mhoffsetfeature.md) instead to offset an existing curve.

## See also

- [mhOffsetFeature](mhoffsetfeature.md)
- [Retaining Wall](../modifiers/retaining-wall.md)
