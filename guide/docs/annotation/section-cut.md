# Section Cut

Cuts the terrain along one or more lines and draws each profile as a laid-out section drawing, with optional cut and fill shading against a reference.

!!! reference "Reference"
    Panel
    :   Annotation ‣ Add Annotation ‣ Section Cut

![The Section Cut card with one section line, Vertical Scale 5 and the Comparison section closed.](../images/annotation/section-cut-card.webp){ .screenshot }
![Plan view with section marks A and A' across the pad and the section drawing below with cut in red and fill in blue.](../images/annotation/section-cut-plan.webp){ .screenshot }

## Usage

1. Draw a line across the terrain where you want the section.
2. Add a **Section Cut** card on the **Annotations** tab and assign the line to **Section Line**. Until you do, the card says "Needs a curve to cut along".
3. Optionally click **Pick Point** at **Insertion Point** to choose where the drawing is laid out. Without one, it is drawn beside the terrain.
4. Raise **Vertical Scale** (5 or 10 is ordinary) so gentle ground reads.
5. Rebuild. The cut is marked in plan with A and A' at its ends, and the profile is drawn as its own drawing.

The section is read from the finished terrain, so it follows the modifiers above it. By default it also draws the terrain's original surface and shades cut and fill between the two, so a graded terrain shows what the grading did. A terrain that nothing has graded yet shows "Nothing has moved the ground yet, so cut and fill are zero everywhere. Add a grading modifier, or set an explicit reference to compare against a different surface."

## Properties

### On the card

These rows have no heading.

Section Line
:   Curves the terrain is cut along. Each curve produces one section.

Insertion Point
:   Where the laid-out section is drawn. **Pick Point** lets you pick a point (the Rhino prompt also takes typed coordinates); once picked the button reads **Picked** and a clear button removes it. Picking places the drawing with world X and Z axes. Clearing it hands placement back to MoleHill, beside the terrain.

Vertical Scale
:   Vertical scale relative to horizontal. 1 draws the section true to shape; 5 or 10 stretches elevations so gentle ground reads. It affects the drawing only, never the terrain. Default 1; minimum 0.1.

Section Marks
:   Marks each section in plan: A and A' at the ends of the cut line. Default on.

### Section Annotation

Closed by default.

Section Title
:   Prints a title beneath each section: its mark (A-A', B-B', ...). Default on.

Distance Labels
:   Prints station distance text below each tick. Default off.

Tick Marks
:   Draws tick marks at each station along the profile baseline. Default off.

Tick Interval
:   Spacing between station ticks along the baseline. 0 disables ticks. Default 0.

Elevation Labels
:   Labels real elevations up the left edge of each section, one per elevation grid step (the **Elevation Interval**, or an automatic one when that is 0). Default on.

Grid Lines
:   Draws horizontal grid lines at each elevation increment. Default off.

Elevation Interval
:   Vertical spacing of the horizontal grid lines. 0 is automatic. Default 0.

Text Size
:   Read-only. The annotation style and its text height; every label on the section is drawn at it.

### Comparison

Closed by default; its heading shows the current reference, for example "Original terrain · cut/fill".

Compare To
:   What this section is compared against. **Off** draws no reference and no cut/fill shading. **Original Terrain** (default) is this terrain before its modifiers moved it. **Another Terrain** is another MoleHill terrain in this document, as it is built. **Rhino Geometry** is a survey mesh or surface.

Terrain
:   (**Another Terrain**.) The terrain to draw on this section as existing ground, and to shade cut and fill against. Until one is chosen, its profile and the cut/fill shading are left off this section.

Geometry
:   (**Rhino Geometry**.) Existing ground as Rhino geometry, a survey mesh or surface, sliced along the same section line.

Shade Cut / Fill
:   (**Another Terrain** and **Rhino Geometry**.) Shades cut and fill between this terrain and the reference. Off draws the reference profile only. Default on.

Also Draw
:   Under a **Profiles** rule, whenever the document has other terrains: every other terrain with a checkbox, to draw its profile on this section. The terrain chosen under **Compare To** is always drawn and is shown ticked and fixed. Click a swatch to choose the colour that profile uses on this card; right-click it to go back to the terrain's own colour. With more than eight terrains a **Filter terrains…** box appears; ticked terrains always stay visible.

## Results

Cuts / Terrains / C-F
:   "A / B / C-D": cut curves, available terrain profiles, and cut regions - fill regions from the last build. The tooltip gives the number of objects drawn.

## Tips and limitations

- Cut and fill regions are hatches on their own layers (`Sections::CutFill::Cut` and `Sections::CutFill::Fill`), so the hatch pattern, colour and print weight are set in the layer template, not on the card.
- The section drawing sits on the **Sections** layers: cuts, grid, ticks and labels each have their own sublayer under `Sections`.
- A section against **Original Terrain** has nothing to show until a modifier changes the ground, which is why the card warns you.
- Where the section crosses a zone with a [build-up](../zones/index.md#build-ups), its layers are drawn as bands under the profile, each outlined and hatched with its own pattern and colour, on `Sections::Build-ups`. The key under the title names them. The pattern's spacing follows the layer's thickness, so thin layers stay readable; a higher **Vertical Exaggeration** makes them deeper.

## See also

- [Section Along Curve](section-along-curve.md)
- [Cross-Sections](cross-sections.md)
- [Cut / Fill analysis](../analysis/cut-fill.md)
- [Layers](../concepts/layers.md)
