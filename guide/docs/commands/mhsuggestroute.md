# mhSuggestRoute

Suggests up to three different routes between points you pick, over a terrain, trading off distance, steepness and earthworks within a hard maximum grade. You keep the ones you like as ordinary curves.

!!! reference "Reference"
    Command
    :   `mhSuggestRoute`

    Rhino toolbar button
    :   **Suggest Route** (Geometry tab). Right-click runs [mhRelaxRoute](mhrelaxroute.md).

    Related panel
    :   Keep a route, then assign it to a [Grade Path](../modifiers/grade-path.md) card

![Two suggested routes previewed in colour between a start and an end point on a hillside, with the route summary lines and the Keep prompt on the command line.](../images/commands/suggest-route-preview.webp){ .screenshot }

## Usage

1. At **Select the terrain mesh or surface. Press Enter for the active MoleHill terrain**, pick a mesh or surface, or press ++enter++ (or choose `ActiveMoleHillTerrain`) to use the selected terrain's finished build.
2. Pick the points on the terrain. The prompts are **Start point**, then **End point, or a waypoint**, then **Next waypoint or end point. Press Enter when the last point picked is the end**. The `Undo` option removes the last point. The last point picked is the end.
3. The routes are searched and previewed in colour. Press ++esc++ to cancel the search.
4. The prompt reads **Keep which route? Press Enter to keep all** (or **Press Enter to keep the route, or change the options to search again** when only one was found). Choose `Keep1`, `Keep2`, `Keep3` or `KeepAll`, or press ++enter++ to keep all.
5. Change any option to search again with the new setting.

## Options

All options are offered at every prompt, so you can change a setting at any stage.

MaxGrade
:   The steepest grade a route may climb. A hard limit, not a preference. Default 8% (1:12.5). Type a number in the unit shown.

Units
:   `Percent`, `Promille`, `Ratio1toN` or `Degrees`. Shared with the panel. See [Units and slopes](../concepts/units-and-slopes.md).

MinRadius
:   The smallest plan radius at corners. Model units. Default 10 metres, converted to model units. 0 keeps sharp corners.

Simplicity
:   Fewer, broader bends and longer grades, for more earthwork. 0 to 10. Default 2. 0 follows every fold of the ground.

Distance
:   Weight on route length. 0 to 100. Default 1.

Steepness
:   Weight on grade, up to **MaxGrade**. 0 to 100. Default 1.

Earthworks
:   Weight on ground the route cannot follow. 0 to 100. Default 1. At least one of the three weights must be above zero.

CorridorWidth
:   The width cut and fill are measured over. Model units. Default 4 metres, converted to model units. Greater than zero.

CellSize
:   Ground sample spacing for the search. Model units. 0 is automatic. A very small size is coarsened to keep the search fast, and the command line says so.

Alternatives
:   How many routes to look for, 1 to 3. Default 3.

Curve
:   `Exact` or `Smooth`. Default `Smooth`. `Smooth` keeps each route as a fitted curve with a few control points; `Exact` keeps the exact straights and arcs with a vertex at every grade break. Changing it does not search again.

Layer
:   The layer the kept routes go on. Choosing it opens Rhino's layer dialog (**Layer for suggested routes**). Default is the current layer. `UseCurrentLayer` appears once a layer is chosen.

## Results

The command line lists each route with its length, grades and cut and fill: `Suggested routes for MaxGrade <value>...`. Kept routes are added as ordinary curves whose profile already obeys the grade. Each carries its length, grades and cut and fill as object text. The line reads `Added N route curve(s). Edit it freely, then assign one to a Grade Path.` One Undo step (`Suggest Route`).

If no route fits, the command says why, for example that the **MaxGrade** is too low for the ground. If the other routes ran along the same corridor, only one is shown.

## Tips and limitations

- The search works on a sampled copy of the terrain, so very fine ground detail is not followed.
- Settings are remembered for the Rhino session. The layer is remembered per document.
- The routes are suggestions. They do not change any terrain until you assign a curve to a card.

## See also

- [mhRelaxRoute](mhrelaxroute.md)
- [mhInspectCurve](mhinspectcurve.md)
- [Grade Path](../modifiers/grade-path.md)
- [Units and slopes](../concepts/units-and-slopes.md)
