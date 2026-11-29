# Tabs

Below Terrain Settings and Status, the panel has five tabs. Each tab holds one kind of
[card](cards.md) and answers one question about the terrain. The strip shows labels only when the panel is wide enough for all five (roughly 540 px or more); narrower, it shows icons only. Hover a tab for its one-line purpose; this is also how you read the name when the panel is too narrow
for labels.

!!! reference "Reference"
    Panel
    :   **Modifiers** · **Objects** · **Zones** · **Analysis** · **Annotation**

![The five-tab strip with labels at a wide panel width and with icons only at 240 pixels.](../images/interface/tab-strip.webp){ .screenshot }

| Tab | Purpose | What its cards are |
|-----|---------|--------------------|
| **Modifiers** | Shape the terrain: a stack applied from the bottom up. | [Modifiers](../modifiers/index.md) |
| **Objects** | Place and scatter Rhino objects on the terrain. | [Objects](../objects/index.md) |
| **Zones** | Split the terrain into areas with their own layers and colours. | [Zones](../zones/index.md) |
| **Analysis** | Measure the terrain: slope, elevation, cut/fill, water. | [Analyses](../analysis/index.md) |
| **Annotation** | Draw contours, labels, sections and tables. | [Annotations](../annotation/index.md) |

Only the tab on screen is redrawn after a change, and its scroll position is kept.

## Modifiers

The heading reads **MODIFIER STACK** and the button is **Add Modifier** (tooltip: *Add a modifier above
the base geometry*). The stack is drawn bottom to top, the order it is applied in:

- The bottom card is always [Triangulate](../modifiers/triangulate.md), marked **Pinned**. It builds the
  base surface from your points and breaklines and cannot be moved, duplicated or deleted.
- Each card you add sits above the ones before it and works on the **incoming mesh** the cards below it
  produced.

The full list in the Add menu is **Add Geometry**, **Displace**, **Grade Line**, **Grade Pad**, **Grade
Path**, **In-Situ Stair**, **Project To**, **Remesh**, **Retaining Wall**, **Retopo**, **Sculpt**,
**Simplify** and **Smooth**.<!-- verify: menu order and exact set depend on each descriptor's CanCreateFromMenu and SortOrder; list given alphabetically here -->

See [Build stack](../concepts/build-stack.md) for how order matters.

## Objects

The heading reads **TERRAIN OBJECTS** and the button is **Add Object** (tooltip: *Add a terrain object
definition*). The Add menu offers **Plant**, **Orient** and **Scatter**. An empty tab says *No object
definitions yet. Add one to project or orient Rhino objects onto the terrain while keeping their source
layers.*

Object cards are shown in the order you added them. They cannot be dragged to reorder.

## Zones

The button is **Add Zone**, and unlike the other Add buttons it opens a short menu rather than a
searchable list:

- **Add Zone** adds a blank zone.
- **From Layers...** opens a layer picker and makes one zone per layer you choose.
- **From Selected Layers** makes one zone per layer currently selected in Rhino's Layers panel.

Two controls change what the viewport shows:

- A **Terrain** / **Zones** choice beside the Add button shows either the whole terrain mesh or the
  split zone meshes.
- The eye beside the **Zones** tab label does the same toggle from anywhere (tooltip: *Toggle between
  terrain mesh and zone meshes*).

A note above the cards reads *Later zones win.* Drag zones to reorder them: a zone lower in the list
takes precedence where two overlap.
<!-- verify: the on-panel note says "Use input Z when stacked inputs should resolve by elevation" but the checkbox on the zone card is labelled "Priority by elevation" -->

## Analysis

The heading reads **ANALYSIS** and the button is **Add Analysis** (tooltip: *Add an analysis card*). The
menu offers **Earthworks**, **Slope**, **Aspect**, **Elevation**, **Cut / Fill**, **Waterflow from
Points**, **Catchments**, **Ponding**, **Gradient Compliance** and **Curvature / Landform**.

An analysis *measures* the terrain and never changes it. The terrain can wear only one colouring at a
time, so the first enabled analysis that colours the terrain is the **active** one and shows the status
word **Preview**; any others are **Enabled**, and a card that produces drawn output or only figures shows
**Output** or **Summary**. The eye beside the **Analysis** tab label shows or hides analysis colours and
analysis outputs (tooltip: *Toggle analysis colors and analysis-owned outputs*).

An empty tab says *No analyses yet. Add one to inspect slope, elevation, cut/fill, or earthworks.*

## Annotation

The heading reads **ANNOTATION** and the button is **Add Annotation** (tooltip: *Add an annotation card*).
The menu offers **Contours**, **Spot Heights**, **Spot Slope**, **Grade Callout**, **Section Cut**,
**Cross-Sections**, **Section Along Curve**, **Report Table**, **Legend**.

An annotation *describes* the terrain: it draws, it does not measure. Annotations are drawings, so the
only switch is each card's own enable checkbox; there is no tab-level eye.

Under the toolbar a **Text Style** row names the Rhino annotation style that every label, section and
table on this terrain is drawn in, with a picker and an **Edit…** button that opens Rhino's Document
Properties. MoleHill never stores its own text size; change it in the style and the terrain redraws.
See [Layers](../concepts/layers.md).

An empty tab says *No annotations yet. Add contours, elevation labels, or slope labels.*

## Analysis versus annotation

The two tabs are deliberately separate. An analysis produces a *measurement* (a slope map, a cut/fill
volume); an annotation produces *drawing* (contour lines, spot labels, a section). Neither kind changes the terrain.

## See also

- [Cards](cards.md)
- [Modifiers](../modifiers/index.md), [Objects](../objects/index.md), [Zones](../zones/index.md),
  [Analysis](../analysis/index.md), [Annotation](../annotation/index.md)
