# Objects

The **Objects** tab places Rhino objects and blocks on the terrain, and keeps them there as the terrain changes.

Modifiers shape the ground. Objects sit on top of it: a bench that must rest on the slope, a building
that must follow the grade, a thousand trees scattered across a planting area. An object card never
alters the terrain mesh. It moves existing objects (Plant and Orient) or adds new block instances
(Scatter), and it re-does that every time the terrain rebuilds.

<!-- shot: objects/tab-overview | Objects tab with one Plant, one Orient and one Scatter card collapsed, panel docked at default width -->

## The three object types

| Type | What it does | Adds new objects? |
|---|---|---|
| [Plant](plant.md) | Moves each source object straight down or up so its lowest point rests on the terrain. Keeps its tilt. | No, it moves yours |
| [Orient](orient.md) | Tilts each source object so its base lies on the terrain beneath it, then rests it there. | No, it moves yours |
| [Scatter](scatter.md) | Distributes instances of one or more blocks inside boundaries or along curves. | Yes, as a live preview until you bake |

Add a card with **Add Object** at the top of the tab. The menu has a search field, and each entry
carries a one-line description (Plant: "Place lowest point on terrain", Orient: "Fit the remembered
base across the terrain footprint", Scatter: "Scatter blocks across boundaries").

## Cards on this tab

Object cards follow the same card layout as modifiers (see [Cards](../interface/index.md)): a name you
can edit, an enable checkbox, a duplicate button and a delete button. Two differences:

- Object cards cannot be reordered. Each card works on its own sources, so order does not matter.
- **Delete** restores any objects the card is currently placing to the pose they had before.
  Unticking the enable checkbox does the same without deleting the card.

Every card starts with a **Sources** row (Scatter has its own source rows). A source can be individual
objects, whole layers, or both. A layer is watched: an object you add to that layer later is picked up
the next time the terrain builds. See [Source editors](../interface/editors.md).

## Live, bake and release

Plant and Orient are **live**. While a card controls an object, MoleHill re-fits it whenever the
terrain changes. That includes edits to a grade pad above the object, a Sculpt stroke, or a change to
the card itself.

- **Bake** (the terrain's bake button) leaves Plant and Orient objects exactly where they are and still
  controlled by their card. They are already real Rhino objects, so there is nothing to convert.
- **Release Selected** and **Release All** keep an object's current position and stop the card
  controlling it. A released object is also ignored by a watched layer, so it is not picked up
  again until you add it to the card by hand.
- Scatter instances are different. They exist only as a preview until you bake them. See
  [Scatter](scatter.md) for **Bake this scatter**.

Undo works on placement: moving a placed object and the live re-fit that follows it are taken back
together by one `++ctrl+z++`.

## The base of an object

Plant and Orient need to know which side of an object is its underside. This is the object's
**base**. It belongs to the object itself, not to a card, so it survives moving, copying, baking
and saving the file. See [Plant](plant.md#the-base) for how it is chosen and corrected.

## Blocks and linked block files

Scatter uses block definitions from the document. Two commands help when a block library lives in
separate files:

- [`mhExternalizeBlock`](../commands/mhexternalizeblock.md) saves a block definition to its own
  `.3dm` file and links the document's block to it, so the same planting library can serve several
  projects.
- [`mhUpdateAllLinkedBlocks`](../commands/mhupdatealllinkedblocks.md) refreshes every linked block
  from its file, which updates every scatter that uses them.

## See also

- [Zones](../zones/index.md): a Scatter card can plant into selected zones instead of drawn boundaries.
- [Report Table](../annotation/report-table.md): its **Planting** section lists the blocks a scatter placed.
