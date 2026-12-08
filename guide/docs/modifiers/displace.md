# Displace

Raises and lowers the incoming ground by procedural noise or by a greyscale image laid out on the ground.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add Modifier ‣ Displace

![Displace card in Noise mode with Height 0.5 m, Noise Size 10 m, 4 octaves, Roughness 0.5, Seed 1 and Feather 2 m, with the Results rows open.](../images/modifiers/displace-card-noise.webp){ .screenshot }

## Usage

**Noise**

1. Add **Displace**. **Source** is **Noise**.
2. Set **Height** (the full range of the offset) and **Noise Size** (the width of the coarsest bump).
3. Change **Seed** for a different pattern. The same seed always gives the same ground.

**Image**

1. Set **Source** to **Image** and pick a greyscale file with **Image**.
2. Set **Image Width** and **Image Height**, the size of the whole image on the ground, or draw a rectangle in plan and assign it to **Mapping**.
3. White raises, black lowers. **Neutral** sets the grey that leaves the ground alone.

The edit holds the heights of breaklines, wall rails, graded edges, walls and **Protect** curves, and fades in from them over **Feather**. The terrain's outer edge keeps its height while **Hold Border** is on.

![A graded hillside, then the same with Noise displacement (Height 2 m, for visibility) inside a boundary on the left half, the pad edge held by a Protect curve.](../images/modifiers/displace-before-after.webp){ .screenshot }

## Properties

Source
:   **Noise** raises and lowers the ground in random bumps from a seed, the same on every machine. **Image** raises and lowers it by a greyscale image laid on the ground at a real-world size: white up, black down. Default **Noise**.

Boundaries
:   Closed curves that limit the edit to the terrain inside them. Nothing outside moves; inside, the offset rises from zero at the drawn line to full strength at the **Feather** distance. Leave empty to displace the whole terrain.

Height
:   The full range of the offset, in model units; default 0.5 m. Noise: from the lowest dip to the highest bump, so no point moves more than half of it; most bumps are smaller. Image: the difference between black and white. A negative Height turns the pattern upside down. At 0 the card does nothing (*Set a Height to displace by.*).

Protect
:   Curves that keep their height while the ground around them moves. Breaklines, wall rails, graded edges and walls from the cards below are always kept; add any other line that must stay put.

Feather
:   How far the offset takes to fade in, from a boundary inward and from every held line (breaklines, walls, **Protect** curves, the border) outward. Model units; default 2 m. `0` starts at full strength right beside them.

Hold Border
:   Keep the terrain's outer edge at its height, so it still meets whatever lies beyond it. Untick to displace right out to the edge. Default on.

### Noise settings

These rows show when **Source** is **Noise**.

Noise Size
:   The plan width of one bump of the coarsest layer of noise. Each further octave adds bumps half the size. Default 10 m. Must be above 0 (*Set a Noise Size.*).

Octaves
:   How many layers of ever finer bumps to add. 1 is smooth rolling ground; more adds detail, which the terrain can only show where its edges are short enough. Default 4.

Roughness
:   How strong each finer octave is next to the one before: low keeps the ground smooth, 1 makes the fine bumps as tall as the coarse ones. Range 0 to 1, default 0.5.

Seed
:   Picks a different random pattern. The same seed always gives the same ground. Default 1.

### Image settings

These rows show when **Source** is **Image**.

Image
:   A greyscale image file (PNG, JPEG, BMP, GIF or TIFF), read as brightness. The document keeps only its path: save over the image and the terrain rebuilds; move or delete it and the card stops until you point it at the file again.

Neutral
:   The brightness that leaves the ground where it is: 0.5 is mid grey (white raises, black lowers), 0 makes black neutral so the image only raises. Range 0 to 1, default 0.5.

Show Image Guides
:   Draw the image tiles over the terrain, with the origin and the image's top edge, while this card is on. Drawn only, never baked. Default on.

### Placement

The section is titled **Image Placement** in Image mode. Its summary shows the image size (`20 × 20`) or *From rectangle*.

Mapping
:   *(Image mode.)* Optional: one rectangle drawn in plan that places the image. Its start point is the image's bottom-left corner, and the image's bottom edge runs from there counter-clockwise around the rectangle, so the drawing direction never flips the image; start at another corner to turn it. Its sides are the image's width and height. While set it replaces **Origin**, **Image Width**, **Image Height** and **Rotation**, and moving, turning or scaling it in Rhino moves the image.

Image Width
:   *(Image mode, no Mapping.)* How wide the whole image is on the ground, along its own X axis. Model units; default 20 m.

Image Height
:   *(Image mode, no Mapping.)* How tall the whole image is on the ground, along its own Y axis (toward the image's top). Default 20 m.

Rotation
:   *(Hidden while a Mapping rectangle is set.)* Turns the pattern counter-clockwise about its origin. A true angle in degrees, -360 to 360, default 0. In Noise mode it turns the noise too; the noise has no direction, so this only gives a different-looking patch at the same settings.

Origin
:   *(Hidden while a Mapping rectangle is set.)* The pattern's origin in plan: the image's lower-left corner, and the point the pattern turns about. In Noise mode, moving it slides the noise, giving a different-looking patch at the same settings. Pick it in the viewport, or type coordinates at the prompt. Clearing returns it to world 0,0.

### Outside Image

*(Image mode.)* The summary names the current choice.

Outside Image
:   What the terrain does beyond the image. Default **Repeat**.

    - **Repeat**: copies the image edge to edge in every direction.
    - **Extend**: lays the image once and carries its edge pixels outward.
    - **No Effect**: lays the image once and leaves the surrounding terrain alone. Draw a boundary with a **Feather** to soften its edge.

## Results

After a build the card shows rows measured from the last run.

Mapping
:   *(Image placed by a rectangle.)* The rectangle's size, turn and bottom-left corner as read from the curve.

Sampling
:   The median edge length where the displacement reaches, and the finest detail that resolves (about two edges). For noise it also names the finest octave; for an image, the pixel size.

Offset
:   The lowest and highest height change of this run, and how many vertices moved. *nothing moved* means no vertex is inside the boundaries, or every one inside is held.

Held
:   How many vertices inside the region kept their height: on a breakline, wall, graded edge, Protect curve, the border or a boundary line.

A warning appears when the mesh is too coarse to show the pattern: the median edge is longer than half the **Noise Size**, or longer than a sixteenth of the image's shorter side. It names a [Remesh](remesh.md) to add below this card, with an Edge Length.

## Tips and limitations

- Displace only moves existing vertices. Put a Remesh below it at half the Noise Size or finer.
- For an image, if the suggested Remesh would need more than about two million faces, the warning advises a larger image size on the ground or a smaller image instead.
- Displace stacks and survives a Remesh or Retopo below it.
- A boundary with **Feather** `0` leaves a visible step at the drawn line.

## See also

- [Remesh](remesh.md)
- [Sculpt](sculpt.md)
- [Smooth](smooth.md)
