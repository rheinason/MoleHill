# mhInspectCurve

Opens the Inspect Curve window: an elevation profile of a curve coloured by grade, elevation, cut and fill or plan radius, with checks, measurements and an event list. It reads the curve and does not change it.

!!! reference "Reference"
    Command
    :   `mhInspectCurve`

    Rhino toolbar button
    :   **Inspect Curve** (Geometry tab)

    Related panel
    :   Curves assigned to [Grade Path](../modifiers/grade-path.md); the cut and fill figures use the selected terrain

![The Inspect Curve window next to a viewport: profile coloured by grade, a failing Maximum grade check, two Sharp radius events, and the matching ribbon on the curve.](../images/commands/inspect-curve-form.webp){ .screenshot }

## Usage

1. At **Select curve to inspect**, pick a curve (or preselect it).
2. The **Inspect Curve** window opens on the right of the active view and the curve is drawn in the viewport with a ribbon coloured to match.
3. Hover over the profile: a marker travels along the curve in the viewport.
4. Run the command again, or press **Pick curve** in the window, to inspect a different curve. The window stays open and retargets.

## The window

The window is divided into headed sections.

Elevation profile
:   The curve's height against distance in plan. A list above it picks what colours it: **Grade**, **Elevation**, **Cut / fill** or **Plan radius**. The same colouring is drawn on the curve in the viewport.

Checks
:   One line per rule: **Maximum grade**, **Minimum plan radius**, **Vertical grade change** and **Terrain coverage**. Each shows a coloured chip (green passing, amber for a rule set to Report that is exceeded, red for a rule set to Warn that is exceeded), the value the curve has and the limit. Click a failing line to zoom to its first occurrence. **Rule limits** opens the thresholds: each rule has a mode (`Off`, `Report`, `Warn`) and a limit you can type. The slope limit is read in your chosen slope unit. Limits are remembered with your settings.

Measurements
:   Length, height range and similar figures for the curve.

Events
:   A list of notable points along the curve (grade breaks, tight bends, places where the terrain is missing). Click one to zoom to it.

Display
:   Checkboxes **Ribbon**, **Labels**, **Events** and **Terrain** show or hide parts of the viewport overlay. The **Label** button places a text label at a point you pick on the curve; the list beside it chooses its content: **Elevation**, **Grade**, **Station**, **Cut / fill**, **Sta + elev** or **Elev + grade**.

Buttons at the top: **Pick curve** and **Close**.

## Results

The command itself changes nothing. The **Label** button adds text dots to the document. While a long section is open (see [mhEditProfile](mheditprofile.md)) the window shows the section's plan curve with **Accept changes** and **Cancel**, and a **Keep smooth** checkbox.

## Tips and limitations

- Cut and fill figures and **Terrain coverage** need an active terrain with a current build. Without one those rows read n/a.
- Closing the window removes the viewport overlay.
- Rule limits are per user, not per document.

## See also

- [mhEditProfile](mheditprofile.md)
- [mhSlopeCurveSection](mhslopecurvesection.md)
- [Units and slopes](../concepts/units-and-slopes.md)
