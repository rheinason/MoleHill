# Sculpt

Raise, lower, flatten, smooth and otherwise shape the ground by hand with brushes in the viewport.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add Modifier ‣ Sculpt, then the **Start** button on the card

    Viewport
    :   The Sculpt toolbar and the session prompt (see below)

<!-- shot: modifiers/sculpt-card | Sculpt card expanded: Sculpt row with Start and Clear, Protect with one closed curve, Feather 1, Stored Sculpt "3 tiles, ~12 KB" -->

## Usage

1. Add **Sculpt**. Its summary reads *no strokes*.
2. Optionally assign **Protect** curves for ground that must not change.
3. Click **Start** on the card. The sculpt toolbar opens and the viewport prompt reads
   *Sculpt. Drag to sculpt, Ctrl = invert, Shift = smooth, F = radius, Shift+F = strength, Ctrl+Z = undo stroke. Enter/Esc = done*.
4. Pick a brush, set radius and strength, and drag over the terrain.
5. End the session with **Done**, or press ++enter++ or ++esc++ in the viewport. The terrain rebuilds with your strokes.

The strokes are stored on the card, not on vertices, so Sculpt can sit anywhere in the stack and survives a Remesh or Retopo below it.

<!-- shot: modifiers/sculpt-session-toolbar | Viewport during a sculpt session: floating Sculpt toolbar (brushes, Radius, Strength, falloff, Done) above a hillside with the brush circle on the terrain -->
<!-- shot: modifiers/sculpt-before-after | Viewport pair: flat pad terrain, then the same after a few Raise and Smooth strokes forming a mound, brush circle visible in neither -->

## The sculpt session

### Brushes

The toolbar has one button per brush.

Raise
:   Raise terrain. ++ctrl++ lowers. Hold ++shift++ for temporary Smooth.

Lower
:   Lower terrain. ++ctrl++ raises.

Erase
:   Remove sculpt strokes under the brush, restoring the incoming mesh heights.

Smooth
:   Smooth terrain heights toward the neighbouring terrain.

Flatten
:   Level terrain toward the height under the brush at the start of the stroke.

Grab
:   Drag the terrain under the brush up or down rigidly.

Clay
:   Build up terrain toward a plane just above the surface.

Noise
:   Add natural height variation.

### Radius, Strength and falloff

Radius
:   Brush radius. Press ++f++ in the viewport and move the mouse to adjust it interactively; click or press ++enter++ to accept, ++esc++ to cancel. The first time the radius is derived from the card's detail size; the toolbar slider also sets it.

Strength
:   Brush strength, 0 to 1. Press ++shift+f++ and move the mouse to adjust it interactively. Default 0.5.

Falloff
:   The brush profile from the centre to the rim: **Smooth**, **Linear**, **Sharp** or **Constant**.

Brush settings belong to the session, not the card: they are kept between sessions on the same machine session but are not saved in the document. <!-- verify: whether radius/strength/falloff persist between sessions in one Rhino run (they live on a singleton) and are not saved in the file -->

### Keys

| Key | Action |
|---|---|
| Drag | Sculpt |
| ++ctrl++ held | Invert the brush (Raise lowers, Lower raises) |
| ++shift++ held | Temporary Smooth |
| ++f++ | Adjust radius with the mouse |
| ++shift+f++ | Adjust strength with the mouse |
| ++ctrl+z++ | Undo the last stroke |
| ++ctrl+y++ | Redo the stroke |
| ++enter++ or ++esc++ | End the session (while adjusting radius or strength, they confirm or cancel the adjustment first) |

### Ending the session

**Done**, ++enter++ or ++esc++ ends the session. The whole session is one Rhino undo step ("Sculpt Terrain"): undoing it after the session removes every stroke made in it. Inside the session ++ctrl+z++ undoes strokes one at a time, because Rhino's own Undo is held back while a sculpt prompt is running.

## Properties

### Sculpt

Sculpt
:   **Start** begins a sculpt session in the viewport. **Clear** deletes every sculpt stroke stored on this modifier, after a confirmation. Clear is unavailable while a session is running.

### Settings

Protect
:   Curves that protect terrain from sculpting. A closed curve protects everything inside it; an open curve protects the terrain along it. Selecting the source of an earlier **Grade Path** protects that path's full width.

Feather
:   Distance beyond each protected area over which sculpting fades back in. Model units; default `0`, which uses the card's built-in detail size (1 m on a new card). <!-- verify: the descriptor sets ConstraintFeather to 1 m on creation, so a new card shows 1 m, not 0 -->

Stored Sculpt
:   Read-only. Shows *empty*, or the number of stored tiles and their approximate size (`3 tiles, ~12 KB`). The strokes are saved with the document as height-offset tiles.

## Results

Summary: `no strokes`, or `3 tiles · 1 protect curve`. The card can show a mesh quality warning when the terrain is too coarse to sculpt well; add a [Remesh](remesh.md) below it. The card reports no other result rows.

## Tips and limitations

- Sculpt moves existing vertices. On a coarse mesh, add a Remesh below it first.
- Sculpting is stackable: a Sculpt card above a Grade Pad edits the graded ground; below it, the pad regrades what you sculpted.
- **Erase** removes your sculpt strokes under the brush and restores the incoming mesh heights there.

## See also

- [Remesh](remesh.md)
- [Smooth](smooth.md), [Displace](displace.md)
- [Grade Path](grade-path.md) (to protect a road's full width)
