# mhDrapeCurveSection

Drapes only a picked stretch of a curve onto the ground and ties both ends back into the rest of the curve. Use it to tie a new line into existing ground.

!!! reference "Reference"
    Command
    :   `mhDrapeCurveSection`

    Rhino toolbar button
    :   None of its own. It is the right-click macro of the **Drape Curve** button (Geometry tab).

    Related panel
    :   Curves that feed [Grade Path](../modifiers/grade-path.md)

## Usage

1. At **Select curve to drape a section of**, pick the curve.
2. At **Pick where the section starts**, click a point on the curve.
3. At **Pick where the section ends**, click a second point on the curve. The two must be different, otherwise the command reports `Pick two different points on the curve.`
4. At **Select meshes or surfaces to drape onto**, choose the targets, or the `ActiveMoleHillTerrain` option.
5. The options prompt reads **Drape section options. Press Enter to accept**. The result is previewed. Change options, then press ++enter++.

## Options

Spacing
:   Distance between the stations where the surface is read. Model units. The default is 1/50 of the section length, never less than ten times the document tolerance.

Transition
:   Length over which each end blends from the original height into the draped height, so the section does not step. Model units. Default 5 metres, converted to model units. 0 gives a step.

Falloff
:   `Linear` or `Smooth`. Default `Smooth`. The shape of the transition.

Hit
:   `Top` or `Lowest`. Default `Top`.

Miss
:   `KeepZ` or `Bridge`. Default `KeepZ`. What to do at a station with no surface under it.

Output
:   `Copy` or `Replace`. Default `Replace`.

## Results

The section is draped and the rest of the curve keeps its own height, blended in over the transition. The command line reports `Section draped:` followed by the same station summary [mhDrapeCurve](mhdrapecurve.md) gives. If the section cannot be draped, the prompt names the reason and the preview disappears until you change an option.

## Tips and limitations

- If the pick prompt shows an error rather than **Drape section options**, nothing under the section is hit. Move the targets or change **Miss**.

## See also

- [mhDrapeCurve](mhdrapecurve.md)
- [mhSlopeCurveSection](mhslopecurvesection.md)
