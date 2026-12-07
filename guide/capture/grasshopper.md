# Shot list: grasshopper

Conventions: see `guide/README.md`. Disposable slot, default light theme, metric document (metres). Canvas shots: Grasshopper canvas cropped to the definition via `GetWindowRect` on the slot PID, default component preview colours, Panel components for values. List the components, wiring and slider values in the description when building the scene; keep each definition small and save it beside `examples/Grasshopper`. Revit shots (write-toposolids-canvas, inspect-toposolids-canvas) need a Revit host and are not capturable by `rhino-mcp`; leave their markers until a Revit session is available. Base scene for mesh inputs: the 'hillside' terrain from `capture/modifiers.md`.

| Slug | What must be visible |
|---|---|
| add-geometry-canvas | Add Geometry with a TIN Surface mesh on Mesh, a point list on Points and one curve on Breaklines; Added Vertices shown in a Panel | ✅
| balance-grade-pad-canvas | Balance Grade Pad with a mesh, one closed 3D boundary, Minimum/Maximum Elevation 90 and 110, Target Net Volume 0; Status, Chosen Elevation and Net Volume in Panels | ✅
| construct-terrain-canvas | Construct Terrain with a TIN Surface mesh on Mesh, a curve parameter on Breaklines and two zone outlines on Zones as separate branches, Name panel reading "Hill" | ✅
| deconstruct-terrain-canvas | Deconstruct Terrain fed by Terrain Snapshot, with Mesh, Breaklines and Zones outputs wired to Mesh and Curve previews; the Zones output showing a tree of two branches | ✅
| grade-line-canvas | Grade Line with a mesh, one 3D design line, Fill Slope 26, Cut Slope 33 and Left Cut 45; viewport showing batters on both sides of the line | ✅
| grade-pad-canvas | Grade Pad with a TIN Surface mesh, one closed 3D boundary curve, Slope Angle slider 33 and Fill Slope 26; Cut/Fill/Net volumes in Panels; graded pad in the viewport | ✅
| grade-path-canvas | Grade Path with a mesh, one 3D centerline curve, Width 4, Slope Angle 33; graded road in the viewport and Cut/Fill volumes in Panels | ✅
| in-situ-stair-canvas | In-Situ Stair with a mesh and a sloped planar surface as Reference Surface, Riser Height 0.15; Stair Breps previewed and Step Counts / Tread Depths in Panels | ✅
| tab-overview | Grasshopper ribbon with the MoleHill tab selected, showing the Terrain, Surface, Grading and Analysis panels with their component icons | ✅
| deconstruct-edit-construct | Canvas with MoleHill Terrain Snapshot -> Deconstruct Terrain -> a Move component on the Breaklines wire -> Construct Terrain, groups labelled Deconstruct, Edit, Construct | ✅
| inspect-toposolids-canvas | Inspect Toposolids fed by a Revit Toposolids parameter, Keys, Fingerprints and Is Subdivision in Panels; captured inside Revit | Not captured: needs a Revit host.
| mesh-areas-canvas | Mesh Areas with a terrain mesh and two closed boundary curves; Area Meshes and Remainder previewed in different colours, Face Counts in a Panel | ✅
| mesh-collage-canvas | Mesh Collage in 2D mode with three closed area curves and a colour swatch list; second image in 3D mode with a terrain mesh on Mesh | ✅
| mesh-simplify-canvas | Mesh Simplify with Mode panel "Maximum deviation", Maximum Deviation slider at 0.05, before and after wireframe and the Status output in a Panel | ✅
| mesh-smooth-canvas | Mesh Smooth with a closed Boundaries curve, Iterations 5, Strength 0.6 and a Breaklines input; before and after shaded view of the same area | ✅
| partition-terrain-canvas | Partition Terrain with a Terrain Snapshot on Terrain, Zones left empty so the embedded zones are used, Terrains output into a Deconstruct Terrain and Meshes output into a Mesh preview with each piece in a different colour | ✅
| prepare-toposolid-canvas | Partition Terrain -> Prepare Toposolid -> Write Toposolids chain; Maximum Points slider at 20000; Report output shown in a Panel | ✅
| project-to-canvas | Project To with a terrain mesh, a target mesh, a closed boundary curve, Strength 1 and Feather Distance 3; Changed Vertices shown in a Panel | ✅
| remesh-canvas | Remesh with a TIN Surface mesh, a Number Slider on Edge Length at 2, Mode panel reading isotropic and Crease Angle 10; viewport comparing before and after wireframe | ✅
| retaining-wall-canvas | Retaining Wall with a mesh and two 3D curves (toe and top) on Wall Curves, Max Wall Width 1; Wall Breps previewed, Pairs lines drawn, Report in a Panel | ✅
| retopo-canvas | Retopo with a terrain mesh, a breakline curve and Edge Length 2; quad-dominant wireframe in the viewport and Quad Count / Triangle Count in Panels | ✅
| slope-analysis-canvas | Slope Analysis with a terrain mesh, Unit 1 (percent), Low 0 and High 0; green-to-red coloured mesh in the viewport and Min/Max/Average in Panels | ✅
| terrain-snapshot-canvas | Terrain Snapshot component on the canvas beside a Panel, status message line reading "Live: Hill", outputs Terrain and Name wired to a Deconstruct Terrain | ✅
| tin-surface-canvas | TIN Surface fed by a point list and two breakline curves with Max Edge at 0; Mesh output previewed in the viewport and Face Count shown in a Panel | ✅
| write-toposolids-canvas | Partition Terrain -> Prepare Toposolid -> Write Toposolids with a Boolean Toggle on Run, Revit Toposolid Type and Level parameters wired, Report in a Panel; captured inside Revit | Not captured: needs a Revit host.
