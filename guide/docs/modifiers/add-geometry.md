# Add Geometry

Adds extra points, breaklines and contours to the incoming mesh, so the terrain passes through them.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add Modifier ‣ Add Geometry

    Grasshopper
    :   Add Geometry

![Add Geometry card expanded above Triangulate with eight points and two breaklines assigned and the Peel Border section closed.](../images/modifiers/add-geometry-card.webp){ .screenshot }

## Usage

1. Add the card with **Add Modifier**. It starts empty and does nothing: *Not applied — no geometry selected.*
2. Assign **Points**, **Breaklines** or **Contours** with the **Objects** and **Layers** pills.
3. Rebuild. The new geometry is inserted into the incoming mesh and the mesh is re-triangulated around it.

Use it for a design feature that should not be part of the base survey, for example a pad edge drawn after the survey was imported. Because it is a card, you can switch it off to see the terrain without it.

## Properties

### Sources

Points
:   Points that become terrain vertices at their own height.

Breaklines
:   Curves whose edges the mesh keeps. Each vertex sets the height along the edge.

Contours
:   Contour curves. Their vertices set terrain height.

### Peel Border

Same rows and defaults as on [Triangulate](triangulate.md#peel-border): **Enabled**, **Max Edge**, **Max Angle**, **Slope Limit**. The summary shows **On** or **Off**.

## Results

The collapsed summary reads like `2 points · 1 breakline · 0 contours`. No result rows.

## Tips and limitations

- Heights come from the geometry, not from the terrain below. A point placed at the wrong Z creates a spike.
- Order matters: grading cards above this card see its breaklines as lines they may not cross (see **Grade Through Breaklines** on the grading cards).
- A card low in the stack changes the mesh every card above it works on, so those cards rebuild when you edit it.

## See also

- [Triangulate](triangulate.md)
- [Remesh](remesh.md)
- [Breaklines](../concepts/breaklines.md)
