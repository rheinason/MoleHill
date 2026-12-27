# Terrain Settings

**Terrain Settings** is the collapsible card under the toolbar. Its caption reads *Document defaults,
layers, and terrain display*. Everything in it belongs to the **selected terrain** and is saved in the
document, except **Slope Units**, which is a personal preference.

!!! reference "Reference"
    Panel
    :   MoleHill panel ‣ **Terrain Settings**

![The Terrain Settings card expanded with every row visible: an image draped through the Images row, with its status line, and Output Layers showing MoleHill Terrain.](../images/interface/terrain-settings.webp){ .screenshot }

## Display

**Terrain Color**
:   The base colour of the terrain mesh in the viewport and in a baked terrain. Click the swatch to pick a
    colour; **Reset** restores the default. Changing it redraws without a rebuild.

**Images**
:   Drapes images over the terrain, such as an orthophoto. Use the **Objects** pill to pick picture
    frames, or any planar surface carrying an image, or **Layers** to use every frame on a layer.
    `mhImportGeoTiff` places a GeoTIFF as a georeferenced picture frame, ready to pick. Each image is
    projected straight down onto the terrain. Ground that no image covers keeps the **Terrain Color**, so a
    photo cropped short of the terrain needs no trimming, and several photos can be combined: where two
    overlap, the sharper one (finer pixels) shows. The black border many orthophotos carry around their footprint is
    treated as empty, so it does not hide the photo beneath. Move or scale a frame to adjust its placement. The
    terrain redraws without rebuilding. A line under the row reports how many images are used and the
    pixel size, or why an image could not be read. Changing images or frames never rebuilds the terrain.
    A baked terrain keeps the image as an ordinary Rhino material with a planar texture mapping. The
    material references an image file in a *{file name} MoleHill images* folder beside the saved .3dm;
    keep that folder with the file. Save the document before baking: a terrain baked in an unsaved
    document references a cache local to this computer. Rhino's own **Save Textures** option decides
    whether a save also copies images into the .3dm. It is on by default, and it covers picture frames'
    images too, which is what makes a file with large orthophotos balloon. To keep images external,
    clear **Save textures** in the Save As options, or save with `-Save SaveTextures=No`. The image
    follows the terrain's **Opacity**, and transparent parts of an image (a drone mosaic's empty corners)
    show the image beneath or the terrain colour.
    While an analysis colours the terrain, the analysis shows instead of the image. A baked terrain gets
    the image as a Rhino material, so it also shows in Rendered mode and renderers.

    Large photos are fine: only the part over the terrain is read, at the resolution the texture needs.
    The texture is at most 8192 pixels on its longest side, so over a very large terrain the photo is
    shown coarser than its own resolution. Textures are cached in `%LOCALAPPDATA%\MoleHill\SurfaceImages`
    and unused ones are removed after 30 days. A baked material points to that cache, so a baked terrain
    moved to another computer loses its image until the terrain is baked again there.

**Opacity**
:   0 to 100 %, by slider or number. Applies to the terrain mesh only, for both preview and bake.

**Show Wires**
:   Shows the mesh's triangle edges on the terrain preview and in the generated terrain mesh. Off by
    default.

**Warn Before Slow Builds**
:   On by default. Before a preview or exact rebuild, warns you when recent timings or the size of the mesh
    suggest the build may take a long time, so you can cancel instead of waiting.

**Update While Dragging**
:   On by default. The terrain follows while you drag geometry it is made from, or move its control points,
    use the gumball, or run Move, Copy, Rotate, Scale or Shear. The exact terrain is built when you let go.
    Turn it off to rebuild only then, for example on a very large terrain. It has no effect while
    [**Live**](toolbar.md) is off.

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
    :   Creates this template's layers for the selected terrain and restores its colours, print widths and
        linetypes on existing ones, replacing changes made in Rhino's Layers panel. **Undo** takes it back.
        [`mhApplyLayerTemplate`](../commands/mhapplylayertemplate.md) does the same for every terrain.

## What is not here

Tolerance, display mode, transparency and per-output layer pickers used to live in the toolbar. They are
now these rows, or part of the layer template. Per-card choices (what a Grade Pad's batter is) are on the
cards, not here.

## See also

- [Toolbar](toolbar.md)
- [Layers](../concepts/layers.md)
- [Preview and bake](../concepts/preview-and-bake.md)
