# Shot list: Getting Started

Capture rules are in `guide/README.md`. All shots use the **tutorial scene** below unless noted, in a
disposable slot, default light theme, panel docked at its default width. Save to
`guide/docs/images/getting-started/<slug>.webp`.

## Tutorial scene (build once, reuse)

Document units: **Meters**. Layers: `Site Points`, `Design`, `Zones`.

- `Site Points` layer, 12 points (x, y, z): (0,0,10) (40,0,10.5) (80,0,11) (0,30,11) (40,30,12) (80,30,13)
  (0,60,12.5) (40,60,14) (80,60,15.5) (0,90,14) (40,90,16) (80,90,18).
- `Design` layer:
  - breakline polyline (10,20,11.2) (45,45,13.2) (75,80,17)
  - pad, closed polyline (50,55,15) (70,55,15) (70,75,15) (50,75,15)
  - path polyline (8,15,10.9) (40,20,11.2) (72,15,11.4) — ends kept off the border; at (0..80) the batter could not reach ground at the end stations and the status showed a warning (fixed 2026-11-29; recapture shots showing the path)
- `Zones` layer: closed rectangle (0,0,0) (40,0,0) (40,45,0) (0,45,0).

Terrain build-up, in order (each shot is taken at that stage):

1. `mhCreateTerrain` with the 12 points + breakline selected.
2. Points assigned by layer `Site Points` (Layers pill), Objects cleared.
3. Add Modifier ‣ Grade Pad: Boundaries = pad rectangle, Fill Slope `1:3`, Cut Slope `50%`, Max Distance 0.
4. Add Modifier ‣ Grade Path: Centerlines = path polyline, Width 4, slopes default.
5. Analysis tab: Slope (Units Percent), then Cut / Fill (Balance Line ticked). One at a time for the colour shots.
6. Annotation tab: Contours (Interval 1, Base Elevation 0, Major Every 5, Label Contours on); Spot Heights
   (Placement Grid, Grid Spacing 20).
7. Zones tab: Add Zone, name `Garden`, Zone Area = zone rectangle.

Slope Units preference: Percent, except `qs-slope-units`.

## Shots

| Slug | Scene / state | Must be visible | Crop |
|------|---------------|-----------------|------|
| `overview` | Full tutorial scene at step 7, analyses off, shaded + contours + spot heights, Perspective view | Terrain, graded pad and path, contours, labels; panel with Modifiers tab stack (Grade Path, Grade Pad, Triangulate) | both | ✅
| `package-manager` | Rhino `_PackageManager` dialog, search `MoleHill` | Search box with MoleHill, the result and its Install button | dialog only | ✅ Opened with a UI timer armed; the search box set through the window's own Eto SearchBox; captured with PrintWindow.
| `panel-docked` | Empty new document in Meters, `mhPanel` run | Panel docked at right with no terrain (empty state) inside a full Rhino window | full Rhino window | ✅
| `status-card` | Tutorial scene at step 4, Status card expanded | Status header, build log lines, **Copy Log** and **Copy Case** buttons | panel (Status card region) | ✅
| `qs-finished` | Same as `overview` but Top viewport shaded with contours and labels | Finished plan; panel stack | both | ✅
| `qs-drawn` | Scene drawn, no terrain, Perspective, Wireframe or Shaded | 12 points, breakline, pad, path, zone rectangle; three layers' colours distinguishable | viewport | ✅
| `qs-first-terrain` | Step 1, wires on (Show Wires ticked), Triangulate collapsed | Mesh with edges along the breakline; toolbar row 1 (Terrain name, +, duplicate, delete, more) and row 2 (Rebuild, Reset Build, Live, Bake, eye, lock); Modifiers tab with the Triangulate card | both | ✅
| `qs-triangulate-card` | Step 1 (objects assigned), Triangulate expanded | Points "12 Obj", Contours empty, Breaklines "1 Obj"; Additional Sources, Boundaries, Settings sections closed | panel | ✅
| `qs-grade-pad` | Step 3, Grade Pad expanded, Perspective close-up of the pad | Flat pad at 15 m with batters; Boundaries "1 Obj", Fill Slope 1:3 (display in Ratio unit may show `1:3`; capture with Slope Units Ratio so the typed value is what shows), Cut Slope, Max Distance, Grade Through Breaklines | both | ✅
| `qs-slope-units` | Terrain Settings card expanded, Slope Units dropdown open | The four options: Percent (%), Promille (‰), Ratio (1:3), Degrees (°) | panel (Settings card) | ✅
| `qs-grade-path` | Step 4, Grade Path expanded | Path strip with batters across the slope; Centerlines "1 Obj", Width 4, Variable Width, Fill Slope, Cut Slope, Max Distance | both | ✅
| `qs-slope-analysis` | Step 5 with only Slope enabled, Analysis tab | Terrain coloured by slope; Slope card expanded with Units, colour ramp, **Min / Avg / Max** result; badge reads Preview | both | ✅
| `qs-cut-fill` | Step 5 with only Cut / Fill enabled, Balance Line ticked | Terrain coloured by cut/fill; balance line; **Cut / Fill / Net** row | both | ✅
| `qs-contours` | Step 6, Top view, analyses off | 1 m contours, major levels distinct, labels; Contours card values | both | ✅
| `qs-spot-heights` | Step 6, Top view, contours also visible | 20 m grid of labels; Spot Heights card with Placement Grid, Grid Spacing 20 | both | ✅
| `qs-zones` | Step 7, Perspective or Top | Garden zone coloured differently; Zones tab with the Garden card expanded, Zone Area "1 Obj", results rows Plan area and Surface area, Terrain / Zones view buttons | both | ✅
| `gh-tin-surface` | Grasshopper canvas: Point param (12 pts), Curve param (breakline) -> TIN Surface | Wires to **P** and **B**; Mesh output previewed in Rhino behind | canvas + viewport (side by side) | ✅
| `gh-grade-pad` | Canvas: TIN Surface -> Grade Pad (Boundaries = pad curve), sliders on Slope Angle (e.g. 26.6) and Fill Slope (18.4), Panels on Cut/Fill/Net volumes | Component names, sliders, volumes; graded pad visible | canvas + viewport | ✅
| `gh-slope-analysis` | Canvas: Grade Pad -> Slope Analysis, Unit 1 | Colored Mesh output; slope-coloured mesh in viewport | canvas + viewport | ✅
| `gh-terrain-snapshot` | Canvas: MoleHill Terrain Snapshot (Terrain empty) -> Deconstruct Terrain, Panel on Name and Status; the full tutorial terrain built in the Rhino panel | Name and Status values readable ("Current"); the panel terrain behind | canvas + viewport | ✅
