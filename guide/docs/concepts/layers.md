# Layers

MoleHill never leaves generated output on whatever layer Rhino happens to have current. Every kind of
output has a **role**, and a **layer template** says which layer each role uses and how that layer looks.
Preview and bake use the same answer, so they cannot disagree.

## Per-terrain layer root

Layers are per terrain. In the default template the root is `MoleHill {terrain}`, where the terrain's
name is filled in, so a terrain called *Site* uses layers under `MoleHill Site`. The shipped template
has no separate `Input` and `Output` branches; every kind of layer is a direct child of the root:

`MoleHill Site::Inputs`
:   Sub-layers for geometry you draw for the terrain to read: **Spots**, **Contours**, **Breaklines** and
    **Boundary**. You may watch these layers as sources.

`MoleHill Site::Features`
:   Sub-layers **Walls**, **Pads** and **Paths** for design geometry.

`MoleHill Site::Terrain`, `::Zones`, `::Scatter`
:   Where the terrain mesh, the split zone meshes and scattered objects go.

`MoleHill Site::Auxiliary`
:   Grading and wall by-products (**Walls**, **Grading**, **Layer**).

`MoleHill Site::Annotation`
:   Generated drawing, with more specific layers beneath it such as contours (major and minor),
    waterflow, labels, markers and sections.

![Rhino Layers panel with the MoleHill Site layer tree expanded to show the Inputs, Features and Auxiliary branches and the Terrain, Scatter and Zones layers.](../images/concepts/layer-tree.webp){ .screenshot }

Do not rename, copy or delete a terrain's layers by hand. Rename the terrain, duplicate it, or delete it
from the [toolbar](../interface/toolbar.md) and its layers follow; empty layers are cleaned up when a
terrain is deleted.

## Roles

Each generated object belongs to one role, and the role decides its layer, colour, print width and
linetype. Because the role carries the appearance, you restyle output by editing the layer, not each card.

## Layer templates

A layer template is a named tree of layers with a colour and print width for each, plus a **Receives**
column that says which role lands on which layer. The shipped template is **MoleHill Terrain**. The
document keeps its own copy of the template it uses, so it looks the same on another machine.

![The Layer Templates dialog with the MoleHill Terrain template and the Terrain layer selected, showing Color, Print Color, Print Width and Receives.](../images/concepts/layer-template-editor.webp){ .screenshot }

[`mhEditLayerTemplates`](../commands/mheditlayertemplates.md)
:   Opens the Layer Templates editor (also **Edit…** in [Terrain Settings](../interface/settings.md)).
    Create, rename or delete templates, add layers, set colours and print widths, choose what each layer
    receives, and import or export a template. Saving rebuilds the selected terrain.

[`mhApplyLayerTemplate`](../commands/mhapplylayertemplate.md)
:   Creates the template's layers for every terrain. It is create-only: layers that exist are left alone,
    so your edits in Rhino's Layers panel stick. (Also **Apply**.)

[`mhResetLayerStyles`](../commands/mhresetlayerstyles.md)
:   Re-applies the template's colours and print widths to layers that already exist, discarding changes
    made in the Layers panel. It asks first.

A template seeds a layer's appearance when the layer is created; after that the layer is yours.

## Annotation style

Text size and alignment come from a Rhino **annotation style**, not from MoleHill. The **Text Style** row
on the [Annotation tab](../interface/tabs.md) names the style in use; change its text height or font in
Rhino's Document Properties and the terrain redraws. A label's size therefore always matches Rhino's own
dimensions.

## Survey import

Importing a survey file puts its layers in a tree named after the file, outside every terrain root.

## See also

- [Preview and bake](preview-and-bake.md)
- [Terrain Settings](../interface/settings.md)
