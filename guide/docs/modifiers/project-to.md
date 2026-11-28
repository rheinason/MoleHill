# Project To

Blends the terrain's heights toward another mesh or another MoleHill terrain.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add Modifier ‣ Project To

    Grasshopper
    :   Project To

<!-- shot: modifiers/project-to-card | Project To card expanded: Target Terrain None, Target Mesh "1 Mesh", one boundary, Strength 1, Feather 1 -->

## Usage

1. Add **Project To**. Until a target is chosen the card does nothing (*Not applied — no target selected.*).
2. Choose a **Target Terrain** (another MoleHill terrain in the document) or assign one **Target Mesh** (a Rhino mesh). Choosing one clears the other.
3. Optionally assign closed **Boundaries** to limit the effect.
4. Set **Strength**: 1 moves every covered vertex fully onto the target, lower values move it part way.

<!-- shot: modifiers/project-to-before-after | Viewport pair: existing ground with a design mesh floating above a boundary region, then the terrain pulled to the design mesh inside the boundary with a 1 m Feather at its edge -->

## Properties

Target Terrain
:   Another MoleHill terrain's latest completed final mesh. Choosing it clears **Target Mesh**. Default **None** (*meanwhile: nothing is projected*). Terrains that already project onto this one, directly or through others, are not offered, so a cycle is impossible.

Target Mesh
:   One Rhino mesh to project toward. Assigning it clears the terrain target. The row shows **Select Mesh**, then **1 Mesh** once picked, with a clear button.

Boundaries
:   Closed curves that limit the effect to the terrain inside them. Nested loops alternate included and excluded regions, so inner loops make donut holes. Leave empty to affect the whole terrain.

Strength
:   How far each covered terrain vertex moves toward the target elevation. Range 0 to 1, default 1.

Feather
:   Distance inside every boundary edge over which the effect rises smoothly from zero to full strength. Model units; default 1 m; at least 0.

## Results

Summary: `target mesh · 1 boundary · Strength 1` (or `target terrain`, or `no target`). The card reports no result rows.

## Tips and limitations

- Project To changes heights only; plan positions do not move.
- The terrain target is its latest completed build, so rebuild that terrain first if it is stale.
- Without boundaries the whole terrain is projected.

## See also

- [Grade Pad](grade-pad.md) for a pad with batters
- [Displace](displace.md)
- [Cut and fill](../analysis/cut-fill.md)
