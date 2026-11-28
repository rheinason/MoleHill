# Grade Pad

Grades the terrain inside closed boundary curves to a flat or angled pad, with batters out to daylight, and reports cut and fill.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Grading ‣ Grade Pad

    Nickname
    :   `GradePad`

    Panel
    :   Modifiers ‣ Add ‣ Grade Pad. See [Grade Pad](../modifiers/grade-pad.md).

    Command
    :   `mhBalancePad` balances cut and fill; the component for that is [Balance Grade Pad](balance-grade-pad.md).

<!-- shot: grasshopper/grade-pad-canvas | Grade Pad with a TIN Surface mesh, one closed 3D boundary curve, Slope Angle slider 33 and Fill Slope 26; Cut/Fill/Net volumes in Panels; graded pad in the viewport -->

## Usage

1. Wire the existing **Mesh**, or a **Terrain**.
2. Wire closed **Boundaries**, one per pad. A flat curve makes a flat pad at that height. A 3D curve
   defines an angled pad: a plane is fitted to the curve's points.
3. Set **Slope Angle** (the cut batter, where terrain is above the pad) and **Fill Slope** (where terrain is below).
4. Read the graded **Mesh** and the volumes.

Per-pad settings (**Slope Angle**, **Max Distance**, **Corner Segments**, **Fill Slope**) are lists:
item *n* applies to boundary *n*, and a shorter list repeats its last value.

All slopes here are in **degrees**.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Existing terrain mesh. Optional when a Terrain is supplied. |
| Boundaries | `B` | Curve | List | | Closed curves defining pad areas. Required. |
| Slope Angle | `S` | Number | List | 33 when empty | Cut slope angle in degrees per boundary (terrain above the pad). |
| Max Distance | `D` | Number | List | 0 | Maximum horizontal transition distance per boundary. 0 = automatic. |
| Lock Curves | `L` | Curve | List | | Curves whose edges are kept as edges in the remesh. If empty and a Terrain is wired, its breaklines are used. |
| Corner Segments | `CS` | Integer | List | 0 | Arc vertices per convex corner. 0 gives a sharp ridge (hip), 1 or more a rounded fan. |
| Fill Slope | `Sf` | Number | List | 0 | Fill slope angle in degrees per boundary (terrain below the pad). 0 = same as the cut slope. |
| Terrain | `T` | Terrain | Item | | Optional typed Terrain input; constraints and metadata are carried to the **Terrain** output. |

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Mesh | `M` | Mesh | Item | Modified terrain mesh. |
| Cut Volume | `Cv` | Number | Item | Total excavation volume, in cubic model units. |
| Fill Volume | `Fv` | Number | Item | Total embankment volume. |
| Net Volume | `Nv` | Number | Item | Cut minus fill. Positive means net cut. |
| Terrain | `T` | Terrain | Item | Graded Terrain, when a Terrain was supplied. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Input mesh has no faces. | Warning | The mesh is empty. |
| Boundary curve is not closed. Skipping. | Warning | Close the curve. |
| Could not tessellate boundary curve. Skipping. | Warning | The curve could not be turned into a polyline. |
| Boundary curve must have at least 3 vertices to define a pad plane. | Warning | The curve is too small. |
| Boundary curve does not define a stable planar pad. | Warning | The fitted plane is almost vertical. Make the curve more horizontal. |
| No valid boundary curves. | Error | Every boundary was skipped. |
| Grading failed. (or the grader's own message) | Error | Grading could not complete. |
| any grader note | Warning | Grading finished, with a note you should read. |

## Tips

- The component uses the same grading code as the card, but the card's **Slope** rows are in your slope
  unit and the card labels its main slope **Fill Slope**. Here the main slope input **Slope Angle** is the *cut*
  slope, and **Fill Slope** overrides below the pad. Set both if you want to be sure.
<!-- verify: GH Slope Angle is the cut slope and the panel's SlopeAngle is the fill/main slope (docs/gh-modifier-parity-matrix.md); the manual should confirm both behave as described -->
- To balance cut and fill automatically, use [Balance Grade Pad](balance-grade-pad.md).
- A Terrain's breaklines are used as Lock Curves when you wire none, so they stay as edges.

## See also

- [Grade Pad card](../modifiers/grade-pad.md)
- [Balance Grade Pad](balance-grade-pad.md)
- [Grade Path](grade-path.md)
