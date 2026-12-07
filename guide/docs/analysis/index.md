# Analysis

The **Analysis** tab measures the terrain: how steep it is, which way it faces, how much earth your grading moves, where water goes and where it stands.

An analysis never changes the terrain. It reads the finished mesh and gives back a measurement, either
as colour painted on the terrain, as a few figures on its card, or as drawn lines such as water paths
and catchment boundaries.

![The Analysis tab with a Slope card in Preview above a Cut / Fill card, beside the terrain coloured by slope with its legend.](../images/analysis/tab-overview.webp){ .screenshot }

## Analysis and annotation

MoleHill keeps two families of content apart, and each has its own tab.

- An **analysis** *evaluates* the terrain. The result is a measurement: slope, elevation, cut and
  fill, a catchment, a pond.
- An **annotation** *describes* it. The result is drawing: contours, spot labels, callouts, sections,
  a legend, a report table. See [Annotation](../annotation/index.md).

The two are peers. An analysis can be switched on and off with the eye icon on the **Analysis** tab;
annotations have no such switch, because an annotation is the drawing. Hiding analysis colours never
hides a contour or a label.

## Usage

1. Open the **Analysis** tab and click **Add Analysis**. The menu has a search field. New cards go
   to the top of the list.
2. Choose a type: **Earthworks**, **Slope**, **Aspect**, **Elevation**, **Cut / Fill**,
   **Waterflow from Points**, **Catchments**, **Ponding**, **Gradient Compliance** or
   **Curvature / Landform**.
3. The card builds against the current terrain. Where an analysis colours the terrain, you see it
   at once.
4. Edit the settings on the card. There is no separate dialog: every setting is on the card.

An empty tab says "No analyses yet. Add one to inspect slope, elevation, cut/fill, or earthworks."

## The cards

| Card | Measures | Paints the terrain? | Draws lines? |
|---|---|---|---|
| [Earthworks](earthworks.md) | Cut, fill and net volume | No | No |
| [Slope](slope.md) | Steepness of every face | Yes | No |
| [Aspect](aspect.md) | Which way each face drains | Yes | No |
| [Elevation](elevation.md) | Height above datum | Yes | No |
| [Cut / Fill](cut-fill.md) | How far the ground moved | Yes | Optional |
| [Waterflow from Points](waterflow-from-points.md) | Downhill path from points | No | Yes |
| [Catchments](catchments.md) | Which ground drains to which outlet | Yes | Optional |
| [Ponding](ponding.md) | Where water stands | Yes | Optional |
| [Gradient Compliance](gradient-compliance.md) | Accessibility gradient rules | Yes | No |
| [Curvature](curvature.md) | Convex, planar and concave ground | Yes | No |

Earthworks and Cut / Fill (and the section cards on the [Annotation](../annotation/index.md) tab) can
compare against another surface. See [Comparing terrains](comparing-terrains.md).

## One colouring at a time

The terrain can wear one analysis colouring at a time. The **first enabled card in the list that
colours the terrain** wins and shows a **Preview** badge; the others show **Enabled** and wait. To switch
colourings, untick the card above, or drag the one you want to the top.

The badge on each card says what it is doing:

| Badge | Meaning |
|---|---|
| Preview | This card is colouring the terrain now. |
| Enabled | On, and would colour the terrain, but a card above it is doing so. |
| Output | On, and draws lines rather than colour (Waterflow from Points). |
| Summary | On, and reports figures only (Earthworks). |
| Disabled | Switched off with its checkbox. |

Cards that draw lines or report figures work whatever is colouring the terrain.

### The eye toggle

The icon on the **Analysis** tab hides or shows every analysis colour and every analysis output at
once: "Analysis colours and outputs shown. Click to hide them." / "Analysis colours and outputs hidden.
Click to show them." It is a display switch and does not rebuild the terrain, so you can flip between
the coloured terrain and the plain one while presenting. It does not hide annotations.

## Colour ramps

Every card that paints the terrain by a measured value has a colour ramp block, headed with the
measure (for example **Slope**). The ramp is its own legend and its own editor. Click the heading to
open or close the block.

![A Slope card with its colour ramp open in Stepped mode, showing stops, the Interval, Auto-fit range, Min and Max and the histogram.](../images/analysis/colour-ramp-open.webp){ .screenshot }

Mapping
:   The label above the ramp's controls. It carries **Edit ramp**, which opens the stops, and **Presets**.

Presets
:   Replaces the ramp with a built-in or saved one. Built-ins are **Terrain Spectrum** (the default),
    **Viridis**, **Magma**, **Cool Warm**, **Turbo**, **Terrain**, **Blackbody**, **Mono** and
    **Aspect Wheel**.

Save
:   Names the current ramp ("Save Color Ramp") so other analyses can use it. Saved ramps are yours, kept
    with your Rhino settings rather than in the document, and listed apart from the built-ins, which saving
    never changes, even under the same name.

Stop tools
:   **Add a stop in the widest gap**, **Remove the selected stop** (a ramp keeps at least two),
    **Space the stops evenly**, and **Reverse the ramp**. Click a stop's swatch to pick its colour and
    double-click its value to type one.

Linear / Stepped / Constant
:   **Linear** blends smoothly between stops. **Stepped** makes equal-width bands across the range, sized by
    the interval. **Constant** holds each stop's colour until the next, so the stops are the band
    edges; use it for unequal bands, such as one wide acceptable range and a few narrow ones.

Interval
:   Width of each band in Stepped mode. Drag to scrub, or alt-click for an automatic width, shown
    with an asterisk.

Auto-fit range
:   Fits the range to the data and ignores outliers, so one very steep or deep face cannot flatten the
    whole ramp. Default on. Turn it off to set the range by hand.

Min / Max
:   The two ends of the range. The labels change by analysis: **Cut** and **Fill** for Cut / Fill,
    **Concave** and **Convex** for Curvature. A range kept symmetric about zero (Cut / Fill,
    Curvature) has one editable bound and mirrors the other. While **Auto-fit range** is on, the
    fields are a read-out.

Ramp edits recolour the terrain without rebuilding it, so dragging a stop is smooth. They also
recolour the [Legend](../annotation/legend.md), which always keys the colours currently on the terrain.

Edits to the ramp are kept per card. Picking a preset drops your stop edits for that card.

## Prerequisites and notes on a card

When an analysis cannot do anything yet, the first thing on its card is a warning, above the settings,
naming the control to reach for. When it works, a quiet grey line may state what it is measuring.

| Message | Card |
|---|---|
| "Needs start points to trace from — set “Points” below." | [Waterflow from Points](waterflow-from-points.md) |
| "Pick the survey mesh or surface to compare against. Until then this measures against the original terrain." | [Earthworks](earthworks.md), [Cut / Fill](cut-fill.md) |
| "Choose the terrain to compare against. Until then this measures against the original terrain." | the same two |
| "Nothing has moved the ground yet, so cut and fill are zero everywhere. Add a grading modifier, or set an explicit reference to compare against a different surface." | the same two |
| "Every rule is off — set “Level Rule” or “Route Rule” below." | [Gradient Compliance](gradient-compliance.md) |
| "Needs something to check — set “Level Areas” or “Routes” below." | [Gradient Compliance](gradient-compliance.md) |
| "Comparing this terrain's initial triangulation against the finished modifier stack." | [Earthworks](earthworks.md), [Cut / Fill](cut-fill.md) (a note, not a warning) |

## Results

Each card ends in a **Results** section listing what the last completed build measured. Before the
first build, or after an edit that has not rebuilt yet, it says "Rebuild the terrain to populate ...".
Multi-line results can be selected and copied: click into the field.

Measured figures are also in the reports:

- [`mhExportTerrainReport`](../commands/mhexportterrainreport.md) writes them to a CSV file.
- A [Report Table](../annotation/report-table.md) annotation draws the same figures into the model.

A quantity that was not measured is blank in the report, never zero.

## Slopes and units

Slope-taking rows (**Flat Below**, **Level Limit**, **Walk Limit** and similar) display and accept
your chosen slope unit: `25%`, `150prom`, `14deg`, `1:3` and `1v:3h` all work, and `1:3` is read as
vertical to horizontal. The **Slope** card also has its own **Units** row for how its ramp and results are
shown. Lengths, areas and volumes follow the document's model units.

## Cards

Analysis cards have the usual card controls: an editable name, an enable checkbox, **Duplicate**
("Duplicate this analysis card."), **Delete** ("Delete this analysis card.") and a drag grip ("Drag
to reorder this analysis.").

## See also

- [Comparing terrains](comparing-terrains.md)
- [Legend](../annotation/legend.md)
- [Annotation](../annotation/index.md)
- [Zones](../zones/index.md): zone quantities use the Earthworks reference.
