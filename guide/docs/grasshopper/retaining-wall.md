# Retaining Wall

Pairs wall curves into toe and top rails, builds solid wall bodies, and inserts the rails into the terrain as breaklines. Optionally grades the ground away from them.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Grading ‣ Retaining Wall

    Nickname
    :   `RetainWall`

    Panel
    :   Modifiers ‣ Add ‣ Retaining Wall. See [Retaining Wall](../modifiers/retaining-wall.md).

![Retaining Wall with toe and top curves and Max Wall Width 1, above the wall it inserted. The Report panel shows the warning for a deliberately unmatched curve.](../images/grasshopper/retaining-wall-canvas.webp){ .screenshot }

## Usage

1. Wire the **Mesh** (or a **Terrain**) and the **Wall Curves**: an unordered set of open or closed 3D
   curves. MoleHill pairs them itself, matching each curve with its partner within **Max Wall Width**.
2. Set **Max Wall Width**, the largest expected distance between a wall's two rails.
3. Read **Wall Breps** and the terrain **Mesh**. **Pairs** draws a line between each matched pair so you can check the pairing, and **Report** lists what was accepted or skipped.

By default the rails are inserted into the terrain as hard breaklines and the ground is otherwise left alone: **Grade Terrain** off.
The rail heights you drew are always authoritative.

### Grade Terrain

Turn **Grade Terrain** on to also batter the terrain away from each rail out to daylight. Then:

- **Fill Slope** applies below a rail, **Cut Slope** above it (0 = same as fill).
- **Toe Slope** and **Top Slope** override the slope on the toe side and top side of the wall (0 = inherit).
- **Max Distance** limits the reach (0 = unlimited).

These slope inputs are in **degrees** and take their first value only. They are appended after **Terrain**
so that older saved graphs keep their port order.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Terrain mesh (triangles only). Optional when a Terrain is supplied. |
| Wall Curves | `C` | Curve | List | | Unordered open or closed 3D curves defining retaining walls. Required. |
| Max Wall Width | `W` | Number | Item | 1 m | Maximum expected spacing between paired rails, in model units. When empty, 1 metre in the document's units. |
| Terrain | `T` | Terrain | Item | | Optional typed Terrain input; the rails are added to its breaklines on the **Terrain** output. |
| Grade Terrain | `G` | Boolean | Item | false | False: insert the rails as breaklines only. True: also batter the terrain out to daylight. |
| Fill Slope | `S` | Number | Item | 33 | Fill slope in degrees for the graded mode (terrain below a rail). |
| Cut Slope | `Sc` | Number | Item | 0 | Cut slope in degrees (terrain above a rail). 0 = same as fill. |
| Toe Slope | `St` | Number | Item | 0 | Toe-side slope override in degrees. 0 = inherit. |
| Top Slope | `Sp` | Number | Item | 0 | Top-side slope override in degrees. 0 = inherit. |
| Max Distance | `D` | Number | Item | 0 | Maximum grading reach away from a rail. 0 = unlimited. |

Grade Terrain and the five inputs after it are optional.

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Mesh | `M` | Mesh | Item | Terrain mesh with the accepted wall rails inserted as hard breaklines. |
| Wall Breps | `W` | Brep | List | Solid retaining wall Breps. |
| Pairs | `P` | Line | List | Preview lines connecting matched pairs. |
| Report | `R` | Text | List | Information, warning and error entries, each starting `[Info]`, `[Warning]` or `[Error]`. |
| Terrain | `T` | Terrain | Item | Terrain-aware wall output, when a Terrain was supplied. |

## Messages

Every report entry is also raised as a component message at the same level.

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| No wall curves provided. | Warning | Wire **Wall Curves**. The mesh passes through. |
| Max wall width must be > 0. | Error | Fix **Max Wall Width**. |
| Curve *n*: tessellation failed; skipped. | Warning | That curve is left out. |
| Curve *n*: too short after cleanup for … wall input; skipped. | Warning | The curve is too short to use. |
| Curve *n* crosses itself in plan near the marker. Split or redraw it … | Warning | Redraw so the rail does not cross itself. |
| Curve *n* has no matching wall rail. Include its partner curve, move it within Max Wall Width, or remove this curve from Wall Curves if it is not part of a wall. | Warning | No partner found. |
| Pair (*a*, *b*) skipped: rail spacing exceeds max wall width; … | Warning | Increase **Max Wall Width** or move the rails closer. |
| Pair (*a*, *b*) skipped: minimum rail spacing … is below … (a tenth of the max wall width). | Warning | The rails are too close to build a wall. |
| Pair (*a*, *b*) skipped: another candidate … is within the ambiguity margin … | Warning | The pairing is ambiguous. Separate the candidate curves. |
| Curves … do not overlap from end to end near the marker. Trim, extend, or split the rails so both start and finish together. | Warning | Make the paired rails run the same length. |
| Pair (*a*, *b*) skipped: maximum wall height … is below … | Warning | The wall is too low to build. |
| Pair (*a*, *b*): solid wall Brep generation failed; breaklines will still be inserted. | Warning | No solid for this wall, but the terrain still gets its rails. |
| Wall pairs … overlap in plan and elevation / cross in plan … | Warning | Two walls collide. Fix the drawing. |
| Remesh warnings, or "Retaining wall breakline remesh failed. Output mesh equals input mesh." | Warning | The rails could not be inserted. |
| Retaining wall grading failed; the wall breaklines were kept. | Warning | Grade Terrain failed, the rails remain. |

## Tips

- Draw the two rails of a wall in the same direction, starting and finishing together.
- For several walls, wire all curves into one component. It pairs them for you.
- A wall may be a kerb or a freestanding wall. The panel's **Wall Height** option for freestanding
  walls has no component input; the heights you draw are the heights.
<!-- verify: whether the GH component can build the panel's Wall Height freestanding mode; no input for it exists in the component -->

## See also

- [Retaining Wall card](../modifiers/retaining-wall.md)
- [Grade Pad](grade-pad.md)
