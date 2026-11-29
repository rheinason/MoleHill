# Zones

The **Zones** tab splits the terrain into named areas, each with its own layer and colour, without changing the shape of the ground.

A zone is a region of the terrain defined by closed curves, hatches or horizontal planar surfaces.
When the terrain builds, MoleHill cuts the terrain mesh along each zone's outline and produces a
separate mesh for each zone. Use zones for paving, lawn, planting beds, car parks and similar areas:
anything you want to colour, assign to a layer, measure or plant into separately.

Zones are drawing and measurement, not modelling. They do not move any ground. To change the ground
under an area, use a [modifier](../modifiers/index.md) such as [Grade Pad](../modifiers/grade-pad.md).

![The Zones tab with three zone cards, Paving, Lawn and Beds, beside the split zone meshes in the viewport.](../images/zones/tab-overview.webp){ .screenshot }

## Usage

1. Draw closed curves for each area, ideally one layer per surface type (for example `Zones::Paved`).
2. On the **Zones** tab click **Add Zone**.
   - **Add Zone** adds a blank zone to fill in.
   - **From Layers...** opens a list of layers to choose from. One zone is created per chosen layer,
     named after the layer.
   - **From Selected Layers** makes one zone for each layer selected in Rhino's Layers panel.
     Layers already used by a zone are skipped.
3. In the card, use **Zone Area** to assign the curves, hatches and layers that define the zone.
4. Rebuild if Live update is off. The zone meshes appear under the terrain's `Zones` output layer.

## The toolbar

**ZONE OUTPUT** is the tab's heading. It carries:

Add Zone
:   The menu above. Tooltip: "Add a blank zone, pick layers from a list, or create zones from the
    layers selected in Rhino's Layers panel."

View
:   **Terrain** shows the whole terrain mesh and hides the split zones. **Zones** shows the split zones and
    hides the whole terrain mesh. This is a display switch only; it does not rebuild.

### The eye toggle

The icon on the **Zones** tab itself does the same as the **View** choice: it toggles between the
terrain mesh and the zone meshes. The tooltip says which is showing: "Zone meshes shown. Click to hide
them and show the whole terrain mesh." or "Zone meshes hidden; the whole terrain mesh is shown. Click
to show zone meshes."

## Zone cards

Each zone is a card (see [Cards](../interface/index.md)). The card header has:

- a colour swatch (see below) in place of the type icon,
- the zone's name, which you can edit,
- an enable checkbox, "Disable a zone without deleting it.", and an "Enabled" or "Disabled" badge,
- a delete button, "Delete this zone.",
- a drag grip: "Drag to reorder this zone. Later zones win when priorities tie."

The line under the name reads "Higher inputs win overlaps" when **Priority by elevation** is on, and
"Later zones win ties" when it is off. A closed card summarises its sources and its priority rule,
for example "2 objects · 1 layer · Elevation priority".

Zone cards have no frame or colour strip beyond the swatch, like modifier cards.

### Colour and layers

A zone mesh is coloured by the layer its source curves are on. Click the swatch to override this:

Choose Color...
:   Pick an explicit colour for this zone. The swatch shows it.

Use Source Layer
:   Clears the override. The zone takes the colour of its first source layer, or grey if it has none.

The swatch tooltip tells you which applies: "Zone color, taken from its source layer. Click to set an
override color." or "Zone color override. Click to change it or revert to the source-layer color."

Each zone mesh is named after its zone, and a zone made of several separate pieces is numbered "Zone",
"Zone 2" and so on. The meshes are placed on output layers under the terrain's `Zones` layer (for example `MoleHill Site::Zones`), with the zone's own
input layer path appended, so the document's zone layers mirror the layers you drew the zones on. How
output layers are named and coloured is set in the terrain's layer template.

## Properties

### Zone Area

Zone Area
:   The closed curves, hatches and layers that define this zone's area. The heading shows the number of
    sources ("Zone Area — 3"). Click **Objects** to pick curves or hatches, **Layers** to watch layers.
    **Layers** replaces the zone's input layers rather than adding to them; the clear button next to
    each removes them all.
    Closed curves, hatches and horizontal planar surfaces are all accepted at build. A surface or
    hatch contributes its outer outline only. See [Source editors](../interface/editors.md).
    <!-- verify: the Objects picker filters to curves and hatches only; confirm whether planar surfaces can be assigned from the picker or only arrive through a watched layer -->

Priority by elevation
:   When on (default), where two zones overlap, the one whose source geometry is higher wins. This
    resolves stacked inputs such as a raised platform drawn over flat paving. When off, the zone lower
    in the list wins ties.

When two zones overlap and the priority is equal, the later zone in the tab wins. The tab says so: "Later zones win.
Use input Z when stacked inputs should resolve by elevation."

## Results

The closed **Results** section shows what the last completed build measured for this zone. Before
a build it reads "Rebuild required".

Plan area
:   Projected area of the zone on the plan.

Surface area
:   True 3D area of the zone's surface.

Elevation
:   Lowest, area-weighted average and highest elevation.

Slope
:   Lowest, area-weighted average and highest slope, in per cent.
    <!-- verify: zone slope row is hard-coded to percent, not the user's slope unit -->

Mesh output
:   How many mesh objects and triangles the zone produced.

Earthworks
:   Cut, Fill and Net volume for this zone, measured against the enabled [Earthworks](../analysis/earthworks.md)
    analysis, labelled "(estimated)" when that analysis compares against the terrain's own initial
    triangulation. Reads "Unavailable — enable Earthworks analysis" when no Earthworks card is
    enabled. A zone with no output reads "No resolved output".

These figures are of the resolved pieces after priority has been applied, so overlapping zones are
never double-counted. They go into the CSV from
[`mhExportTerrainReport`](../commands/mhexportterrainreport.md) and into a
[Report Table](../annotation/report-table.md) annotation.

## Tips and limitations

- A zone follows the line as you drew it. Seams between zones sit on the drawn curve, not on the
  nearest terrain edge.
- A zone with references but no usable closed outline is reported in the terrain's diagnostics:
  "Zone 'name' has no valid closed curves, hatches or horizontal planar surfaces."
- Zones are cut from the finished terrain, after every modifier, so they follow grading.
- Disabled zones produce nothing and are not offered to [Scatter](../objects/scatter.md).

## See also

- [Scatter](../objects/scatter.md): plant into selected zones.
- [Analysis](../analysis/index.md): Earthworks per zone.
- [Concepts](../concepts/index.md)
