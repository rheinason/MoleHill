# Grade Line

Grades the terrain away from a design line, with no width of its own. A crest, a toe or a swale invert needs no invented road width.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Grading ‣ Grade Line

    Nickname
    :   `GradeLine`

    Panel
    :   Modifiers ‣ Add ‣ Grade Line. See [Grade Line](../modifiers/grade-line.md).

![Grade Line with a 3D design line, Fill Slope 26 and Cut Slope 33, above the graded terrain with batters on both sides of the line.](../images/grasshopper/grade-line-canvas.webp){ .screenshot }

## Usage

1. Wire the **Mesh** (or a **Terrain**) and the **Lines**: 3D curves whose Z is the finished height.
2. Set **Fill Slope** (terrain below the line) and **Cut Slope** (terrain above it; 0 means the same as fill).
3. For an asymmetric section, set any of the four side overrides. 0 on an override inherits the shared slope.

There is no per-side off switch. A line at a set height is a step in the ground, so both sides always
grade to some slope. Where the terrain already meets the line, nothing moves.

Slopes are in **degrees**. Per-line settings are lists, and the last value repeats.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Existing terrain mesh. Optional when a Terrain is supplied. |
| Lines | `L` | Curve | List | | Design lines. Z is the finished elevation along the line. Required. |
| Fill Slope | `S` | Number | List | 33 when empty | Fill slope angle in degrees per line (terrain below the line). |
| Cut Slope | `Sc` | Number | List | 0 | Cut slope angle in degrees per line (terrain above). 0 = same as fill slope. |
| Max Distance | `D` | Number | List | 0 | Maximum horizontal grading reach per line. 0 = unlimited. |
| Left Cut | `Lc` | Number | List | 0 | Left-side cut slope override in degrees. 0 = inherit. Optional. |
| Left Fill | `Lf` | Number | List | 0 | Left-side fill slope override in degrees. 0 = inherit. Optional. |
| Right Cut | `Rc` | Number | List | 0 | Right-side cut slope override in degrees. 0 = inherit. Optional. |
| Right Fill | `Rf` | Number | List | 0 | Right-side fill slope override in degrees. 0 = inherit. Optional. |
| Terrain | `T` | Terrain | Item | | Optional typed Terrain input; metadata is carried to the **Terrain** output. |

Left and right are as you face along the curve's direction.
<!-- verify: left/right orientation convention is "facing along the curve direction"; not confirmed in the component code -->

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
| Input mesh has no faces. | Warning | The mesh is empty. |
| Could not tessellate design line *n*. Skipping. | Warning | That line is left out. |
| No valid design lines. | Error | Every line was skipped. |
| Line grading failed. (or the grader's own message) | Error | Grading did not complete. |
| any grader note | Warning | Grading finished, with a note. |

## See also

- [Grade Line card](../modifiers/grade-line.md)
- [Grade Path](grade-path.md)
