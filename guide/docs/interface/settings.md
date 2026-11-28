# Terrain Settings

**Terrain Settings** is the collapsible card under the toolbar. Its caption reads *Document defaults,
layers, and terrain display*. Everything in it belongs to the **selected terrain** and is saved in the
document, except **Slope Units**, which is a personal preference.

!!! reference "Reference"
    Panel
    :   MoleHill panel ‣ **Terrain Settings**

<!-- shot: interface/terrain-settings | Terrain Settings card expanded at default width with every row visible, Output Layers row showing the template name "MoleHill Terrain" -->

## Display

**Terrain Color**
:   The base colour of the terrain mesh in the viewport and in a baked terrain. Click the swatch to pick a
    colour; **Reset** restores the default. Changing it redraws without a rebuild.

**Opacity**
:   0 to 100 %, by slider or number. Applies to the terrain mesh only, for both preview and bake.

**Show Wires**
:   Shows the mesh's triangle edges on the terrain preview and in the generated terrain mesh. Off by
    default.

**Warn Before Slow Builds**
:   On by default. Before a preview or exact rebuild, warns you when recent timings or the size of the mesh
    suggest the build may take a long time, so you can cancel instead of waiting.

**Preview Line Weight**
:   A slider from 0.3x to 4x, default 1.0x. Multiplies the on-screen thickness of every line the terrain
    previews (contours, waterflow, sections, annotation) so a busy plan stays readable on a dense display.
    It affects the *screen only*: baked geometry keeps the print width of its layer. Anything other than
    1.0x makes the preview deliberately heavier or lighter than the print.

## Detail and units

**Detail Size**
:   The smallest terrain detail to preserve automatically (a length in model units). Smaller values keep
    more detail; larger values simplify and merge nearby geometry more aggressively. The default depends on
    your model units. Changes are applied after a short pause and rebuild the terrain.

**Slope Units**
:   How every slope field in the panel is shown: **Percent (%)**, **Promille (‰)**, **Ratio (1:3)** or
    **Degrees (°)**. See [Preferences](preferences.md) and [Units and slopes](../concepts/units-and-slopes.md).
    This is a per-user setting. It is not saved in the document and never changes the terrain.

## Baking

**Replace Previously Baked**
:   On by default. When you [bake](../concepts/preview-and-bake.md), the objects this terrain baked last
    time are deleted first, so repeated bakes do not pile up copies.

**Tracking**
:   Baked objects are tracked so that the next bake can replace them. If you want to keep one, untrack it:

    **Untrack Selected**
    :   Removes the baked objects you have selected in Rhino from the terrain's tracked set, so a future
        replacing bake leaves them alone.

    **Untrack All**
    :   Forgets every baked object the terrain tracks, without deleting any.

## Output Layers

**Output Layers**
:   Names the [layer template](../concepts/layers.md) this terrain uses to decide which layer each kind of
    output lands on and how that layer looks. The name shows "(modified)" if this document's own copy of
    the template differs from the one saved on your machine. The document keeps its own copy, so it looks
    the same wherever it is opened.

    **Edit…**
    :   Opens the Layer Templates editor (the same as [`mhEditLayerTemplates`](../commands/mheditlayertemplates.md)).
        Saving rebuilds the selected terrain so its output follows the new routing.

    **Apply**
    :   Creates this template's layers in the document (the same as
        [`mhApplyLayerTemplate`](../commands/mhapplylayertemplate.md)). Existing layers are left as they are;
        to restore their colours and print widths use [`mhResetLayerStyles`](../commands/mhresetlayerstyles.md).

## What is not here

Tolerance, display mode, transparency and per-output layer pickers used to live in the toolbar. They are
now these rows, or part of the layer template. Per-card choices (what a Grade Pad's batter is) are on the
cards, not here.

## See also

- [Toolbar](toolbar.md)
- [Layers](../concepts/layers.md)
- [Preview and bake](../concepts/preview-and-bake.md)
