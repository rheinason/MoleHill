# Zones

The **Zones** tab splits the terrain into named areas, each with its own layer, colour and material, without changing the shape of the ground. A zone can also draw its outline and a plan hatch.

A zone is a region of the terrain defined by closed curves, hatches or horizontal planar surfaces.
When the terrain builds, MoleHill cuts the terrain mesh along each zone's outline and produces a
separate mesh for each zone. Use zones for paving, lawn, planting beds, car parks and similar areas:
anything you want to colour, assign to a layer, measure or plant into separately.

Zones are drawing and measurement, not modelling. They do not move any ground. To change the ground
under an area, use a [modifier](../modifiers/index.md) such as [Grade Pad](../modifiers/grade-pad.md).

![The Zones tab with four zone cards, Planting, Path, Road and Lawn, beside the zone meshes in the viewport.](../images/zones/tab-overview.webp){ .screenshot }

## Usage

1. Draw closed curves for each area, ideally one layer per surface type (for example `Zones::Paved`).
2. On the **Zones** tab click **Add Zone**.
   - **Blank Zone** adds an empty zone to fill in.
   - **From Layers...** opens a list of layers to choose from. One zone is created per chosen layer,
     named after the layer.
   - **From Selected Layers** makes one zone for each layer selected in Rhino's Layers panel.
     Layers already used by a zone are skipped.
3. In the card, use **Zone Area** to assign the curves, hatches and layers that define the zone.
4. Rebuild if Live update is off. The zone meshes appear under the terrain's `Zones` output layer.
5. Optionally pick a **Material**, and tick **Outline** or the **Hatch** heading for a plan drawing.

## The toolbar

**ZONE OUTPUT** is the tab's heading. It carries:

Add Zone
:   The menu above. Tooltip: "Add a blank zone, pick layers from a list, or create zones from the
    layers selected in Rhino's Layers panel."

View
:   **Terrain** shows the whole terrain mesh and hides the split zones. **Zones** shows the split zones and
    hides the whole terrain mesh. This is a display switch only; it does not rebuild. It hides the zone
    meshes only: outlines and hatches stay visible either way, so a plan drawing can sit on the whole
    terrain.

Hatches
:   On (default), zones with **Hatch** ticked get their hatch. Off, no zone hatch is built at all, not
    only hidden, so rebuilds skip the work: a fine pattern over a large zone can be slow. Tooltip: "Build
    the hatches zones ask for. Off, no zone hatch is built at all, not only hidden: a fine pattern over a
    large zone can slow every rebuild. Turn it on again for plan drawings." Turning it on rebuilds the
    zones.

Layer Solids
:   Off by default. On, every build-up layer is also built as a closed solid, so Rhino's clipping planes and
    `ClippingDrawings` can show the layers. See [Build-ups in Rhino sections](#build-ups-in-rhino-sections).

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

A zone mesh is coloured by its layer: the **Layer** picked under **Output**, or else the layer its
source curves are on. Click the swatch to override this:

Choose Color...
:   Pick an explicit colour for this zone. The swatch shows it.

Use Layer Color
:   Clears the override. The zone takes the colour of its layer, or grey if it has none.

The swatch tooltip tells you which applies: "Zone color, taken from its layer. Click to set an
override color." or "Zone color override. Click to change it or revert to the layer color."

A new zone starts with a colour override from a palette of landscape colours (lawn, paving, soil, water,
sand, shrub, brick, asphalt) when its layer cannot colour it: when it has no layer, or when the layer is
black or nearly so, as new Rhino layers are. A zone made from a coloured layer follows that layer.

Each zone mesh is named after its zone, and a zone made of several separate pieces is numbered "Zone",
"Zone 2" and so on, unless **Mesh per boundary** is off. The meshes are placed on output layers under the
terrain's `Zones` layer (for example `MoleHill Site::Zones`), with the zone's own input layer path
appended, so the document's zone layers mirror the layers you drew the zones on. Outlines and hatches go
on the same paths under `Zones::Outlines` and `Zones::Hatches`. How output layers are named and coloured
is set in the terrain's layer template.

## Properties

### Zone Area

Zone Area
:   The closed curves, hatches and layers that define this zone's area. The heading shows the number of
    sources ("Zone Area — 3"). Click **Objects** to pick curves or hatches, **Layers** to watch layers.
    **Layers** replaces the zone's input layers rather than adding to them; the clear button next to
    each removes them all.
    Closed curves, hatches and horizontal planar surfaces are all accepted at build. A surface or
    hatch contributes its outer outline only. The **Objects** picker offers curves and hatches only, so a
    planar surface arrives through a watched layer. See [Source editors](../interface/editors.md).

Priority by elevation
:   When on (default), where two zones overlap, the one whose source geometry is higher wins. This
    resolves stacked inputs such as a raised platform drawn over flat paving. When off, the zone lower
    in the list wins ties.

When two zones overlap and the priority is equal, the later zone in the tab wins. The tab says so: "Later zones win.
Tick Priority by elevation when stacked inputs should resolve by elevation."

### Material and Build-up

![A zone card with the Carriageway build-up picked, drawn to scale under the field with its four layers.](../images/zones/zone-card.webp){ .screenshot }

Material and Build-up are picker fields, the way Blender picks a material: the field shows what the zone
uses, with its colour, and clicking it opens a list of the alternatives (with a search box when the list is
long). The **x** beside a field goes back to the default, which the field shows greyed.

Material
:   The Rhino render material on the zone's meshes, shown in Rendered views and kept when baked.
    **By layer** (default) leaves it to the layer. Materials come from Rhino's Materials panel, where
    their texture mapping and scale are set. A material that has since been deleted is listed as
    "(missing)".

    When baked, the material goes on the zone's layer where it can, so one change in the Layers panel
    restyles the whole zone: every zone mesh on that layer has the same material, and nothing already on
    the layer renders by layer. Otherwise it stays on each mesh. A layer you picked under **Output** is
    never given a material, since it holds your own objects; it is used only if it already has this one.

Build-up
:   The layers under the zone's finished surface, from the tab's [Build-ups](#build-ups). **None**
    (default) gives the zone none. With one, the zone draws its formation level, Earthworks can measure to
    it, and sections draw the layers. The chosen build-up is drawn under the field as a small section: its
    layers to scale with their patterns, names and thicknesses, then its depth and how many zones share it.
    Click the drawing to go to the build-up's card under [Build-ups](#build-ups), where its layers are
    edited.

    To make one without leaving the zone, choose **New build-up…** in the list. A small window opens with
    a build-up named after the zone: set its name and layers, then press **Create** to add it to the
    document and use it here. **New from …** starts from a copy of the build-up the zone uses, so this
    zone's layers can differ from other zones'. **Cancel** or Esc makes nothing, and one Undo takes back a
    Create.

    ![The New Build-up window with its name, one layer called Turf, and the Create and Cancel buttons.](../images/zones/new-build-up.webp){ .screenshot }

    A build-up that has been deleted is
    listed as "Deleted build-up (missing)", and the terrain's diagnostics say so.

### Outline and Hatch

Outline
:   Draws the zone's outline as curves on the terrain, after overlaps are resolved: two touching
    boundaries of one zone give one outline around both.

Hatch
:   The checkbox in the **Hatch** heading draws the zone as a flat hatch in the zone's colour, just above
    the zone's highest point, for plan drawings in Top view. Turn off the `Zones::Hatches` layers for 3D
    views, or the toolbar's **Hatches** switch to stop hatches being built while you work. The heading
    names the pattern; the settings inside are greyed while the hatch is off.

Pattern
:   The hatch pattern, picked from Rhino's built-in patterns and any others in the document, each shown in
    miniature. Default Solid.

Scale
:   Blank (**Auto**, the default) picks a scale from the annotation text height, so the pattern reads at the
    drawing's scale.

Rotation
:   Rotation of the pattern in degrees, for example to line paving up with a building.

### Output

The closed section names the picked layer, if there is one.

Layer
:   The layer the zone's meshes go on, picked from the document's layers with their colours. **Zones
    layer** (default) places them under the terrain's Zones layer, mirroring the input layer, as described
    above. A picked layer also colours the zone unless it has a colour override. Outlines and hatches stay
    on the terrain's own layers.

Mesh per boundary
:   On (default): each closed area of the zone is its own mesh. Off: the zone's areas on one layer are
    joined into one mesh.

## Build-ups

A build-up is a named stack of layers, top first: for example 80 mm setts, 30 mm bedding and 150 mm
sub-base. Build-ups are listed under **BUILD-UPS** at the foot of the Zones tab, folded away until you
click the heading; the heading shows how many there are. They belong to the document, not to one
terrain, so every terrain in the file can use them, and one edit updates every zone that uses it.

**Add Build-up** opens the same window as **New build-up…** in a zone's Build-up list. Once made, a build-up is
edited here, on its card, and nowhere else: an edit changes every zone that uses it. The card's icon is
the build-up in miniature: its layers' section colours, stacked to their thickness. The line under the
name gives its depth, its number of layers and how many zones use it.

![A build-up card: its list of layers, and the selected layer's name, thickness, material and pattern.](../images/zones/build-up-card.webp){ .screenshot }

The layers are a list, top first: each row shows the layer's section colour and pattern, its name and its thickness.
Click a row to select it; the buttons beside the list add a layer under the others, remove the selected
one, and move it up or down. The selected layer is edited under the list:

Name
:   Shown in the zone's results, on its section bands and in the section's key.

Thickness
:   Measured straight down, in model units. The swatch beside it is the layer's section colour; click it
    to change it. Each new layer starts with a colour the build-up does not use yet.

Material
:   The Rhino material the layer is made of, reported with its quantity and used on its solid when
    **Layer Solids** is on. **None** (default) leaves it
    unset.

Pattern
:   The hatch pattern sections draw the layer with. Default Solid.

The window that makes a build-up has the same fields. The card's buttons duplicate or delete the build-up;
a deleted build-up leaves the zones that used it without one. The editor ends with the depth to formation.

A zone with a build-up:

- draws its **formation**, the zone's surface moved down by the build-up's total thickness, on the
  terrain's `Zones::Formation` layers. Where two zones with different build-ups meet, the formation steps
  vertically at the seam.
- reports each layer's volume (plan area × thickness) under **Results**.
- is measured to formation by [Earthworks](../analysis/earthworks.md) when the card's **Measure to** is
  **Formation** (the default): the material dug out for the build-up counts as cut.
- shows its layers in every MoleHill section that crosses it, as outlined bands under the profile, hatched
  with each layer's pattern and colour on the terrain's `Sections::Build-ups` layer, and named in the
  section's key.

![A section drawn at four times the height, with the layers of three build-ups under the surface and named in the key.](../images/zones/build-up-section.webp){ .screenshot }

### Build-ups in Rhino sections

Rhino fills only closed objects where it cuts them. A zone's surface and its formation are open, so a
clipping plane shows a build-up as two lines. To see the layers:

1. Tick **Layer Solids** in the tab's toolbar.
2. Bake the terrain. `ClippingDrawings` works on baked objects, not on the preview.
3. Add a clipping plane and run Rhino's `ClippingDrawings`.
4. Set **DisplayColor** to **ByInputObject** in the command's options. Rhino's default, **ByLayer**, draws
   every pattern in black.

![Baked zones cut by a clipping plane, each build-up layer filled with its own pattern and colour.](../images/zones/layer-solids-cut.webp){ .screenshot }

Each layer is cut as an outlined area with its own pattern and colour. The solids go on
`Zones::Build-ups`, one layer per build-up layer, and each carries its own section style. After changing a
build-up, bake again and update the drawing. The solids add one object per layer for each separate piece of a
zone, so leave the switch off when you do not need them. On a large terrain they also make builds noticeably slower.

## Results

The closed **Results** section shows what the last completed build measured for this zone. Before
a build it reads "Rebuild required".

Plan area
:   Projected area of the zone on the plan.

Surface area
:   True 3D area of the zone's surface.

Elevation
:   Lowest (Min), area-weighted average (Avg) and highest (Max) elevation.

Slope
:   Lowest (Min), area-weighted average (Avg) and highest (Max) slope, in your slope unit.

Mesh output
:   How many mesh objects and triangles the zone produced.

Build-up
:   The build-up's name and depth to formation, then a row per layer: its volume, thickness and
    material. Shown only for a zone with a build-up.

Earthworks
:   Cut, Fill and Net volume for this zone, measured against the enabled [Earthworks](../analysis/earthworks.md)
    analysis, labelled "(estimated)" when that analysis compares against the terrain's own initial
    triangulation, and "Measured to formation" when the zone has a build-up and the card measures to
    formation. Reads "Unavailable — enable Earthworks analysis" when no Earthworks card is
    enabled. A zone with no output reads "No resolved output".

These figures are of the resolved pieces after priority has been applied, so overlapping zones are
never double-counted. All but the build-up rows go into the CSV from
[`mhExportTerrainReport`](../commands/mhexportterrainreport.md) and into a
[Report Table](../annotation/report-table.md) annotation.

## Tips and limitations

- A zone follows the line as you drew it. Seams between zones sit on the drawn curve, not on the
  nearest terrain edge.
- A zone with references but no usable closed outline is reported in the terrain's diagnostics:
  "Zone 'name' has no valid closed curves, hatches or horizontal planar surfaces."
- Zones are cut from the finished terrain, after every modifier, so they follow grading.
- Disabled zones produce nothing and are not offered to [Scatter](../objects/scatter.md).
- Build-ups are saved in the document. A terrain copied into another file keeps its zones' build-up
  references, but that file does not have the build-ups, so they read as missing until you make them
  there.
- A build-up is uniform: every layer keeps its thickness across the whole zone, and stops at its edge.
  Extending a layer past the edge, under a kerb, is the kerb's job.

## See also

- [Scatter](../objects/scatter.md): plant into selected zones.
- [Analysis](../analysis/index.md): Earthworks per zone.
- [Concepts](../concepts/index.md)
