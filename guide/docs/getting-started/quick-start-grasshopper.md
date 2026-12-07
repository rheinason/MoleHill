# Quick Start for Grasshopper

The MoleHill components are in the **MoleHill** tab of Grasshopper. This short tutorial builds a terrain
from points and curves, grades a pad, colours the result by slope, and then reads a terrain made in
the Rhino panel into a graph. Allow 15 minutes. If you have not done the [Quick Start](quick-start.md),
read Parts 1 and 2 first: you reuse the same scene.

!!! note
    The components and the panel share one engine, so they give the same results for the same inputs.
    A Grasshopper graph is recomputed by Grasshopper; the panel keeps a stored, live terrain in the
    document. Choose by how you work, or combine them as in step 5.

## 1. Triangulate points and curves

1. Run `Grasshopper` and open a new definition.
2. Add a **Point** parameter, right-click it and choose **Set multiple points**, then select the 12 points
   from the Quick Start. Add a **Curve** parameter and set it to the breakline.
3. From the **MoleHill** tab, **Surface** panel, place **TIN Surface**. Connect the points to **Points**
   (`P`) and the curve to **Breaklines** (`B`).

The **Mesh** output (`M`) is the terrain. Preview it in the viewport. **Vertices** (`V`) and
**Face Count** (`F`) are also provided.

![A Grasshopper canvas with Points and Breakline parameters wired to a TIN Surface component, beside the previewed TIN mesh in the Rhino viewport.](../images/getting-started/gh-tin-surface.webp){ .screenshot }

**Boundary** (`D`) takes a closed curve that limits the terrain. **Tolerance** (`T`), **Max Edge** (`L`),
**Max Angle** (`A`) and **Slope Limit** (`S`) control how the border of the mesh is trimmed. With the
defaults, outlier triangles on the border are removed automatically.

## 2. Grade a pad

1. Add a **Curve** parameter set to the pad rectangle (Z = 15).
2. From the **Grading** panel place **Grade Pad**. Connect the TIN **Mesh** to its **Mesh** (`M`) input and
   the rectangle to **Boundaries** (`B`).
3. Add a **Number Slider** from 5 to 60 and connect it to **Slope Angle** (`S`). Add a second slider
   to **Fill Slope** (`Sf`).

Grasshopper slope inputs on the grading components are **degrees**. They do not follow the slope unit
you chose in the Rhino panel. A 1:3 batter is about 18.4 degrees, and 50% is about 26.6 degrees. The one
exception is Balance Grade Pad, whose slopes are text: a bare number is still degrees, but it also accepts
a unit, such as `25%` or `1:3`.

**Slope Angle** is the batter used where the ground is above the pad (cut). **Fill Slope** is the batter
where the ground is below the pad; 0 means the same as Slope Angle. The Rhino panel's Grade Pad card names
these the other way round: its **Fill Slope** is the main slope and its **Cut Slope** is the optional
override. Check which side you are setting when you move between the two.

The outputs are the graded **Mesh**, and **Cut Volume**, **Fill Volume** and **Net Volume** (cut minus
fill, so positive means net cut). Connect a **Panel** to the volumes to read them.

![A Grasshopper canvas with TIN Surface feeding Grade Pad, two angle sliders and three panels showing cut, fill and net volumes, beside the graded pad in the viewport.](../images/getting-started/gh-grade-pad.webp){ .screenshot }

## 3. Colour by slope

1. From the **Analysis** panel place **Slope Analysis**.
2. Connect the Grade Pad **Mesh** to **Mesh** (`M`).
3. **Unit** (`U`) is an integer: 0 is ratio, 1 is percent (the default), 2 is degrees, 3 is promille.
   **Low** (`L`) and **High** (`H`) set the colour range; a High of 0 takes the range from the data.

**Colored Mesh** is the result. **Slopes**, **Min**, **Max** and **Average** report the numbers.

![A Grasshopper canvas with Grade Pad feeding Slope Analysis with Unit set to 1, beside the slope-coloured mesh in the viewport.](../images/getting-started/gh-slope-analysis.webp){ .screenshot }

## 4. Bake it

Use Grasshopper's own **Bake** command (right-click a component, or the Custom Preview bake). Grasshopper
bakes what the graph produced; it does not use the MoleHill panel's bake or its output layers.

## 5. Read a panel terrain into the graph

A terrain you have built in the Rhino panel, with all its modifiers, can feed a graph.

1. From the **Terrain** panel place **MoleHill Terrain Snapshot**.
2. Right-click the component and choose **Follow panel selection** to read the terrain currently selected
   in the panel, or choose a terrain from the list to bind to that one. A freshly placed Snapshot has
   neither chosen and shows a warning ("Choose a MoleHill terrain from the component menu or supply the
   Terrain text input") until you pick one. You can also feed a terrain name to its **Terrain** input
   (`T`).

Its **Terrain** output is a MoleHill Terrain. The other outputs give **Name**, **Revision**,
**Diagnostics**, **Key**, **Unit System** and **Status**. The snapshot updates when the panel's terrain
finishes a build. It never delivers a preview build, so what the graph receives is always a final result.

![A Grasshopper canvas with Terrain Snapshot wired to Deconstruct Terrain and panels reading Site and Current, beside the panel terrain in the viewport.](../images/getting-started/gh-terrain-snapshot.webp){ .screenshot }

Wire the **Terrain** output to the **Terrain** input (`T`) of a **Grade Pad**, **Grade Path**,
**Retaining Wall** or another MoleHill component to keep working on it in the graph; the **Mesh** input
is then optional. To turn it into plain Grasshopper geometry, use **Deconstruct Terrain**: it gives the
mesh, the breakline curves and the zone branches.

The Snapshot reads the panel's result and does not write back: changes made in the graph do not appear in
the panel's terrain. If the terrain is still building or its build failed, the **Status** output says so
and the component raises a warning instead of passing stale geometry.

## Where next

- [Grasshopper reference](../grasshopper/index.md): every component, its inputs and outputs.
- [Quick Start](quick-start.md): the Rhino-panel version of this tutorial.
- [Concepts](../concepts/index.md): how the terrain engine treats points, breaklines and boundaries.
