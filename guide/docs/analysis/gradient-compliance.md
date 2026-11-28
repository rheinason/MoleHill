# Gradient Compliance

Checks level areas and accessible routes against an accessibility standard, and colours the terrain pass, report or fail.

!!! reference "Reference"
    Panel
    :   Analysis ‣ Add Analysis ‣ Gradient Compliance
    Command
    :   [`mhInspectCurve`](../commands/mhinspectcurve.md) (the same three rule states on a single curve)

<!-- shot: analysis/gradient-compliance-card | Gradient Compliance card expanded: Standard ADA 2010 (US), one level area and one route assigned, Level Areas and Routes sections open, Results showing four rows -->

This is not a slope map with a threshold. Accessibility rules are measured with a level over a length,
and for routes split by direction of travel. The card measures that way. The colours are verdicts, not
positions on a scale, so there is no colour ramp.

## Usage

1. Draw closed curves around landings, turning spaces and plazas (level areas) and open curves along the
   centre of accessible paths (routes).
2. Add a **Gradient Compliance** card and choose the **Standard**.
3. Assign the curves in **Areas** and **Curves**.
4. Read the colours: green passes, amber is reported, red fails, blue is an allowed ramp, teal is a
   landing, grey is unchecked.

<!-- shot: analysis/gradient-compliance-viewport | Terrain with a level landing partly red, a route showing green walk, blue ramp and teal landing, Legend visible -->

A new card follows the standard already used elsewhere in the document, so the country is chosen once
per project.

## Properties

### Standard

Standard
:   The standard the limits come from: **ADA 2010 (US)** (the default for a new document),
    **Approved Doc M Vol 2 (England)** or **Custom**. Choosing one copies its limits into this card, so
    a later plug-in update cannot change a project's verdict. Every limit stays editable, and an edited
    standard is marked "(modified)". Choosing **Custom** keeps the current numbers but drops their
    claim to a source. A note under the card heading names the source clauses.

Measure Over
:   The length the gradient is averaged over, like a level laid on the ground. Zero measures each
    triangle alone, which fails survey landings a level would pass. Model length, default 1.5.

Level Limit
:   The steepest a level area may be in any direction, and the slope below which a stretch of route
    counts as a landing. Typed in any slope unit: `1:48`, `2.08%` and `1.19deg` are the same limit.
    Shown while either rule is on.

### Level Areas

Areas
:   Closed curves around landings and turning spaces. A curve inside another makes a hole.

Level Rule
:   **Off** ignores level areas. **Show** marks ground over the limit in amber, as information.
    **Warn** marks it red, as a failure.

### Routes

Curves
:   Curves along the centre of accessible routes. Slope along a route is running slope, allowed up
    to the ramp limit. Slope across is cross slope. Drawing direction does not matter.

Route Width
:   Width of the corridor checked along each route, centred on the curve. Model length, default 1.5.

Route Rule
:   **Off**, **Show** or **Warn**, as for level areas. Ramps within the limit show blue either way.

### Route Limits

A closed section, shown when **Route Rule** is not **Off**.

Walk Limit
:   Steepest running slope that is still a walk. Steeper, up to the ramp limit, is a ramp.

Ramp Limit
:   Steepest running slope allowed at all. Steeper fails.

Cross Limit
:   Steepest a route may fall across its direction of travel.

Landing Min
:   Shortest level stretch of a route that counts as a landing. Landings are found along the routes,
    not drawn.

Walk Max Rise
:   Most a walk may climb between landings. Zero means no limit.

Ramp Max Rise
:   Most a ramp run may climb between landings. Zero means no limit.

Ramp Goings
:   A table of the longest ramp run allowed at each gradient. Add rows with the add button; each row
    is a **Gradient** and an **Up To** going, shown gentlest first. An empty table reads "No limit".
    With more than one row, **Interpolate** lets a gradient between two rows take a going between
    theirs, as Approved Document M allows.

Preset values: ADA 2010 uses 1:48 level and cross limits, 1:20 walk, 1:12 ramp, 760 mm ramp rise and
1525 mm landings. Approved Doc M uses 1:60 level, 1:40 cross, 1:20 walk, 1:12 ramp, 500 mm rise,
1.5 m landings and goings of 10 m at 1:20, 5 m at 1:15 and 2 m at 1:12.

## Results

Level Result
:   "N of M fails" (Warn) or "over the limit" (Show), or "All M within the limit".

Level Steepest
:   The steepest averaged gradient found in any level area, in any direction.

Route Result
:   Running and cross failures separately, of the checked corridor area. Ground failing both counts in each.

Route Ramps
:   Route ground steeper than a walk but within the ramp limit.

Route Steepest
:   The steepest running and cross slope on any route.

Route Runs
:   Whether runs are within rise and going limits, how many landings were found, and the largest rise.

"None checked" appears when no terrain lies inside a level area or route corridor, or the rules are off.

## Tips and limitations

- Where a level area and a route overlap, the level area wins and the preview uses its rule.
- A standard whose published text could not be checked is not offered. Start from **Custom** and enter
  your own limits.

## See also

- [Slope](slope.md)
- [`mhInspectCurve`](../commands/mhinspectcurve.md)
