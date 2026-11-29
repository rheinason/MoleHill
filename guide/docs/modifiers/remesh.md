# Remesh

Rebuilds the terrain's triangles so they are even in size, while keeping every vertex on the surface and keeping creases and breaklines.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add Modifier ‣ Remesh

    Grasshopper
    :   Remesh

![Remesh card expanded in Even Triangles mode with one breakline layer, Edge Length 2 m and Crease Angle 10 degrees.](../images/modifiers/remesh-card.webp){ .screenshot }

## Usage

1. Add **Remesh** above the cards whose input you want to be even (a grading card works better on a regular mesh).
2. Leave **Mode** on **Even Triangles**.
3. Set **Edge Length**. Smaller is denser, larger is coarser. Leave it at `0` to keep the mesh's approximate face density.
4. Add **Breaklines** if curves must survive as edges.

![A hillside triangulated from scattered points with ragged triangles, then the same terrain remeshed to even 2 m triangles that follow the breaklines.](../images/modifiers/remesh-before-after.webp){ .screenshot }

Preview builds run at twice the Edge Length, so a live drag is faster than the final build.

## Properties

Mode
:   Default **Even Triangles**.

    - **Even Triangles**: makes triangles more even across the terrain. It can take longer on large meshes and may cross shallow retaining walls.
    - **Full Rebuild**: retriangulates the terrain while keeping wall edges and breaklines. The triangles may be less even. Never crosses a wall or breakline.
    - **Local Refine**: refines triangles in place and preserves the existing topology. It is faster on large meshes and can leave less even triangles.

Breaklines
:   Curves whose edges the remesh keeps. Creases detected from the mesh are kept as well (see **Crease Angle**).

Edge Length
:   Target edge length, in model units. The remesh regularises the whole terrain toward even triangles of this size while keeping every vertex exactly on the surface. Smaller is denser, larger is coarser. Default `0`: preserve the mesh's approximate face density across its plan area (the summary shows *Edge Length auto*).

Crease Angle
:   Edges where the mesh folds at least this many degrees (batter toes, slope breaks) are kept: vertices slide only along them and no edge flips across. A true angle in degrees; default 10 on a new card. Creases are detected from the mesh and never saved as breaklines, so a toe you smoothed away is not kept. Around 10 catches batter toes down to 1:3 and leaves rough scanned ground alone; much lower breaks the creases up. `0` disables.

Min Angle
:   *(Full Rebuild only.)* Minimum triangle angle in degrees, 0 to 34. The refinement splits skinny triangles until none is sharper than this. Around 20 to 30 gives well-shaped triangles; above about 34 the refinement may not terminate. Default `0`: no angle limit.

Max Area
:   *(Full Rebuild only.)* Maximum triangle area. The refinement inserts points until every triangle is under this area, capping triangle size independently of **Edge Length**. Default `0`: no area limit.

## Results

Summary: `Edge Length 2 · Crease Angle 10 deg`. No result rows.
## Tips and limitations

- **Crease Angle** of 10 is the default on new cards; cards saved before 1.7.1 keep the value they had (30 before that). Lower it by hand to match.
- A Remesh coarser than a curve's stations still keeps curved breaklines to within a few centimetres.
- On very large terrains, **Local Refine** is the fastest and safest; **Even Triangles** gives the best overall quality.
- **Smooth** (in Smooth mode), **Sculpt** and **Displace** only move existing vertices, so place a Remesh below them when the terrain is coarse.

## See also

- [Retopo](retopo.md) for quads
- [Simplify](simplify.md) for fewer triangles
- [Smooth](smooth.md), [Displace](displace.md)
