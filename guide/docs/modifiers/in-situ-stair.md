# In-Situ Stair

Builds stair solids on a walkable surface you supply, deriving the tread depth from the surface and the riser height.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add Modifier ‣ In-Situ Stair

    Grasshopper
    :   In-Situ Stair

![In-Situ Stair card after a build with two reference surfaces, Riser Height 0.15 m, Min Tread Depth 0.28 m and the read-only Tread Depth and Step Count filled.](../images/modifiers/in-situ-stair-card.webp){ .screenshot }

## Usage

1. Model the walkable surface of the stair run as a mesh, surface, polysurface or extrusion: the sloping plane the stair will be cut into.
2. Add **In-Situ Stair** and assign it under **Reference**.
3. Set **Riser Height**. Rebuild: MoleHill derives the tread depth from the surface and the riser height, builds the stair solids, and shows the results in **Tread Depth** and **Step Count**.
4. Set **Min Tread Depth** to flag steps that are too shallow: undersized solids are coloured bright red.

![A bank with two reference ramps, then the stair solids cut into it with tread-depth labels; the steeper flight with undersized treads is red.](../images/modifiers/in-situ-stair-before-after.webp){ .screenshot }

## Properties

Reference
:   The walkable surface or surfaces. Accepts meshes, surfaces, polysurfaces and extrusions, by object pick or layer.

Riser Height
:   Vertical rise per step, model units. Default 0.15 m. The stair modifier derives tread depth from the supplied walkable surface and this riser height.

Min Tread Depth
:   Minimum acceptable derived tread depth, model units. Values greater than 0 colour undersized stair solids bright red; `0` (default) disables the warning.

Max Distance
:   Maximum grading reach away from the stair, model units. `0` (default) means unlimited; smaller values stop the batter sooner.

Show Tread Labels
:   Show one viewport tread-depth label per interpreted stair surface. Default off.

Tread Depth
:   Read-only. The derived horizontal tread depth across the interpreted stair surfaces, or *(build to compute)* before the first build.

Step Count
:   Read-only. The generated tread-count summary across the interpreted stair surfaces, or *(build to compute)*.

## Results

Summary before a build: `1 reference surfaces · Riser Height 0.15`. After a build: `2 surfaces · Tread Depth 0.30`. With no reference the card shows *Not applied — no reference surface selected.* The read-only **Tread Depth** and **Step Count** rows are the result rows.

## Tips and limitations

- The tread depth follows from the surface slope: a steeper surface gives shallower treads for the same riser. Use **Min Tread Depth** to find where it becomes too steep.
- The ground around the stair is graded out from its footprint as a batter, the way a pad's is, at a fixed 33 degrees (the card has no slope row; the Grasshopper [In-Situ Stair](../grasshopper/in-situ-stair.md) component's **Slope Angle** input sets it). **Max Distance** limits how far that batter reaches (0 means unlimited); smaller values stop it sooner.

## See also

- [Retaining Wall](retaining-wall.md)
- [Grade Path](grade-path.md)
