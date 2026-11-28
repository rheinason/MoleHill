# Output problems

## Output is on the wrong layer

Every generated object has a destination, called a **role**, and the **layer template** binds each role to a real layer. Generated output never lands on Rhino's current layer.

- Each terrain has its own layer root, named `MoleHill` plus the terrain's name, in the shipped template. Inputs sit under `Input`, everything MoleHill generates under `Output`, and drawing output under `Annotation`.
- To see or change where things go, open **Settings ‣ Output Layers** in the panel and press **Edit**. The row also has **Apply**, which creates the template's layers in the document and leaves existing layers as they are.
- An existing install keeps its old layout until you **Reset To Defaults** in the template editor. Layers made by older versions (`MoleHill::…`) may linger. Delete them by hand once they are empty.
- Do not rename, copy or delete a terrain's layers by hand. Rename and duplicate the terrain in the panel, and its layers follow. Deleting a terrain removes only the layers that are empty.
- Colour, print width and linetype also come from the template, so a layer looking different from the viewport preview points at the template, not at the object.
- Survey import is separate: it writes to a layer tree named after the file, outside every terrain's layers.

Commands that help: `mhEditLayerTemplates`, `mhApplyLayerTemplate`, `mhResetLayerStyles`. See [Commands](../commands/index.md) and [Layers](../concepts/index.md).

## Text is the wrong size after baking

Generated text takes its **size and alignment from the annotation (dimension) style**. When you bake, MoleHill stamps the terrain's dimension style on every text object, and the style owns the text height.

- To change text size, change the **text height in the dimension style** the annotations use, not the individual text.
- Text that looked right in the preview and different after baking is expected only if the style was changed in between. Preview and bake use the same height.
- A right-aligned figure in a table stays right-aligned after the bake. The bake keeps each label's alignment where it was placed.

## Missing walls {#missing-walls}

If a wall does not appear:

1. **Is the card applied?** A Retaining Wall with nothing assigned shows **Not applied — no wall curves selected.** See [Build problems](building.md#cards-that-say-not-applied).
2. **Did the curves pair up?** A wall needs two curves, a toe and a top, running the same way and starting and finishing together. Read the Status log, or in Grasshopper the **Report** output. Common lines:
    - *Curve n has no matching wall rail.* Move its partner within **Max Wall Width**, or remove the stray curve.
    - *Pair … skipped: rail spacing exceeds max wall width.* Raise **Max Wall Width**.
    - *Pair … skipped: minimum rail spacing … is below … (a tenth of the max wall width).* The rails are too close.
    - *Curves … do not overlap from end to end near the marker.* Trim or extend so both rails span the same length.
    - *Curve n crosses itself in plan near the marker.* Redraw the rail so it does not cross itself.
3. **Were the rails refused by the terrain?** Messages such as *constrained rebuild discarded terrain detail … the wall breaklines were not inserted* mean the terrain was kept unchanged to protect it. Simplify what the rails cross, or move them.
4. **Is the terrain far from the origin?** The warning *The terrain is … from the world origin … Expect slivers, merged points and failed wall or grading insertions* means rounding is eating the detail. Run `mhOrientToOrigin`.
5. **Walls are never buried.** A face steeper than about 70 degrees is treated as a wall and kept intact by the mesh cards (see **Wall Face Slope** on Retopo). If a wall seems flattened, check that no earlier card is reshaping it.
<!-- verify: the "about 70 degrees" wall threshold applies as the default of Retopo's Wall Face Slope; other cards may use their own thresholds -->

## Holes in the mesh

MoleHill builds terrain so that the mesh has no accidental holes. Holes you see are usually one of these:

- **Peel Border removed triangles.** On Triangulate and Add Geometry, **Peel Border** removes long or flat triangles at the *border only*. If the outline of your site loses corners, switch **Enabled** off, or raise **Max Edge**, **Max Angle** or **Slope Limit**.
- **Hide boundaries.** Closed curves assigned to **Hide** on Triangulate cut a hole by design. A **Show** curve restores a region, but never beyond **Outer**.
- **Zone holes.** A closed curve inside a zone is a hole in that zone, and the zone's output skips it.
- **Preview versus final.** The fast preview is approximate. Wait for **Built in …** before judging.
- **A hole after a card.** Press **Copy Case** and see [Reporting bugs](reporting-bugs.md). A hole that appears after one specific card is a bug worth reporting.

## See also

- [Build problems](building.md)
- [Layers and output](../concepts/index.md)
- [Retaining Wall](../modifiers/retaining-wall.md)
