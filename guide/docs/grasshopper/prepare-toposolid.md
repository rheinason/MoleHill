# Prepare Toposolid

Checks a terrain and reduces it to a Revit-ready package: outline profiles, a limited set of elevation points and a fingerprint.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Terrain ‣ Prepare Toposolid

    Nickname
    :   `Prep Toposolid`

    Panel
    :   No equivalent. This is a Grasshopper-only step that feeds [Write Toposolids](write-toposolids.md).

![Partition Terrain feeding Prepare Toposolid with Maximum Points 20000 and its Report in a Panel. Write Toposolids only loads inside Revit, so it is not shown.](../images/grasshopper/prepare-toposolid-canvas.webp){ .screenshot }

## Usage

1. Wire a **Terrain** that is a single-valued heightfield: one height for any point in plan, with no
   overhangs and no vertical faces.
2. Optionally set **Maximum Points** and **Vertical Tolerance**.
3. Send **Preparation** to [Write Toposolids](write-toposolids.md), or use the other outputs as plain
   geometry.

Prepare Toposolid leaves coordinates exactly where they are, and records the model units. Apply any
project or shared coordinate transform **before** this component. The unit conversion happens once,
later, using **Meters Per Unit**.

The elevation points keep the terrain's outline and the points its breaklines depend on, then add
more points where the surface needs them until the requested **Vertical Tolerance** is met or the **Maximum
Points** budget is used up. **Maximum Error** reports how far the reduced set actually is from the
terrain at the original vertices.

To make one Toposolid per region, wire the pieces from [Partition Terrain](partition-terrain.md) as a
tree and let each branch go through separately. A terrain that has zones writes them as
**Subdivisions** of its Toposolid.

Revit builds its own triangulation from the points, so the terrain's breaklines are sampled densely
but are **not guaranteed** to be edges of the Revit surface.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Terrain | `T` | Terrain | Item | | MoleHill Terrain, or an ordinary mesh. Required. |
| Maximum Points | `P` | Integer | Item | 20000 | Maximum Toposolid elevation points, from 3 to 50,000. The default is Revit's 20,000 threshold. |
| Vertical Tolerance | `V` | Number | Item | 0 | Requested maximum vertical error in output units. 0 means 0.05 m. |
| Profile Tolerance | `PT` | Number | Item | 0 | Profile and plan validation tolerance in model units. 0 uses the document tolerance. |

**Vertical Tolerance** and **Profile Tolerance** are optional.

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Preparation | `T` | Preparation | Item | The validated package. Wire this into Write Toposolids. |
| Profiles | `P` | Curve | List | Horizontal outer and hole profiles for the base Toposolid. |
| Elevation Points | `E` | Point | List | Bounded, breakline-aware elevation points for the Toposolid top face. |
| Subdivision Profiles | `S` | Curve | Tree | Horizontal subdivision profiles, one region per branch. |
| Subdivision Names | `SN` | Text | List | Subdivision names in branch order. |
| Subdivision Keys | `SK` | Text | List | Stable subdivision keys in branch order. |
| Breaklines | `B` | Curve | List | The terrain's breaklines in output coordinates. |
| Terrain Key | `K` | Text | Item | Stable terrain key, used to find the same Toposolid again on the next write. |
| Geometry Fingerprint | `F` | Text | Item | A SHA-256 fingerprint of the profiles and elevation points. The same geometry gives the same fingerprint. |
| Revision 64 | `R64` | Text | Item | The terrain's revision, as text. |
| Unit System | `U` | Text | Item | Model units kept by the prepared geometry. |
| Meters Per Unit | `MPU` | Number | Item | Metres represented by one prepared geometry unit. |
| Maximum Error | `ME` | Number | Item | Largest measured error between the reduced points and the terrain's vertices, in model units. |
| Report | `I` | Text | List | A summary, warnings and the terrain's own diagnostics. |
| Subdivision Fingerprints | `SF` | Text | List | Fingerprints in subdivision order. |

## Messages

Every failure below is raised as an **Error** and also appears in **Report**. Nothing is produced until
it is fixed.

| Message | What it means and what to do |
|---------|------------------------------|
| Input is not a MoleHill Terrain or mesh. | Wire a Terrain or mesh. |
| Terrain mesh is empty or invalid. | Check the mesh. |
| Terrain unit metadata is missing. Set Rhino document units or reconstruct the terrain with explicit unit metadata. | Set the Rhino document units, or use [Construct Terrain](construct-terrain.md). |
| Maximum Points must be between 3 and Revit's documented 50,000 upper threshold. | Change **Maximum Points**. |
| Terrain contains a vertical or near-vertical face and cannot be represented as one Toposolid top face. | A wall or steep batter is in the mesh. Revit's Toposolid needs a heightfield. Remove walls before preparing. |
| Terrain is not a single-valued heightfield near XY (x, y); … | The mesh folds over itself in plan at that point. |
| Terrain has no closed naked boundary from which to create a Toposolid profile. | The mesh has no outer edge to draw a profile from. |
| Terrain contains an open or degenerate naked boundary. | The border is broken. Repair the mesh. |
| Profiles contain multiple disjoint outer domains. Partition them into one terrain branch per independent Toposolid. | The terrain has separate islands. Use [Partition Terrain](partition-terrain.md) first. |
| Profiles contain nested islands deeper than one outer boundary plus holes; split them into independent Toposolids. | Too many nested levels. Split the terrain. |
| Subdivision '*name*' is invalid: *reason* | A zone outline cannot be used as a subdivision (open, self-crossing, not horizontal). |

**Warning**: when the point budget is reached before the tolerance is met, the report line containing
*budget was reached* is also raised as a warning. The terrain is then reduced as far as the budget
allows, and **Maximum Error** tells you how far it is.

## Tips

- Raise **Vertical Tolerance** or lower the budget for a lighter Revit model. Lower the tolerance and
  raise the budget for a closer match.
- The fingerprint is what [Write Toposolids](write-toposolids.md) compares to decide whether
  to touch an element again. Re-running with the same terrain and settings leaves Revit alone.

## See also

- [Write Toposolids](write-toposolids.md)
- [Inspect Toposolids](inspect-toposolids.md)
- [Partition Terrain](partition-terrain.md)
