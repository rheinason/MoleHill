# mhRelaxRoute

Takes a route you sketched and relaxes it over the terrain like an elastic band, live, towards a route the search would price well. You steer it by dragging, pin points, and tune the compromise on a floating panel.

!!! reference "Reference"
    Command
    :   `mhRelaxRoute`

    Rhino toolbar button
    :   None of its own. It is the right-click macro of the **Suggest Route** button (Geometry tab), tooltip "Relax Route (sketch a route; it relaxes over the terrain)".

    Related panel
    :   Keep the result, then assign it to a [Grade Path](../modifiers/grade-path.md) card

<!-- shot: commands/relax-route-form | Floating Relax Route panel beside a viewport: score, Max grade / Min radius / Corridor width fields, Balance triangle, Keep to sketch and Plainness sliders, issue list, Help me find a route button; viewport shows the sketch ghost and the relaxed route with pins -->

## Usage

1. At **Select the sketched route**, pick a curve.
2. At **Select the terrain mesh or surface. Press Enter for the active MoleHill terrain**, pick a terrain or press ++enter++ for the active one. The sketch must lie over the terrain.
3. The terrain is sampled (press ++esc++ to cancel), then the **Relax Route** panel opens and the route starts relaxing.
4. The prompt reads **Drag the route or its pins to steer it, click a pin to release it; settings are on the panel. Enter keeps the route, Esc cancels**. Drag the route to add a pin and pull it; drag a pin to move it; click a pin to release it.
5. Press ++enter++ or **Keep** to add the route. ++esc++ or **Cancel** leaves without adding anything.

## The Relax Route panel

The top shows a score line (it starts at "as your sketch"), a short history of the score and a status line.

Max grade
:   The steepest the route may climb. Type it in any slope unit: `8%`, `80prom`, `1:12.5` or `4.6deg`.

Min radius
:   The tightest bend, in model units. 0 for none.

Corridor width
:   The road's width, over which cut and fill are measured.

Balance
:   A triangle of three weights: distance, steepness and earthworks. Drag inside it to change the compromise.

Keep to sketch
:   How firmly the route keeps to your sketch. Loose lets it find its own way between the pins.

Plainness
:   Plainer means fewer, broader bends and longer grades, for more earthwork.

Help me find a route
:   Searches for a route near your sketch and through your pins. It finds switchbacks a sketch has no room for. The route keeps relaxing from the result.

Start over
:   **Release pins** frees every pin except the ends. **Back to sketch** restarts from the sketch as drawn, with its pins.

Layer
:   The layer the kept route goes on. Shows **Current layer** by default.

Keep, Cancel
:   Add the route, or leave without adding anything.

Below the settings the panel lists the route's figures, the curve it will add, and any issues, such as grade over the limit or deep cut and fill (more than 1 metre).

## Options

The command line carries the same route options as [mhSuggestRoute](mhsuggestroute.md), except **Alternatives** and **Curve** (the kept curve is always the fitted one), and with **Fidelity** (0 to 100, default 1) in place of the **Keep to sketch** slider: `MaxGrade`, `Units`, `MinRadius`, `Simplicity`, `Distance`, `Steepness`, `Earthworks`, `Fidelity`, `CorridorWidth`, `CellSize`, `Layer`.

## Results

Keep adds one curve with only the control points it needs, named like `Relaxed route (<length>, max <grade>)`, with its length, grades and cut and fill as object text. The sketch is left as it was. One Undo step (`Relax Route`). The command line prints the score and the figures.

## Tips and limitations

- If the sketch leaves the terrain, the command reports where and stops: `The sketch leaves the terrain near (x, y). Draw it over the terrain.`
- Typed values that cannot be read (a slope or a length) are refused on the command line and the old value stays.
- The route is only a suggestion; no terrain changes until you assign the curve.

## See also

- [mhSuggestRoute](mhsuggestroute.md)
- [mhInspectCurve](mhinspectcurve.md)
- [Grade Path](../modifiers/grade-path.md)
