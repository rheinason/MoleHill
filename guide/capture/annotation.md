# Capture list: Annotation

Scenes are built with a disposable slot, the default light theme, panel docked at default width. Unless a shot says otherwise the terrain is a 60 x 40 m Triangulate terrain from a 5 m grid of points rising 0 to 6 m from west to east, with a Grade Pad (flat 2 m pad, 20 x 12 m, centred) so cut and fill exist. Crop with `GetWindowRect` on the slot PID. Save WebP to `docs/images/annotation/<slug>.webp`.

Viewport shots: Top view, Wireframe-over-shaded, terrain fills about 70 percent of the frame, annotation layers only plus the terrain layer.

| Slug | Scene and card state | Crop |
|---|---|---|
| `tab-overview` | Annotations tab, Contours and Spot Heights cards collapsed, Text Style row visible reading the default style | Panel | ✅
| `contours-card` | Contours card expanded: Interval 1, Base Elevation 0, Major Every 5, Label Contours on, Label Every 5; Results rows visible | Panel | ✅
| `contours-plan` | Same terrain, Contours as above, Separate Layers on | Viewport | ✅
| `spot-heights-card` | Spot Heights card, Placement Points, three Rhino points assigned, Label Settings open | Panel | ✅
| `spot-heights-plan` | Spot Heights, Placement Grid, Grid Spacing 10, Decimals 2 decimal places, no boundaries | Viewport | ✅
| `spot-slope-card` | Spot Slope card, Placement Grid, Grid Spacing 5, Units Percent, Label Settings open | Panel | ✅
| `spot-slope-plan` | Terrain falling about 8 percent to the east (west 6 m, east 0 m), Spot Slope on a 10 m grid, arrows downhill | Viewport | ✅
| `grade-callout-card` | Grade Callout card with two Rhino lines assigned under Curves | Panel | ✅
| `grade-callout-plan` | Two lines, one east-west across the slope (about 8 percent), one north-south (about 0 percent), callouts drawn | Viewport | ✅
| `section-cut-card` | Section Cut, one line across the pad assigned, Vertical Scale 5, Comparison closed (summary "Original terrain · cut/fill") | Panel | ✅
| `section-cut-plan` | Same; Insertion Point picked 10 m south of the terrain; cut and fill hatching visible | Viewport | ✅
| `section-along-curve-card` | Section Along Curve, one curved Path, Sample Interval blank (greyed Detail Size), Vertical Scale 5 | Panel | ✅
| `section-along-curve-plan` | Curve with two bends across the terrain, profile drawn beside it | Viewport | ✅
| `cross-sections-card` | Cross-Sections, Path 100 m along the pad's long axis, Station Interval 10, Section Width 20, Plan Annotation open | Panel | ✅
| `cross-sections-plan` | Same; grid of 4 columns of drawings with station titles | Viewport | ✅
| `report-table-card` | Add two zones (Zone 1 over the pad) and an Earthworks analysis; Report Table card with Contents open (Terrain, Zone Schedule, Earthworks ticked), Appearance closed | Panel | ✅
| `report-table-plan` | Same scene after rebuild; table drawn beside the terrain | Viewport | ✅
| `legend-card` | Slope analysis colouring the terrain; Legend card showing Colouring "Slope", Layout Vertical, Appearance closed | Panel | ✅
| `legend-plan` | Terrain coloured by Slope with the Legend drawn beside it | Viewport | ✅
| `block-row` | Spot Heights card, Label Settings open, Block row on Built-in with Pick…, New…, Edit and the status line | Panel | ✅
