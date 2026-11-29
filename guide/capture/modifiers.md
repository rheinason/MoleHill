# Shot list: modifiers

Conventions: see `guide/README.md`. Disposable slot, default light theme, panel docked at default width.
Scenes assume a metric document (model units: metres) and slope unit set to `%` unless stated.
Card shots crop to the panel (`GetWindowRect` on the slot PID); viewport shots use the Perspective
viewport, Shaded with mesh edges on the terrain layer, same camera for before/after pairs, cropped to the viewport.
Common base scene "hillside": 100 x 100 m terrain from `examples/` (or a script generating 400 survey points
on z = 0.15 x + 0.1 y + sin(x/12) * 1.5, plus two breaklines for a road edge).

| Slug | Scene setup | Card state | Crop |
|---|---|---|---|
| stack-overview | Hillside terrain, Add Geometry, Remesh, Grade Pad cards added | all four cards collapsed, summaries visible | panel | ✅
| triangulate-card | Hillside; Points layer, Contours layer (5 m), 3 breaklines assigned | expanded; Additional Sources and Boundaries open; Contour Mode Auto | panel | ✅
| add-geometry-card | Hillside; two breaklines and 8 spot points on a layer | expanded; Peel Border closed | panel | ✅
| simplify-card | Hillside Remesh at 1 m | Mode Deviation, Max Deviation 0.05 | panel | ✅
| simplify-before-after | Hillside Remesh at 0.5 m (about 111k faces) | before: Simplify off; after: Deviation 0.05; show edges | viewport, same camera | ✅
| remesh-card | Hillside; one breakline layer | Even Triangles, Edge Length 2, Crease Angle 10 | panel | ✅
| remesh-before-after | Raw Triangulate output, long slivers | before: Remesh off; after: Edge Length 2 | viewport, same camera, edges on | ✅
| retopo-card | Hillside with a 1:3 batter (Grade Pad) | Quads on, Show Field on, Edge Length 3, Crease Angle 25 | panel | ✅
| retopo-before-after | Same scene | before: Retopo off; after: Quads on, Show Field on | viewport, top-down oblique | ✅
| smooth-card-round | Hillside with a Grade Pad (1:3 batter) | Mode Round Creases, Rounding Length 2, Crease Angle 10, one Protect curve | panel | ✅
| smooth-before-after | Pad with 1:3 batter | before: off; after: Round Creases length 2; add a Section Along Curve annotation across the batter in both | viewport, side view | ✅
| sculpt-card | Hillside | Stored Sculpt "3 tiles", Protect one closed curve, Feather 1 | panel | ✅
| sculpt-session-toolbar | Hillside, session started via Start | toolbar showing Raise brush, Radius 8, Strength 0.5, Smooth falloff | viewport incl. floating toolbar | ✅ (note: the real toolbar form captured with PrintWindow and composited onto a viewport capture; no live session, so no brush circle; sculpt-before-after and sculpt-card use a stored field written through code, not brush strokes)
| sculpt-before-after | Flat pad terrain | before: no strokes; after: 3 Raise strokes + 1 Smooth stroke forming a mound | viewport, brush hidden | ✅
| displace-card-noise | Flat 100 x 100 m terrain remeshed at 1 m | Noise, Height 0.5, Noise Size 10, Octaves 4, Roughness 0.5, Seed 1, Feather 2; results rows visible | panel | ✅
| displace-before-after | Graded pad terrain with a boundary around half the site | before: off; after: Noise height 0.5 inside boundary, Feather 2 | viewport | ✅
| project-to-card | Two terrains: "Existing" and "Design" | Target Terrain None, Target Mesh 1 Mesh, one boundary, Strength 1, Feather 1 | panel | ✅
| project-to-before-after | Existing ground plus a design mesh 1 m above part of it | before/after with boundary and 1 m Feather | viewport | ✅
| grade-pad-card | Hillside; closed pad curve 20 x 12 m at z 3 | Fill Slope 1:2, Cut Slope blank, Max Distance 0 | panel | ✅
| grade-pad-before-after | Same | before: Grade Pad off; after: on; daylight line on | viewport, same camera | ✅
| grade-path-card | Hillside; centerline curve with Z profile along 60 m | Width 6, Variable Width off, Fill 1:2, Cut 1:1.5 | panel | ✅
| grade-path-before-after | Same | before/after | viewport | ✅
| grade-path-variable-width | Centerline plus two width-edge curves widening 6 to 10 m | Variable Width on, Width Edges 2 curves, Edge Match Distance Auto | plan viewport | ✅
| grade-line-card | Hillside; one 30 m ditch line at z 1.5 below ground | Separate Left and Right Slopes on, Left Cut 1:1, Right Cut 1:3 | panel | ✅
| grade-line-before-after | Same | before/after plus section annotation | viewport | ✅
| retaining-wall-card | Hillside; two rails 1 m apart, top 1.2 m above toe, 20 m long | Max Wall Width 1, Mode Grade terrain, Fill Slope 1:2 | panel | ✅
| retaining-wall-before-after | Same | before: card off; after: Breaklines only, then Grade terrain second view | viewport | ✅
| retaining-wall-freestanding | Flat ground; two sketched curves | Wall Height 1.2 (Mode hidden) | viewport plus panel | ✅
| retaining-wall-kerb-nose | Kerb scene: two curves meeting in a round nose, plus a crossing cut | Wall Height 0, Breaklines only | close-up | ✅
| in-situ-stair-card | Bank with a 30 degree reference ramp surface | Riser Height 0.15, Min Tread Depth 0.28, after a build | panel | ✅
| in-situ-stair-before-after | Same | before: card off; after: stair solids with tread labels, one red step | viewport | ✅
