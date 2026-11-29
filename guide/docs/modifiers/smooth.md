# Smooth

Evens out terrain heights without moving anything in plan, or rounds the creases where slopes meet, the way a road's vertical curve does.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add Modifier ‣ Smooth

    Grasshopper
    :   Mesh Smooth

![Smooth card in Round Creases mode with Rounding Length 2 m, Crease Angle 10 degrees and one Protect curve.](../images/modifiers/smooth-card-round.webp){ .screenshot }

## Usage

**Smooth heights**

1. Add **Smooth** and leave **Mode** on **Smooth**.
2. Set **Strength** and **Iterations**. Scrub the sliders to see the result live.
3. Assign **Protect** curves for anything that must keep its height, and set **Height Protection**.
4. Assign **Boundaries** to limit the edit to part of the terrain.

**Round creases**

1. Switch **Mode** to **Round Creases**.
2. Set **Rounding Length**: the plan width of the rounding, half either side of the crease.
3. Lower **Crease Angle** if gentle breaks are not being rounded.

Round Creases leaves ground alone except across its creases (batter crests, toes and slope breaks): crests drop, toes rise, and the plan never moves.

![A pad with 1:3 batters and a section across it, then the same after Round Creases: the sharp crest and toe in the section are rounded.](../images/modifiers/smooth-before-after.webp){ .screenshot }

## Properties

Mode
:   **Smooth** evens out heights everywhere it reaches. **Round Creases** rounds only across creases with a curve of the **Rounding Length**. Default **Smooth**.

Boundaries
:   Closed curves that limit the edit to the terrain inside them. Leave empty to edit the whole terrain. Rounding fades out over half the **Rounding Length** approaching a boundary.

Strength
:   *(Smooth mode.)* How strongly each pass moves vertex heights. Range 0 to 1, default 0.2.

Iterations
:   *(Smooth mode.)* How many smoothing passes to run. The slider covers 0 to 12; type a larger value for more. Default 1.

Rounding Length
:   *(Round Creases.)* The plan width of the rounding across each crease, half on either side: the length of a road's vertical curve. A crease whose grade changes by g drops or rises by g times length divided by 8 on the crease itself. Creases shorter than this length are left as surface detail. Triangles too coarse to carry the curve are split first, so no Remesh is needed. Model units; default 2 m; at least 0. At 0 the card does nothing (*Set a Rounding Length to round creases.*).

Crease Angle
:   *(Round Creases.)* Edges where the terrain folds at least this many degrees are creases and get rounded. Keep it low: a 1:3 batter meets level ground at only 18 degrees. A true angle in degrees, 0.1 to 179, default 10. Raise it to leave gentle slope breaks alone.

Protect
:   Curves that protect their height from the edit while the terrain around them changes. In Smooth mode, how firmly is set by **Height Protection**. In Round Creases, creases along them stay sharp and rounding fades out approaching them: protect a kerb, a road edge or a pad edge that must stay crisp.

Height Protection
:   *(Smooth mode.)* How firmly protected curves hold their height: 1 keeps them exactly as they are, 0 smooths them like any other vertex. Range 0 to 1, default 1.

## Results

The collapsed summary reads `1 iterations · Strength 0.2 · 0 protect curves` in Smooth mode, and `Round Creases · Rounding Length 2 · Crease Angle 10 deg · 0 protect curves` in Round Creases mode. In Smooth mode the card shows a mesh quality warning when the terrain is too coarse to smooth well; add a [Remesh](remesh.md) below it.

## Tips and limitations

- Smooth mode only moves existing vertices, so a coarse mesh smooths coarsely. Round Creases splits its own band, so it needs no Remesh.
- Smoothing lowers crests and raises hollows, so it changes cut and fill volumes.
- Protect kerbs and pad edges before smoothing the ground around them.

## See also

- [Remesh](remesh.md)
- [Sculpt](sculpt.md), [Displace](displace.md)
- [Grade Pad](grade-pad.md), which creates the batters Round Creases rounds
