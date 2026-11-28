# Curvature

Shows where the ground is convex, planar or concave, measured at a landform size you choose.

!!! reference "Reference"
    Panel
    :   Analysis ‣ Add Analysis ‣ Curvature / Landform

<!-- shot: analysis/curvature-card | Curvature card expanded in Landforms mode: Landform Size Auto showing a greyed resolved value, Key with three swatches, Flatness Tolerance 0.05, Results showing shares -->

Curvature finds ridges, hollows and flats. It reads the ground at the scale of the landform you ask
about, so small surface noise averages away. One measurement, two displays: flat landform classes, or
a continuous curvature value on a ramp.

## Usage

1. Add a **Curvature / Landform** card. The card itself is titled **Curvature**.
2. In **Landforms** mode each face is convex, planar or concave. Read the swatches in **Key**.
3. Change **Landform Size** to look at larger or smaller features.
4. Switch **Show** to **Curvature** for a graded colour.

<!-- shot: analysis/curvature-viewport | Terrain with a mound and a hollow coloured in three landform classes, Legend visible -->

## Properties

Show
:   **Landforms** (default) colours each face convex, planar or concave. **Curvature** colours it by how
    sharply it bends, convex warm and concave cool. Switching recolours without measuring again.

Key
:   The colour of each landform class. Shown in **Landforms** mode.

Measure
:   Shown in **Curvature** mode. **Mean**: how the ground bends overall. **Along**: the bend down the
    fall line, positive where a slope steepens over an edge, negative where it eases out at the foot.
    **Across**: the bend across the fall line, positive on ridges and spurs that shed water, negative
    in valleys that gather it.

Colour
:   Shown in **Curvature** mode. Curvature in 1 over model unit, convex positive. Default **Cool Warm**.
    The range is symmetric about zero, so the middle colour is straight ground. Ends are labelled
    **Concave** and **Convex**.

Landform Size
:   The radius the surface is measured over. Landforms about this size and larger show; smaller detail
    averages away. A 0.3 m hump shows at 0.5 m and is gone at 10 m. Blank is **Auto**: a tenth of the
    shorter plan side of the terrain, rounded to 1, 2, 2.5 or 5 (20 m on a 200 m site), shown greyed
    once built. Type a size to override, clear the box to return to Auto. Model length.

Flatness Tolerance
:   Ground within this height of flat across one landform size counts as planar; more bulge is convex,
    more dip is concave. It follows the landform size. Model length, default 0.05.

## Results

Landforms
:   Plan area of each class on the last build, for example "Convex: 31% (3,100 m²)". Copyable. "None
    measured" means the terrain has too few triangles to fit a surface.

In **Curvature** mode a note reads "Convex is positive and concave negative, in 1/model-unit."

## See also

- [Slope](slope.md)
- [Legend](../annotation/legend.md)
