# Preview and bake

## Preview

What you see in the viewport as you work is a **preview**. MoleHill draws the terrain mesh, zones,
analysis colours, annotations and scattered blocks itself; they are *not* objects in your Rhino document.
That is why the terrain can rebuild many times a second without cluttering the document, and why nothing
appears in Rhino's object list or can be selected like a mesh.

The preview is also what gets rendered: MoleHill hands its meshes to Rhino's render pipeline, so the
Rendered display mode and Rhino Render show the terrain without a bake. Third-party renderers vary in what
they pick up from a plug-in. For Enscape, scattered blocks have an experimental preview mode (see
[Scatter](../objects/scatter.md)) that has not yet been checked inside Enscape. When in doubt, bake.

## Bake

**Bake** (in the [toolbar](../interface/toolbar.md)) writes the current result into the document as
ordinary Rhino objects: the terrain mesh, zone meshes, drawn analysis and annotation output, and scatter
instances, each on its [output layer](layers.md). After baking they are yours: they no longer rebuild and
can be edited, exported or sent to a render.

- If the terrain is out of date, Bake builds it first, so you never bake a stale preview.
- A hidden terrain is not baked; show it first.
- **Replace Previously Baked** (Terrain Settings, on by default) deletes the objects this terrain baked
  last time before adding the new set. Use **Untrack Selected** or **Untrack All** to keep particular
  baked objects safe from that.
- The **Scatter** card can bake on its own with **Bake this scatter**.
- Baked geometry keeps the print width and colour of its layer. **Preview Line Weight** affects the screen
  only.

## The preview equals the bake

A bake draws exactly what the preview showed: same geometry, same layers, same colours, same text. If a
baked result ever differs from what you saw, that is a bug worth reporting. The only deliberate difference
is **Preview Line Weight** other than 1.0x.

Text follows your Rhino annotation style in both; see [Layers](layers.md).

## Detaching: mhConvertToRhino

[`mhConvertToRhino`](../commands/mhconverttorhino.md) bakes the selected terrain and then *removes the
terrain definition*. What remains is plain Rhino geometry. Objects placed by Plant or Orient cards stay in
their current pose and are released. It is one undo step. Use it to hand a finished terrain on without the
MoleHill definition.

Delete removes a terrain and its generated output; Convert keeps the output as baked objects.

## See also

- [Terrain Settings](../interface/settings.md)
- [Build stack](build-stack.md)
