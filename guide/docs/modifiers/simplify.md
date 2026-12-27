# Simplify

Reduces the number of vertices in the incoming mesh while keeping it within a stated height difference, or down to a vertex count.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add Modifier ‣ Simplify

    Grasshopper
    :   Mesh Simplify

![Simplify card expanded in Deviation mode with Max Deviation 0.05 m.](../images/modifiers/simplify-card.webp){ .screenshot }

## Usage

1. Add **Simplify** above the cards whose result you want to lighten (typically above Triangulate or Remesh).
2. Choose a **Mode**. **Deviation** is the safe default: you state how far the result may differ in height from the incoming mesh.
3. Set the value and rebuild.

The mesh border and grading and wall breaklines are kept in place; points along their straight stretches are removed. The mesh shown should look the same, with fewer triangles on flat ground.

![A 65,000-face terrain mesh as a regular grid, then the same terrain simplified within 0.05 m: large triangles on flat ground and dense triangles where it curves.](../images/modifiers/simplify-before-after.webp){ .screenshot }

## Properties

Mode
:   How the amount of simplification is chosen. Default **Deviation**. Count modes report the error they achieved but do not limit it.

    - **Deviation**: limits the vertical difference from the incoming surface.
    - **Vertices**: caps the output vertex count. Reports the achieved error without imposing a deviation limit.
    - **Keep %**: converts a percentage of the incoming vertex count to a cap, rounded down. Reports the achieved error without imposing a deviation limit.

Max Deviation
:   *(Deviation mode.)* Largest permitted vertical difference from the terrain immediately before this modifier. Model units; default 0.05 m (in your model units); cannot be negative. The complete triangle overlay is verified. If no smaller mesh can meet the bound, the incoming mesh is kept.

Target Vertices
:   *(Vertices mode.)* Maximum output vertex count, including the vertices that borders and breaklines need. Default 50,000; minimum 3. If mandatory geometry alone exceeds the cap, the incoming mesh is kept with a diagnostic.

Retain
:   *(Keep % mode.)* Percentage of the incoming mesh's vertices to keep, 0 to 100, default 50. The cap is the incoming vertex count times the percentage, rounded down. 100% keeps the input unchanged; a cap below the mandatory geometry fails cleanly.

## Results

The collapsed summary shows the active limit: `Max Deviation 0.05`, `At most 50,000 vertices` or `Retain 50%`. The card has no result rows of its own. The achieved error, or the reason the incoming mesh was kept (each message starts with the card's name), appears in the **Status** strip under Terrain Settings with the rest of the build's messages.

## Tips and limitations

- If a card such as Smooth has moved or cut a breakline before Simplify, only the parts of it still on the terrain are kept as edges. **Status** says how many breaklines this affects.
- Later modifiers may change the surface, so the deviation holds against the terrain *immediately before* Simplify, not the final one.
- Earthworks can report a small volume difference, because Simplify does not conserve volume.
- Place Simplify above the grading cards you want to lighten: their breaklines and graded edges are kept, but Simplify does not remember grading cards that sit above it.

## See also

- [Remesh](remesh.md) for evenly sized triangles instead of fewer ones
- [Retopo](retopo.md)
