# Orient

Tilts each source object so its base lies on the terrain beneath it, and rests it there.

!!! reference "Reference"
    Panel
    :   Objects ‣ Add Object ‣ Orient

<!-- shot: objects/orient-card | Orient card expanded with one building-footprint block assigned on a sloping terrain, default values, Base section closed -->

Use Orient for objects that should follow the ground: a paving slab, a decking platform, a ramp, a
container sitting on a slope. For things that stay upright use [Plant](plant.md).

## Usage

1. Choose **Add Object ‣ Orient** on the **Objects** tab.
2. In **Sources**, pick the objects or layers.
3. Each object is flattened onto the terrain: MoleHill takes its footprint (the four corners of its
   base), finds where those corners meet the terrain, fits a plane through the hits and lays the
   object on that plane.
4. Adjust **Heading**, **Scale** and **Offset** as needed.

The fit is the best-fit plane, not a guarantee of no collision. On a rough surface a corner of the
object can still end up slightly above or below the ground.

## Properties

Orient has the same rows as [Plant](plant.md#properties): **Sources**, **Heading**, **Scale**,
**Offset**, the closed **Variation** section (**Rotate Min**, **Rotate Max**, **Scale Min**,
**Scale Max**, **Seed**), the release buttons and the **Base** section.

Offset
:   Lifts the object along the fitted terrain normal, not along World Z. On a slope the object moves
    away from the surface, perpendicular to it. Model length, default 0.

Heading
:   Rotation in the plane of the fit. The plan bearing of the heading is preserved: the heading is
    lifted into the tilted plane rather than projected onto it.

## Results

Placement
:   "N placed · M skipped". An object is skipped when its footprint misses the terrain or the fit is
    unstable. Skipped objects keep their current pose. **Show Issues** appears when there are any.

## Tips and limitations

- Orient fits the object from its footprint. If the footprint is wrong, correct the base with
  **Change Base** in the **Base** section. See [Plant](plant.md#the-base).
- When a fit is unstable the object stays as it was.
- Orient moves objects live. After **Release Selected** or **Release All** they stay where they
  are and no longer follow the terrain.

## See also

- [Plant](plant.md)
- [Objects](index.md)
