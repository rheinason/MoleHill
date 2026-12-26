# Editors

The controls inside a card's rows come from a small shared set, so a slope, a layer or a number behaves
the same way on every card.

!!! reference "Reference"
    Panel
    :   Any card ‣ a row

![A Sources row with 2 objects and 1 layer assigned and the Layers popover open showing the find box and a watched layer with Remove.](../images/interface/editor-sources.webp){ .screenshot }

## Sources

A **Sources** row says which Rhino objects and layers a card reads. The heading carries the total, for
example **Boundaries — 3**; hover it for the split between objects and watched layers.

**Objects** / **N Obj** (pill)
:   Click to pick objects in the viewport. The prompt names the row (*Adjust Boundaries selection. Press
    Enter to accept.*) and starts from the current selection, so you can add or remove objects. The pill
    then reads **N Obj**. The picker only accepts the kind of geometry the row wants (curves, points,
    meshes).

**Layers** / **N Layers** (pill)
:   Opens a popover to *watch layers*: everything of the right kind on a watched layer is an input,
    including objects you add to the layer later. The popover has a **Find a layer...** box, the layers in
    the document with their colours, and for every layer already watched a **Remove** button.

**Clear** (small × beside a pill)
:   Appears once something is assigned. One clears all objects (tooltip: *Clear all referenced
    objects*), the other all watched layers (*Clear all assigned layers*). The two are independent.

The two pills *add to the same list of inputs*; a card reads whatever its objects and its layers
provide. Rows that need exactly one thing, such as a target mesh, show **Select Mesh** or **Select
Object** and then **1 Mesh** or **1 Object**, with their own clear button.

!!! note
    Input objects are never moved or modified by MoleHill. With **Live** on, editing a referenced object
    or changing the layers it is on rebuilds the terrain.

## Layer pickers

Every card row that takes layers uses the **Layers** pill above. The one other layer list is on the Zones
tab: **Add Zone ‣ From Layers...** opens *Add Zones From Layers*, where each layer you tick becomes one zone.
Layers that already drive a zone are listed as *(already a zone)* and cannot be ticked again.

## Slope fields

A slope field is a text box, not a stepper, so it can hold `1:3`. It shows the value in your chosen
[slope unit](../concepts/units-and-slopes.md) and accepts any unit typed into it:

| You type | Meaning |
|----------|---------|
| `25%` | 25 percent |
| `150prom` (or `150‰`) | 150 promille |
| `14deg` (or `14°`) | 14 degrees |
| `1:3` | 1 vertical to 3 horizontal, 33.3 %, 18.4° |
| `1v:3h`, `3h:1v` | the same, said explicitly |
| `3` | a bare number is read in the unit the field is showing |

When you press ++enter++ or leave the field, the value is shown again in the display unit, so a
misreading corrects itself immediately. Text that cannot be read reverts to the last good value. Some slope
fields (cut and fill overrides on grading cards) can be left blank to **inherit**: the inherited value
shows greyed out as a placeholder.

The unit a field *displays* is set once in [Terrain Settings](settings.md) under **Slope Units**.
Whatever it is set to, a field still accepts every unit above.

!!! note
    **Degrees** on a slope field is a slope expressed as an angle. A true angle, such as a crease angle or
    a rotation, is a plain degree field and is never converted to percent or ratio.

## Number fields

Every number shows its unit inside the box (for example `2.500 m`). Lengths are in your model units.

- ++enter++, leaving the field, the small ▴▾ arrows, or ++up++/++down++ commit the value. ++shift++ steps
  ten times as far.
- Typing never commits per keystroke; text that is not a number reverts.
- A length can be typed in another unit, and is converted to the document's: `100mm`, `10 cm`, `0.1m`, `4in`
  (or `4"`) and `2ft` (or `2'`), as well as `km`, `yd` and `mi`. In a metre document `100mm` becomes
  `0.100 m`. A bare number is in the unit shown. Areas read the same way (`5 m2`). A unit that does not fit
  the field (`5%` in a length), a fraction, or feet and inches together (`5'6"`) reverts.
- Both `3.5` and `3,5` are read as 3.5, and `2,5 m` as 2.5 m.
- Fields with a minimum or maximum clamp to them.

A **slider row** pairs a slider with a number field; dragging the slider previews live and settles when
you let go. **Choice** rows are drop-downs, or side-by-side segments when there are only two or three
modes (the full list is the tooltip; ++left++ and ++right++ move the selection when the control has focus).

## Text and file fields

Text rows commit on ++enter++ or when you leave them. File rows have a **Browse…** button beside the path.

## Colour fields

A colour is a swatch beside its value. Click the swatch to open Rhino's colour dialog. Where a colour is
optional the row reads **(by layer)** until you pick one, and a **Clear** button returns it to the
layer's colour.

## Colour ramps

Analysis cards that colour the terrain (slope, elevation, cut/fill and others) carry a colour ramp
editor that doubles as the legend.

![The Slope card mapping section with the colour ramp collapsed over its histogram, and expanded to show the stop table and the Presets and Save buttons.](../images/interface/editor-colour-ramp.webp){ .screenshot }

Collapsed, it is a legend: a histogram of the terrain's values over the ramp, with tick labels. Click the
ramp, or **Edit ramp**, to unfold it. Handles appear on the same bar and a table of stops appears below,
so the numbers under the ramp are the values you are editing.

- Drag a handle to move a stop; click a handle to select it.
- Four icon buttons (hover for their tooltips) add a stop in the widest gap, remove the selected stop (a
  ramp keeps at least two), space the stops evenly, and reverse the ramp.
- **Presets** replaces the ramp with a built-in or saved one. **Save** names the current ramp so other
  analyses can use it.
- **Mapping** chooses how values become colours: **Linear**, **Stepped** or **Constant**, with an
  **Interval** for stepped bands, and **Auto-fit range** to fit the range to the data. With it off you set
  the low and high ends yourself.

Ramp edits recolour the terrain at once without rebuilding it. Dragging a stop is smooth for that reason.

### Scrub fields

Some ramp rows use a **scrub field**, Blender style: a label and a number in one chip. Drag across it
to change the value, click once without moving to type an exact number, and ++alt++-click to reset it.

## See also

- [Cards](cards.md)
- [Units and slopes](../concepts/units-and-slopes.md)
- [Layers](../concepts/layers.md)
