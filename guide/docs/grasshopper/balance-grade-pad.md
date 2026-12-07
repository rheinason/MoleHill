# Balance Grade Pad

Searches a range of pad heights for the one where cut and fill balance to a target, and returns the graded terrain and the pad boundary it chose.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Grading ‣ Balance Grade Pad

    Nickname
    :   `BalancePad`

    Command
    :   `mhBalancePad` does the same in Rhino for the panel's pads.

![Balance Grade Pad searching between 90 and 110 for a net volume of 0, with the Status, Chosen Elevation and Net Volume outputs in Panels.](../images/grasshopper/balance-grade-pad-canvas.webp){ .screenshot }

## Usage

1. Wire the reference **Mesh** (or a **Terrain**) and **one** closed 3D **Boundary**.
2. Set **Minimum Elevation** and **Maximum Elevation**: the lowest and highest height the pad may have
   at the boundary's first vertex.
3. Set **Target Net Volume** (cut minus fill, 0 for a balanced site) and **Volume Tolerance**.
4. Read **Chosen Elevation**, the graded **Mesh** and **Chosen Boundary**.

The boundary keeps its shape and tilt. The whole curve moves up or down together. The component grades
at the two ends of the range, then narrows in on the target, up to **Iteration Cap** rounds.

**Status** tells you how it ended:

| Status | Meaning |
|--------|---------|
| Converged | The net volume is within tolerance. |
| NoBracket | The target is not between the volumes at the minimum and maximum. Widen the range. |
| IterationCap | The search ran out of rounds. Raise **Iteration Cap** or **Volume Tolerance**. |
| NonMonotone | Net volume did not rise or fall steadily with height across the elevations tried, so the bracket cannot be trusted. Reported even when a height met the tolerance. **Chosen Elevation** is still the best height tried; check it. |
| GradingFallback | Grading failed at one of the heights tried, or fell back to a less exact route. It takes precedence over every other status, and the message lists what each failing height reported. |

Any status other than Converged raises a warning, and the best result found is still returned.
**Diagnostics** and the four **Sample** lists give every height tried.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Fixed reference terrain mesh. Optional when a Terrain is supplied. |
| Boundary | `B` | Curve | Item | | One closed 3D pad boundary; its Z profile moves together. Required. |
| Minimum Elevation | `Min` | Number | Item | | Lowest permitted elevation at the first boundary vertex. Required. |
| Maximum Elevation | `Max` | Number | Item | | Highest permitted elevation at the first boundary vertex. Required. |
| Target Net Volume | `Nv` | Number | Item | 0 | Requested cut minus fill in cubic model units. |
| Volume Tolerance | `Tol` | Number | Item | 0.1 | Largest allowed difference between achieved and target net volume. |
| Cut Slope | `Sc` | Text | Item | `33deg` | Cut batter slope. Bare numbers are degrees. Also accepts `25%`, `150prom`, `14deg`, `1:3`. |
| Fill Slope | `Sf` | Text | Item | empty | Optional fill batter slope. Empty uses the cut slope. |
| Max Distance | `D` | Number | Item | 0 | Maximum horizontal grading reach in model units. 0 = automatic. |
| Iteration Cap | `I` | Integer | Item | 24 | Maximum bisection rounds after the two end samples. |
| Lock Curves | `L` | Curve | List | | Curves whose plan edges stay locked during every candidate grade. |
| Terrain | `T` | Terrain | Item | | Optional typed Terrain input; metadata is carried to the **Terrain** output. |

`1:3` is read vertical:horizontal.

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Mesh | `M` | Mesh | Item | Best completed graded mesh. |
| Chosen Boundary | `B` | Curve | Item | The input boundary translated to the chosen height, for recreating the pad in Rhino. |
| Chosen Elevation | `Z` | Number | Item | Elevation of the first chosen boundary vertex. |
| Cut Volume | `Cv` | Number | Item | Actual best excavation volume. |
| Fill Volume | `Fv` | Number | Item | Actual best embankment volume. |
| Net Volume | `Nv` | Number | Item | Actual best cut minus fill. |
| Status | `St` | Text | Item | Converged, NoBracket, IterationCap, NonMonotone or GradingFallback. |
| Diagnostics | `D` | Text | List | Search or grading diagnostics. |
| Sample Elevations | `Zs` | Number | List | Elevations measured, in solve order. |
| Sample Cut | `Cs` | Number | List | Measured excavation at each elevation. |
| Sample Fill | `Fs` | Number | List | Measured embankment at each elevation. |
| Sample Net | `Ns` | Number | List | Measured cut minus fill at each elevation. |
| Terrain | `T` | Terrain | Item | Balanced Terrain, when a Terrain was supplied. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Supply one closed pad boundary curve. | Error | **Boundary** is missing or open. |
| Minimum must be below maximum; tolerance and iteration cap must be nonnegative. | Error | Fix the range or the numbers. |
| Slope must be an angle or an explicit unit such as 33deg, 25%, or 1:3. | Error | The slope text could not be read, or is not between 0 and 90 degrees. |
| Could not tessellate the pad boundary. | Error | The curve could not be turned into a polyline. |
| *n* lock curve(s) could not be converted to polylines. Correct them before balancing. | Error | Fix the lock curves. |
| No completed grade was measured. (or a search diagnostic) | Error | Every candidate failed. |
| The search's diagnostic, or "Balance search ended with *status*." | Warning | Status is not Converged. |

## Tips

- This component is exploratory. It outputs a graded mesh and a boundary; it does not edit a panel pad.
  Recreate the pad from **Chosen Boundary**.
- For a balanced site, a target of 0 and a range that clearly spans the existing ground works well.

## See also

- [Grade Pad](grade-pad.md)
- [Commands](../commands/index.md)
