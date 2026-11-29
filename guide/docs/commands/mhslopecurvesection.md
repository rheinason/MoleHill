# mhSlopeCurveSection

Re-grades a picked stretch of a curve: set a grade, interpolate between the current end heights, or blend the stretch down to the terrain. The result is previewed live.

!!! reference "Reference"
    Command
    :   `mhSlopeCurveSection`

    Rhino toolbar button
    :   None of its own. It is the right-click macro of the **Slope Curve** button (Geometry tab).

    Related panel
    :   Curves you assign to [Grade Path](../modifiers/grade-path.md)

![A curve with the graded section previewed in the viewport and the command line showing the section edit prompt with grade 5% and end heights.](../images/commands/slope-curve-section.webp){ .screenshot }

## Usage

1. At **Select curve section to edit**, pick the curve.
2. At **Pick first point on curve**, click where the section starts.
3. At **Pick second point on curve (the grade runs towards it)**, click where it ends.
4. The options prompt reads `Section edit mode <Mode> — grade <value>, ends <z1> to <z2>. Press Enter to accept`, and keeps updating with what the current settings produce. Change the options and watch the preview, then press ++enter++.

The section is the stretch between the two picks. Clicking outside the section does nothing; only options and ++enter++ are accepted.

## Options

Each mode shows only the options it uses.

Mode
:   `Grade`, `BetweenCurrentElevations` or `BlendToTerrain`. Default `Grade`, then the last mode you used.

    - `Grade` gives the section the slope you set.
    - `BetweenCurrentElevations` interpolates a straight grade between the section's present end heights.
    - `BlendToTerrain` moves the section toward the height of the active terrain's finished mesh, by the **Blend** percentage. It needs an active terrain with a current build; otherwise the prompt names the problem, for example `Select an active MoleHill terrain before blending to terrain.`

Slope
:   `Grade` mode only. The grade, read in the unit shown. Opens at the slope the picked section already has, so pressing ++enter++ straight away changes nothing.

Units
:   `Grade` mode only. `Percent`, `Promille`, `Ratio1toN` or `Degrees`. Shared with the panel. See [Units and slopes](../concepts/units-and-slopes.md).

Anchor
:   `Grade` mode only. `Start`, `End` or `Middle`. Which part of the section keeps its height while the rest moves. Default `Start`.

Blend
:   `BlendToTerrain` mode only. 0 to 100 percent. Default 100.

Transition
:   `Grade` and `BlendToTerrain`. A length in model units over which the moved end eases back into the rest of the curve instead of stepping. Default 5 metres, converted to model units. 0 gives a step.

Falloff
:   `Grade` and `BlendToTerrain`. `Linear` or `Smooth`. Default `Smooth`. The shape of the transition.

Output
:   `Copy` or `Replace`. Default `Replace`.

## Results

On Enter the curve is replaced, or a copy is added. The command line reports what the edit came out as, not what you asked for, because the anchor and transition move the ends: `Section graded at <slope> over <length> (<z1> to <z2>).` If the curve is too coarse to hold the grade, a second line gives the deviation and where it occurs. One Undo step (`Slope Curve Section`).

## Tips and limitations

- On a long section from [mhEditProfile](mheditprofile.md), `BlendToTerrain` uses that section's ground line and `Grade` works in true grades.
- Control points move to keep the curve editable. A curve with few points can sag between them; the deviation message tells you when to rebuild the curve with more points.

## See also

- [mhSlopeCurve](mhslopecurve.md)
- [mhSlopeControlPoints](mhslopecontrolpoints.md)
- [mhDrapeCurveSection](mhdrapecurvesection.md)
- [Grade Path](../modifiers/grade-path.md)
