# Grade Path

Grades the terrain along path curves to a road or path of a given width, with batters out to daylight. The curve's Z is the finished road height.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Grading ‣ Grade Path

    Nickname
    :   `GradePath`

    Panel
    :   Modifiers ‣ Add ‣ Grade Path. See [Grade Path](../modifiers/grade-path.md).

![Grade Path with a centreline, Width 4 and Slope Angle 33, its cut and fill volumes in Panels, above the graded path.](../images/grasshopper/grade-path-canvas.webp){ .screenshot }

## Usage

1. Wire the **Mesh** (or a **Terrain**) and the **Paths**: 3D curves whose Z is the road's elevation profile.
2. Set **Width**, the total finished width centred on each path.
3. Set **Slope Angle** (cut batter) and optionally **Fill Slope**.

Per-path settings are lists: item *n* applies to path *n*, and a shorter list repeats its last value.
All slopes are in **degrees**.

### Variable width

Wire plan curves into **Width Edges** to let the width follow them. Each edge is matched to one side
of a centerline, its Z is ignored, and where no edge covers the path the constant **Width** is used.
There is no on/off switch: an empty input is the constant-width case. **Max Edge Distance** limits how
far an edge may be from the centerline to match; 0 means four times the fallback **Width**.

A clean match is reported as a remark. Unmatched, ambiguous or partly matched edges raise warnings.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Existing terrain mesh. Optional when a Terrain is supplied. |
| Paths | `P` | Curve | List | | Path curves. Z is the road elevation profile. Required. |
| Width | `W` | Number | List | | Road width per path, total, centred on the path. The last value repeats. Required. |
| Slope Angle | `S` | Number | List | 33 when empty | Cut slope angle in degrees per path (terrain above the road). |
| Max Distance | `D` | Number | List | 0 | Maximum horizontal transition distance per path. 0 = automatic. |
| Fill Slope | `Sf` | Number | List | 0 | Fill slope angle in degrees per path (terrain below the road). 0 = same as the cut slope. |
| Width Edges | `E` | Curve | List | | Optional plan curves matched uniquely to the sides of a centerline. Z is ignored. |
| Max Edge Distance | `Ed` | Number | Item | 0 | Maximum edge matching distance. 0 = four times the fallback Width. Optional. |
| Terrain | `T` | Terrain | Item | | Optional typed Terrain input; metadata is carried to the **Terrain** output. |

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Mesh | `M` | Mesh | Item | Modified terrain mesh. |
| Cut Volume | `Cv` | Number | Item | Total excavation volume. |
| Fill Volume | `Fv` | Number | Item | Total embankment volume. |
| Net Volume | `Nv` | Number | Item | Cut minus fill. Positive means net cut. |
| Terrain | `T` | Terrain | Item | Graded Terrain, when a Terrain was supplied. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Width is required. | Error | Wire **Width**. |
| Input mesh has no faces. | Warning | The mesh is empty. |
| Could not tessellate path curve *n*. Skipping. | Warning | That path is left out. |
| Path *n* must have at least 2 points. Skipping. | Warning | The path is too short. |
| Path *n* width must be positive. Skipping. | Warning | Fix the width. |
| Could not tessellate width edge *n*. Skipping. | Warning | That edge is left out. |
| No valid path curves. | Error | Every path was skipped. |
| Messages about width edges (matched, unmatched, ambiguous, partial) | Remark or warning | Reports how each **Width Edges** curve was used. |
| Path grading failed. (or the grader's own message) | Error | Grading did not complete. |
| any grader note | Warning | Grading finished, with a note you should read. |

## Tips

- A path stops grading where a breakline, wall or pad edge enters its road, and the rest of it grades.
- Drape a path onto the terrain first with `mhDrapeCurve` if its Z is not yet set; see [Commands](../commands/index.md).

## See also

- [Grade Path card](../modifiers/grade-path.md)
- [Grade Line](grade-line.md)
- [Grade Pad](grade-pad.md)
