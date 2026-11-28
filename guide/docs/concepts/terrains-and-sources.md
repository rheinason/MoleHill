# Terrains and sources

## A terrain is a definition

A **terrain** is not a mesh. It is a saved *definition*: a name, a stack of [cards](../interface/cards.md)
and a few settings. MoleHill builds the mesh from the definition and redraws it whenever the definition or
its inputs change. The definition is stored inside the Rhino document (.3dm), so saving the file saves the
terrain and reopening it brings the terrain back, with its cards exactly as you left them.

Because the definition is small and the mesh is derived, you can change your mind at any point: reorder
cards, disable one, or edit the curves that feed it.

## Sources

A card reads Rhino geometry through **sources**: objects you picked, and layers you watch. See
[Editors](../interface/editors.md). Two rules matter:

- **MoleHill never moves or edits your source geometry.** Curves, points and meshes stay where they are,
  on their own layers.
- **Sources are live.** With **Live** on, editing a referenced object, or adding an object to a watched
  layer, rebuilds the terrain.

Watching a layer is the usual way to work: draw breaklines onto a layer, assign the layer once, and every
new curve is picked up automatically. Picking objects by hand suits one-off inputs.

The first card, [Triangulate](../modifiers/triangulate.md), takes the survey points and breaklines that
make the base surface. Later cards take their own inputs, such as the closed curve of a pad.

## Several terrains in one document

A document can hold any number of terrains. The toolbar's picker chooses the **selected terrain**; the
panel always shows that one. Each terrain has its own cards, layers and settings, and builds
independently. Uses include an existing and a proposed terrain side by side (an Earthworks or Cut / Fill
card can compare against another terrain), alternative designs, or separate sites.

**Duplicate** copies a terrain to make a variant. Export Terrain Definition in the toolbar's more menu
saves a terrain as a file for another document.

## Naming

The terrain's name is also the root of its layers (see [Layers](layers.md)), so renaming a terrain renames
them. Terrain names are made unique in a document.

## Requirements

The document needs real model units (File ‣ Properties ‣ Units). Without them MoleHill will not create or
build terrains and says so on the command line. See [Units and slopes](units-and-slopes.md).

## See also

- [`mhCreateTerrain`](../commands/mhcreateterrain.md)
- [Toolbar](../interface/toolbar.md)
