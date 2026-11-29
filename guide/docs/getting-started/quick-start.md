# Quick Start

In this tutorial you build a small site from scratch: a hillside with a level pad, a path, contours and
spot heights. Along the way you meet every basic part of MoleHill. Allow 20 to 40 minutes.

You need Rhino 8 with MoleHill installed ([Installing](installing.md)). You do not need any files; you
draw the whole scene yourself with a few Rhino commands.

!!! tip
    Every number below is in **metres**. If you work in another unit, set the document to metres for this
    tutorial (**File ‣ Properties ‣ Units**), or scale the numbers to suit.

![The finished tutorial terrain in plan with contours and spot heights, beside the MoleHill panel showing the modifier stack.](../images/getting-started/qs-finished.webp){ .screenshot }

## Part 1: Draw the scene

MoleHill reads ordinary Rhino geometry. Its sources are the objects (or whole layers) you point it at.
Start a new Rhino document with a **Large Objects, Meters** template (or any template, then set
**File ‣ Properties ‣ Units** to Meters).

### Make three layers

In Rhino's Layers panel create three layers: `Site Points`, `Design` and `Zones`. Make `Site Points` the
current layer.

### Draw the survey points

With the `_Point` command, type each coordinate at the command line and press ++enter++. The points
form a gentle slope rising towards the top right:

| x | y | z |
|---|---|---|
| 0 | 0 | 10 |
| 40 | 0 | 10.5 |
| 80 | 0 | 11 |
| 0 | 30 | 11 |
| 40 | 30 | 12 |
| 80 | 30 | 13 |
| 0 | 60 | 12.5 |
| 40 | 60 | 14 |
| 80 | 60 | 15.5 |
| 0 | 90 | 14 |
| 40 | 90 | 16 |
| 80 | 90 | 18 |

Heights count: MoleHill uses each point's Z as the ground height there.

### Draw a breakline

A **breakline** is a curve whose edges the terrain keeps, such as a ridge, a kerb or the top of a bank.
Switch to the `Design` layer and draw a polyline with `_Polyline` through these three points, in order:
(10, 20, 11.2), (45, 45, 13.2), (75, 80, 17). Press ++enter++ to finish. It runs diagonally up the slope.

### Draw the pad and the path

Still on `Design`:

- **Pad.** Use `_Polyline` with **Close** to draw a rectangle through (50, 55, 15), (70, 55, 15),
  (70, 75, 15) and (50, 75, 15). The Z of a pad curve is the finished level of the pad: 15 m. The
  ground there is lower at one corner and higher at another, so the pad will need both cut and fill.
- **Path.** Use `_Polyline` through (8, 15, 10.9), (40, 20, 11.2) and (72, 15, 11.4). This is the
  centreline of a road; its Z is the finished road height. It stops short of the terrain border so its
  side slopes have ground to meet at both ends.

### Draw a zone area

Switch to the `Zones` layer and draw a closed rectangle through (0, 0, 0), (40, 0, 0), (40, 45, 0) and
(0, 45, 0). It marks a garden area for later.

![The Rhino perspective viewport showing the twelve points, breakline, pad rectangle, path polyline and zone rectangle on three layers, with no terrain yet.](../images/getting-started/qs-drawn.webp){ .screenshot }

You should see 12 points and four curves floating in the viewport, and no surface yet.

## Part 2: Create the terrain

1. Select the 12 points and the breakline polyline (not the pad, path or zone curves).
2. Run the command [`mhCreateTerrain`](../commands/mhcreateterrain.md).

The MoleHill panel opens, a new terrain is selected, and a mesh appears in the viewport.
<!-- verify: the default name given to a new terrain (the code calls NextTerrainName; the pattern was not read) -->

`mhCreateTerrain` takes the selected points as the terrain's **Points** and the selected curves as its
**Breaklines**. The panel's **+** button (tooltip: *Create a new terrain*) does the same from the panel.
With nothing selected, both create an empty terrain that you fill in by hand, as in the next part.

![The first terrain mesh with wires visible beside the panel toolbar and the collapsed Triangulate card.](../images/getting-started/qs-first-terrain.webp){ .screenshot }

### Read the panel

The panel has a toolbar across the top, then the **Terrain Settings** and **Status** cards, then five tabs.

The first toolbar row holds the **Terrain** name field (type to rename, or open the list to switch
terrain) and the buttons to create, duplicate and delete a terrain, plus a **more** button for importing
and exporting terrain definitions. The second row holds **Rebuild** (tooltip *Force rebuild terrain
now*), **Reset Build**, the **Live** checkbox, and, at the right, **Bake**, **visibility** (the eye) and
**lock**.

The tabs are **Modifiers**, **Objects**, **Zones**, **Analysis** and **Annotation**. This tutorial uses
all of them except Objects. The [interface tour](../interface/index.md) explains each.

## Part 3: Sources, layers and the Triangulate card

The bottom card on the **Modifiers** tab is **Triangulate**. It is the base of every terrain and cannot
be removed. It is where the ground's source geometry is assigned. Click its header to expand it.

You see the rows **Points**, **Contours** and **Breaklines**, then closed sections for
**Additional Sources**, **Boundaries** and **Settings**.

![The expanded Triangulate card with 12 point objects and 1 breakline object assigned and the Additional Sources, Boundaries and Settings sections closed.](../images/getting-started/qs-triangulate-card.webp){ .screenshot }

### Objects and Layers

Each source row has two buttons:

- **Objects** (it reads `12 Obj` once assigned) lets you pick objects in the viewport. Press
  ++enter++ to accept. The pick **replaces** the previous set.
- **Layers** lets you assign whole layers. Every matching object on a layer is used, now and in the
  future.

Try the layer route. On the **Points** row, click **Layers** and tick `Site Points`. Then click the
small clear button beside **Objects** to drop the picked objects. The row now reads `1 Layer`. Nothing
changes in the terrain, because the same points arrive by layer.

Now, with the layer assigned, draw a thirteenth point at (60, 100, 20) on `Site Points`. Because **Live**
is ticked (the default), the terrain extends to include it within a moment. Press ++ctrl+z++ to undo the point.
<!-- verify: Live is ticked by default on a new terrain (LiveUpdateEnabled default) -->

!!! note
    A point that lies on a layer MoleHill watches is a source. Moving or deleting it changes the terrain.
    This is what "live" means in MoleHill: the terrain is a function of your drawing.

### Live update and Rebuild

The **Live** checkbox (tooltip: *Automatically rebuild when referenced Rhino geometry or layers
change*) rebuilds the terrain whenever a source changes. Untick it for a heavy terrain: edits then wait
until you press **Rebuild** (*Force rebuild terrain now*). **Reset Build** cancels a stuck build and
clears the queued ones; you will rarely need it.

Try it. Untick **Live**, move one point up 5 m, and notice the terrain stays put. Press **Rebuild** and it
updates. Undo the move, tick **Live** again, and the terrain returns to where it was.

### Breaklines matter

Expand **Breaklines** and note the polyline is assigned. Turn on **Show Wires** in the Terrain Settings
card and find the ridge: the mesh has edges exactly along it. On the **Breaklines** row click **Objects**,
deselect the breakline with ++shift++ click, press ++enter++, and watch the ridge disappear from the
mesh. Undo with ++ctrl+z++ to bring it back.

## Part 4: Grade a pad

A **Grade Pad** modifier cuts and fills the terrain to a level pad and slopes the sides (the batters) back
to meet the ground.

1. On the **Modifiers** tab, click **Add Modifier**. A list with a search box opens.
2. Type `pad` and choose **Grade Pad** (subtitle *Level pad, batter to daylight*).
3. The new card appears above Triangulate. Expand it.
4. On **Boundaries**, click **Objects**, pick the pad rectangle, and press ++enter++.

The terrain rebuilds with a flat pad at 15 m and sloped sides.

![A close-up of the graded pad with batter slopes beside the expanded Grade Pad card showing its slopes, Max Distance and Grade Through Breaklines rows.](../images/getting-started/qs-grade-pad.webp){ .screenshot }

!!! note
    The stack is applied from the bottom up: Triangulate first, then each card above it in turn. The
    result of one card is the **incoming mesh** of the next.

### Slopes are in your unit

**Fill Slope** is the batter used where the ground is below the pad (an embankment). The default is a
33 degree batter, which the card shows as about 65% in the default unit. **Cut Slope** is the batter
where the ground is above the pad; left blank, it uses the Fill Slope.

Set **Fill Slope** to a gentler `1:3` (vertical:horizontal) and watch the embankment spread out. Type
`50%` into **Cut Slope** and the cut sides steepen. You can type any unit into any slope field: `25%`,
`150prom`, `14deg`, `1:3`, `1v:3h`. The field converts. `1:3` is read as one unit of rise over three of
run, so it is the flat batter. See [slope units](../concepts/index.md) for the full rules.

**Max Distance** limits how far the batter may reach (0 means unlimited). **Grade Through Breaklines**
decides whether the pad may regrade across a breakline. Leave it off here: the ridge you drew stops short
of the pad, so you will see no difference.

### Set your preferred slope unit

Slope fields show in one unit across the whole panel. Open the **Terrain Settings** card and change
**Slope Units** between **Percent (%)**, **Promille (‰)**, **Ratio (1:3)** and **Degrees (°)**. Every
slope in the panel redisplays. This is a personal preference, stored with your Rhino settings and not in
the document.
<!-- verify: the Terrain Settings card is expanded by default and the dropdown shows these four entries (label text derived from code: Name + Suffix; Ratio is special-cased) -->

![The Terrain Settings card with the Slope Units dropdown open showing Percent, Promille, Ratio and Degrees.](../images/getting-started/qs-slope-units.webp){ .screenshot }

## Part 5: Grade a path

A **Grade Path** grades a road or path along a centreline.

1. **Add Modifier**, type `path`, choose **Grade Path** (*Road corridor, batter to daylight*).
2. Expand it. On **Centerlines**, click **Objects**, pick the path polyline, press ++enter++.
3. Leave **Width** at its default of 2, or set it to `4` for a car-width drive.

The terrain gains a level strip that follows the centreline's height, with batters to each side. The
centreline's Z is the finished surface of the road.

![The graded path cutting across the slope with batters beside the expanded Grade Path card showing Centerlines, Width 4 and the slope rows.](../images/getting-started/qs-grade-path.webp){ .screenshot }

**Variable Width** lets you draw width-edge curves instead of using a constant width. That is covered on
the [Grade Path](../modifiers/grade-path.md) page.

## Part 6: Measure with analyses

Analyses evaluate the terrain without changing it. Open the **Analysis** tab.

### Slope

1. Click **Add Analysis**, choose **Slope** (*Slope preview*).
2. The terrain is coloured by slope. The card's badge reads **Preview**.

The card has a **Units** choice (Percent, Promille, Ratio, Degrees) for the colour range, a colour ramp
you can drag, and a result row **Min / Avg / Max** after the build.

![The terrain coloured by slope beside the Slope analysis card with its Units, colour ramp and Min / Avg / Max result row.](../images/getting-started/qs-slope-analysis.webp){ .screenshot }

The eye in the **Analysis** tab header toggles analysis colours on and off.

### Cut / Fill

1. **Add Analysis**, choose **Cut / Fill** (*Signed delta preview*).
2. With no reference set, it compares the terrain as first triangulated with the finished terrain, so it
   measures what your grading moved.

The terrain is now coloured by depth of cut and fill, and the card reports **Cut / Fill / Net** volumes.
Tick **Balance Line** to draw the line where cut meets fill.

![The terrain coloured by cut and fill with the balance line, beside the Cut / Fill card showing Balance Line ticked and the Cut / Fill / Net row.](../images/getting-started/qs-cut-fill.webp){ .screenshot }

Only one analysis colours the terrain at a time. The card badges tell you which is in **Preview**; turn
the others off with their checkbox.
<!-- verify: which analysis wins when two colouring analyses are enabled at once -->

## Part 7: Draw with annotations

Annotations describe the terrain as drawing: contours, labels and so on. Open the **Annotation** tab.

### Contours

1. **Add Annotation**, choose **Contours** (*Contour lines at fixed intervals*).
2. Set **Interval** to `1`, and leave **Base Elevation** at 0 and **Major Every** at 5.
3. Tick **Label Contours**.

Contour curves appear on the terrain at every metre, with every fifth level major.

![A plan view of the terrain with 1 m contours and labels beside the Contours card.](../images/getting-started/qs-contours.webp){ .screenshot }

### Spot Heights

1. **Add Annotation**, choose **Spot Heights** (*Elevation labels at points, along curves or on a grid*).
2. **Placement** offers **Points**, **Curves** and **Grid**. Choose **Grid**, and set **Grid Spacing** to `20`.
3. Optionally assign **Boundaries** (closed curves) to limit the labels; leave it blank to cover the whole terrain.

Elevation labels appear on a regular grid, each on the terrain surface.

![A plan view with a 20 m grid of spot heights over the contours beside the Spot Heights card set to Grid placement.](../images/getting-started/qs-spot-heights.webp){ .screenshot }

Generated text takes its size from the terrain's annotation style, so labels read correctly at your plot
scale. See [Annotation](../annotation/index.md).

## Part 8: Zones

A **zone** is a named area of the terrain with its own colour and its own area quantities. Open the
**Zones** tab.

1. Click **Add Zone**, then choose **Add Zone** from the menu.
2. Rename the zone `Garden` (the name field at the top of the card).
3. On **Zone Area**, click **Objects**, pick the rectangle on the `Zones` layer, press ++enter++.
4. Expand the card's results to read its **Plan area** and **Surface area**.

The terrain is split along the rectangle, and the zone gets its own colour swatch. The **Terrain** and
**Zones** buttons beside the heading switch the viewport between the whole terrain and the zone meshes.

![The Garden zone shown in the Zones view beside the Zones tab with the Garden card expanded and its Plan area and Surface area results.](../images/getting-started/qs-zones.webp){ .screenshot }

The **Add Zone** menu also offers **From Layers...**, which creates one zone per layer you pick. See
[Zones](../zones/index.md).

## Part 9: Bake and detach

Everything so far is live preview: the viewport shows MoleHill's output, but the objects are not in your
Rhino document. To get ordinary geometry:

### Bake

Click the **Bake** button in the toolbar (tooltip *Bake the terrain to document objects*). MoleHill adds
the terrain mesh, the contours, the labels and the other visible outputs to the document, each on its
output layer, under a layer tree named after the terrain.
<!-- verify: the exact root layer name for the first terrain, and that baked objects land on those layers -->

Baking is repeatable and keeps the live terrain. With **Replace Previously Baked** ticked in the Terrain
Settings card, the next bake deletes the previous bake set first. If you edit a baked object and want to
keep it, use **Untrack Selected**, so the next bake leaves it alone. **Untrack All** does it for every
baked object.

A **Scatter** card in the Objects tab has its own **Bake this scatter** button, which bakes only that
card's blocks and leaves the rest of the terrain alone. The other cards bake with the whole terrain.

!!! note
    Bake takes what is visible. If you hid the terrain with the eye button, show it again before baking.

### Detach with mhConvertToRhino

[`mhConvertToRhino`](../commands/mhconverttorhino.md) bakes the selected terrain and then **removes** it
from MoleHill, leaving plain Rhino geometry and no live connection. Use it to hand a finished design on.
Do not run it now if you want to keep the tutorial terrain; if you do, ++ctrl+z++ undoes it in one step
(named *Detach MoleHill Terrain*).

## Part 10: Save

Save the file with ++ctrl+s++. The whole terrain definition, with its cards, settings and choices, is
saved **inside the `.3dm`**. There is no sidecar file. Open the file later with MoleHill installed and the
terrain is there, ready to rebuild.

Two things are not in the file:

- your **Slope Units** preference, which is personal;
- the plug-in itself. Someone who opens the file without MoleHill keeps the data but sees none of the live
  terrain. **Bake** first, or use `mhConvertToRhino`, when you share a file with someone who does not use
  MoleHill.

To move a terrain's setup between files, use the **more** button beside the delete button and choose
**Export Terrain Definition...** or **Import Terrain Definition...**.

## Where next

- [The interface](../interface/index.md): every button, tab and card state.
- [Concepts](../concepts/index.md): how the terrain is built, how the stack is applied, how grading works.
- [Modifiers](../modifiers/index.md): Retaining Wall, In-Situ Stair, Remesh, Smooth, Sculpt and more.
- [Objects](../objects/index.md): plant, orient and scatter things on the terrain.
- [Commands](../commands/index.md): drape curves, suggest a route, balance a pad, import survey points.
- [Quick Start for Grasshopper](quick-start-grasshopper.md): the same ideas as components.
- [Troubleshooting](../troubleshooting/index.md): when a build does not do what you expect.
