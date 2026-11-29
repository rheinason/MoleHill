# Plant

Rests each source object on the terrain by moving it up or down until its lowest point touches the ground, without tilting it.

!!! reference "Reference"
    Panel
    :   Objects ‣ Add Object ‣ Plant

![Plant card expanded with a bench block and a Furniture layer as Sources, default values and the Base section closed.](../images/objects/plant-card.webp){ .screenshot }

Use Plant for things that stand on the ground and must stay upright: a bench, a lamp post, a boulder,
a car. Use [Orient](orient.md) for things that must lie along the slope, such as a ramp or a
building pad.

## Usage

1. On the **Objects** tab choose **Add Object ‣ Plant**.
2. In **Sources**, click **Objects** to pick the objects to plant (press ++enter++ to accept), or
   **Layers** to watch layers.
3. The objects move onto the terrain straight away when Live update is on, or on the next rebuild.
4. Use **Heading**, **Scale** and **Offset** to adjust. These values replace the previous adjustment
   rather than adding to it, so setting **Heading** to 0 returns the object to the heading it had
   when it joined the card.

If the terrain changes, the objects follow. Each object's tilt is kept: Plant only translates it
vertically, so a deliberately leaning object stays leaning.

## The base { #the-base }

Plant rests the object's **lowest point** on the terrain. For something unfamiliar the lowest point
is not always its real underside (a statue on a plinth, say), so MoleHill keeps a remembered **base**
for every object. The base is a footprint, an up direction and a heading.

- A block uses its own axes and the bounds of its definition.
- Loose geometry gets an estimated box around it, and its broadest face is proposed as the base.
- A base you set is kept. It travels with the object when you move it, copy it, bake it, or save
  and reopen the file.

Open the **Base** section to inspect or correct it.

## Properties

### Sources

Sources
:   The Rhino objects and layers whose instances are placed. Objects are picked with the **Objects**
    button; layers with **Layers**. The heading shows the total, for example "Sources - 3". A layer is
    watched, so objects added to it later are picked up. **Layers** replaces the input layers rather
    than adding to them.

### Placement

Heading
:   Extra rotation, in degrees, around the vertical axis, applied from the object's remembered
    heading. Default 0. Replaces the previous adjustment. A true angle: it is never shown as a slope.

Scale
:   Uniform multiple of the object's size. Default 1. Minimum 0.01. Replaces the previous adjustment.

Offset
:   Lifts the object above the terrain, or sinks it below, along World Z. Model length, default 0.
    Negative values sink it.

### Variation

A closed section. The same **Seed** always places the same way, so the result is repeatable.

Rotate Min / Rotate Max
:   Range of random rotation in degrees, 0 to 360. Defaults 0 and 0 (no random rotation). Each object
    gets its own value in the range.

Scale Min / Scale Max
:   Range of random uniform scale, 0.25 to 2 on the slider. Defaults 1 and 1 (no random scale).

Seed
:   Whole number that fixes the random choices for this card. Default 0. Change it to get a different
    arrangement of the same range.

### Actions

Release Selected
:   Keeps the selected objects where they are and stops this card controlling them, including
    objects that came from a watched layer.

Release All
:   Keeps every object of this card where it is and releases them all.

Show Base
:   Draws each object's base in the viewport: a green arrow for up and a red arrow for heading.

Change Base
:   Lets you choose an object's box face as its base, or define a base with three points. ++enter++
    accepts, ++esc++ cancels.

**Show Base** and **Change Base** sit in a closed **Base** section; the release buttons stay on the card.

## Results

Placement
:   "N placed · M skipped". Skipped objects are left exactly as they were. The row's tooltip also says
    how many objects are released. When objects fail to place, a **Show Issues** checkbox appears
    with a count; ticking it marks them in the viewport. It changes only the display.

## Tips and limitations

- An object whose footprint falls outside the terrain is skipped and left alone.
- The base is a best estimate for loose geometry. If an object sits wrongly, use **Change Base**.
- Plant never changes the terrain. To make level ground under an object, add a
  [Grade Pad](../modifiers/grade-pad.md) modifier.
- Disabling or deleting the card puts the objects back in the pose they had before.

## See also

- [Orient](orient.md)
- [Objects](index.md)
