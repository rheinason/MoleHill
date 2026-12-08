# Retopo

Replaces the terrain with a quad-dominant mesh whose edges flow along creases and breaklines.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add Modifier ‣ Retopo

    Grasshopper
    :   Retopo

![Retopo card expanded with Quads on, Show Field on, Crease Angle 25 degrees and Edge Length 3 m.](../images/modifiers/retopo-card.webp){ .screenshot }

## Usage

1. Add **Retopo**, usually near the top of the stack as a finishing step (it can be placed anywhere).
2. With **Show Field** on, check that the crossed segments run along road edges, ridges and batter toes. Assign **Breaklines** to steer them.
3. Tick **Quads** to replace the mesh with the quad-dominant result. Set **Edge Length** to the quad size you want.

![A graded hillside as triangles, then the Retopo quad mesh with edges aligned to the pad and the field overlay drawn.](../images/modifiers/retopo-before-after.webp){ .screenshot }

## Properties

Breaklines
:   Curves (road edges, ridges) the quad flow follows, in addition to creases detected from the mesh and the mesh border.

Quads
:   Replace the terrain with a quad-dominant mesh that flows along creases and breaklines (uses **Edge Length** as the quad size). Hole-free by construction; retaining walls pass through untouched. Default off: the incoming mesh is kept and only the field is previewed.

Show Field
:   Draw the computed flow field as crossed short segments along the two quad directions, coloured by direction, to confirm the flow runs along creases and breaklines. Default off.

Crease Angle
:   Align the field to interior creases (batter toes, slope breaks) folding at least this many degrees. A true angle in degrees; default `0` (align to the mesh border and breaklines only). Around 20 to 35 catches batter toes.

Edge Length
:   Target quad size, model units. Default `0`: derive from the mesh's extent and density (summary: *Edge Length auto*). Preview builds run at twice this size.

## Results

Summary: `Edge Length 3 · Quads on` or `Edge Length auto · field preview`. No result rows.

## Tips and limitations

- The result is mostly quads. Retopo builds a triangle mesh along the flow, then joins neighbouring triangles into quads; a triangle with no good partner stays a triangle. Expect a few, most often along breaklines, creases and the border. The result never has holes.
- With **Quads** off nothing changes in the terrain: use it to inspect the field before committing.
- Walls from a Retaining Wall card are passed through untouched.

## See also

- [Remesh](remesh.md)
- [Retaining Wall](retaining-wall.md)
