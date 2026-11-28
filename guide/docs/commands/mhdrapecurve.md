# mhDrapeCurve

Lays curves onto the surface of meshes, surfaces or the active terrain, straight down along World Z.

!!! reference "Reference"
    Command
    :   `mhDrapeCurve`

    Rhino toolbar button
    :   **Drape Curve** (Geometry tab). Right-click runs [mhDrapeCurveSection](mhdrapecurvesection.md).

    Related panel
    :   Curves that feed [Grade Path](../modifiers/grade-path.md) or [Triangulate](../modifiers/triangulate.md)

## Usage

1. At **Select curves to drape**, select the curves and press ++enter++.
2. At **Select meshes or surfaces to drape onto**, select any number of meshes, surfaces or polysurfaces and press ++enter++. Or choose the `ActiveMoleHillTerrain` option to use the selected terrain's finished mesh. The curves you are draping cannot be picked as targets.
3. At **Adjust drape options or press Enter to accept**, change the options and press ++enter++.

## Options

Loose
:   `No` or `Yes`. Default `No`. With `Yes` the prompt reads **Loose drape: only the curve's own edit points move. Press Enter to accept**. Only the curve's existing edit points are moved to the surface; no extra points are added. This keeps a smooth curve light, but it only follows the ground at its edit points.

Spacing
:   Shown when **Loose** is `No`. The distance between the stations where the surface height is read. Model units. The default is 1% of the longest selected curve, but never less than ten times the document tolerance.

Hit
:   `Top` or `Lowest`. Default `Top`. Which surface to use where the ground has several layers above each other.

Miss
:   What to do at a station that has no surface under it. Default `Split`. Choices:
    - `Split` breaks the curve there, leaving separate pieces.
    - `Bridge` joins across the gap in a straight line.
    - `KeepZ` keeps the curve's own height at that station.

    With **Loose** `Yes` only `KeepZ` and `Bridge` are offered, because an edit point cannot be left out.

Output
:   `Copy` or `Replace`. Default `Copy` here (unlike the section command, which replaces).

## Results

Each curve is reported on its own line, for example `<curve>: 1 piece, every one of 240 stations on a surface.` or `...; 12 of 240 stations off the surface (3 bridged).` A curve that fails to drape is reported and left unchanged. The others still come out. The command line ends with `N of M curves draped; the rest are unchanged.` when some failed.

## Tips and limitations

- The terrain must have a current build for `ActiveMoleHillTerrain`: rebuild it first if the command says so.
- Draping reads heights straight down. A vertical wall on the surface is read as a step at one station.
- Draped curves are polylines, so a very long curve with small **Spacing** can be heavy.

## See also

- [mhDrapeCurveSection](mhdrapecurvesection.md)
- [mhSlopeCurve](mhslopecurve.md)
- [Grade Path](../modifiers/grade-path.md)
