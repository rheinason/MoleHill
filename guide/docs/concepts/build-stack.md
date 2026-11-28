# Build stack

## Bottom to top

The **Modifiers** tab is a stack drawn bottom to top, in the order it is applied. The pinned
[Triangulate](../modifiers/triangulate.md) card at the bottom makes the base surface; each card above it
receives the **incoming mesh** produced by everything below and passes a changed mesh up.

<!-- shot: concepts/build-stack-order | Modifiers tab with Triangulate (bottom), Grade Pad, Remesh, Smooth cards; arrow annotation "applied first -> last" running bottom to top -->

Order therefore matters. A Remesh below a Grade Pad evens out triangles before the pad is cut in; above it,
it re-evens the graded result. Drag a card by its grip to change the order and the terrain rebuilds.

Cards on other tabs are not part of this stack. Objects, zones, analyses and annotations all work on the
*finished* terrain.

## What triggers a rebuild

With **Live** ticked in the [toolbar](../interface/toolbar.md), these rebuild the selected terrain:

- editing, adding, removing, reordering, enabling or disabling a card;
- changing a source object, or objects on a watched layer;
- changing **Detail Size**, or switching the layer template.

Display-only changes do not rebuild: terrain colour, opacity, wires, preview line weight, visibility,
and colour ramp edits only redraw.

While you drag a slider or type, rebuilds are paced so they keep up with your input without piling up.
Edits that change nothing a card builds from (renaming a card, for example) do not rebuild at all.

With **Live** off nothing builds. Edits are stored, the terrain is flagged as having unbuilt edits, and
**Rebuild** brings it up to date. Use this on large terrains while you set up many changes.

Only the work that changed is redone: inserting a card, or editing one near the top, reuses the results
of the cards below it.

## Cards with nothing to do

A card that cannot change the terrain yet (a Grade Pad with no boundaries) is skipped and says *Not
applied* with a reason; see [Cards](../interface/cards.md). Disabling a card has the same effect on
purpose.

## Locks

The **Lock** button locks the terrain's managed objects in the document. It is about the *document
objects*, not the definition: you can still edit cards. See [Toolbar](../interface/toolbar.md).
<!-- verify: precisely what Lock prevents (selection or editing of the managed objects); tooltip only -->

## Getting unstuck

A build that runs for a long time shows its stage and elapsed time in the **Status** strip. **Reset
Build** cancels it and clears queued rebuilds. For very large terrains, **Warn Before Slow Builds**
(Terrain Settings) warns first.

## See also

- [Preview and bake](preview-and-bake.md)
- [Cards](../interface/cards.md)
