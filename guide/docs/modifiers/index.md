# Modifiers

A modifier is one step in the list that turns your input geometry into a terrain mesh. Each step takes the
**incoming mesh** from the step below it, changes it, and hands the result up.

Modifiers live on the **Modifiers** tab of the MoleHill panel, in the **MODIFIER STACK**. Each one is a
card (see [Cards](../interface/cards.md)); this section describes every card type.

![The Modifiers tab with four collapsed cards (Triangulate pinned at the bottom, then Add Geometry, Grade Pad and Remesh), each showing its summary line.](../images/modifiers/stack-overview.webp){ .screenshot }

## How the stack works

**Bottom-up.** The stack is read from the bottom. The first card is always **Triangulate**: it builds the
base mesh from your points, contours and breaklines, it is marked **Pinned**, and it cannot be moved,
duplicated or deleted. Every other card sits above it and works on the mesh produced by the cards below.
So order matters: a **Remesh** placed below a **Grade Pad** remeshes the ground the pad then grades; placed
above, it remeshes the graded result. See [the build stack](../concepts/build-stack.md).

**Adding.** The **Add Modifier** button opens a searchable list. Type to filter by name, initials
(`rw` for Retaining Wall) or synonym (`kerb`), use Up and Down to move, press Enter to add, and Esc to
close. The button's tooltip reads "Add a modifier above the base geometry". <!-- verify: whether the new card lands directly above Triangulate or at the top of the stack --> The list is flat: it is not grouped, and
the table below is only a guide to what each modifier is for.

**Enable and disable.** Each card has an enable checkbox. A disabled card stays in the stack with its
settings but is skipped, so you can compare the terrain with and without it.

**Reorder.** Drag a card by its handle to move it. Only the pinned Triangulate card cannot be moved.

**Rename, duplicate, delete.** The card name is editable (press Enter or click away). Each card can be
duplicated or deleted from its header.

**Cards that cannot act.** A card that has nothing to work on says so instead of failing, for example
*Not applied — no boundaries selected.* A card like that is skipped and the rest of the stack still builds.

**Summaries.** Collapsed, a card shows a one-line summary of its settings (for example *1 boundary · Fill 65%*).
Slopes in summaries and fields are shown in your slope unit.

**Rebuilding.** With **Live** ticked in the toolbar, the terrain rebuilds automatically when referenced Rhino
geometry or layers change. With it off, use the Rebuild button. Cards below the one you changed are reused, not rebuilt. <!-- verify: user-visible wording of partial rebuilds -->

**Source inputs.** Rows that take Rhino geometry (**Points**, **Breaklines**, **Boundaries** and so on) have
two pills: **Objects** (shows `N Obj` once assigned), which replaces the referenced objects with your
selection, and **Layers**, which replaces the referenced layers. Objects added to a referenced layer later
are picked up on the next rebuild.

## Modifiers

| Modifier | What it does |
|---|---|
| **Base geometry** | |
| [Triangulate](triangulate.md) | The pinned base card: builds the mesh from points, contours, breaklines, a TIN mesh or a DEM, and trims it with boundaries. |
| [Add Geometry](add-geometry.md) | Adds more points, breaklines and contours to the incoming mesh. |
| **Mesh shape** | |
| [Simplify](simplify.md) | Reduces the vertex count while keeping the surface within a stated height error. |
| [Remesh](remesh.md) | Rebuilds the triangles to be even in size, keeping creases and breaklines. |
| [Retopo](retopo.md) | Rebuilds the terrain as quads that flow along creases and breaklines. |
| [Smooth](smooth.md) | Evens out heights, or rounds creases like a road's vertical curve. |
| [Sculpt](sculpt.md) | Raise, lower, flatten and smooth the ground by hand with brushes. |
| [Displace](displace.md) | Raises and lowers the ground with procedural noise or a greyscale image. |
| [Project To](project-to.md) | Blends the terrain toward another mesh or terrain. |
| **Grading** | |
| [Grade Pad](grade-pad.md) | A level pad with batters cut or filled out to daylight. |
| [Grade Path](grade-path.md) | A road or path corridor with batters to daylight. |
| [Grade Line](grade-line.md) | Batters away from a single design line, such as a ditch or a bund. |
| [Retaining Wall](retaining-wall.md) | Wall rails forced into the terrain, with optional batters, kerbs and freestanding walls. |
| [In-Situ Stair](in-situ-stair.md) | Builds stair solids on a walkable surface you supply. |

Everything here has a Grasshopper counterpart where one exists; see [Grasshopper](../grasshopper/index.md).

## Common ideas

**Breaklines.** A curve whose edges the mesh keeps. Grading cards treat the breaklines and graded edges of
the cards below them as lines they may not cross. Tick **Grade Through Breaklines** on a grading card to let
it regrade across them. See [Breaklines](../concepts/breaklines.md).

**Protect.** A curve that shields terrain from an edit without adding a mesh edge. Smooth, Sculpt and
Displace have a **Protect** row.

**Slopes.** Every slope field displays in your chosen slope unit and accepts any unit you type (`25%`,
`150prom`, `14deg`, `1:3`, `1v:3h`). `1:3` is read vertical:horizontal. See
[Slope units](../concepts/slope-units.md).

**Fill and cut slopes.** Grading cards have a **Fill Slope** (used where the terrain sits below the design)
and an optional **Cut Slope** (used where it sits above). Leave **Cut Slope** blank to use the fill slope for
both. A flatter slope reaches farther before it meets the ground.

**Max Distance.** On grading cards, the farthest the batter may reach. `0` means unlimited.
