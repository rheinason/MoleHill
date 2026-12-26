# Shot list: commands

Capture rules are in `guide/README.md`. Slot: disposable, light theme, panel at default width. Save as `guide/docs/images/commands/<slug>.webp`.

| Slug | Page | Scene setup | State to capture | Crop |
|---|---|---|---|---|
| validate-terrain-inputs-dialog | mhvalidateterraininputs | Doc in metres with ~40 survey points and 10 breaklines containing duplicates and doubled segments | Select all, run command, tick all four boxes, press Preview so the summary shows | The dialog | ✅
| slope-curve-section | mhslopecurvesection | One 60 m curve over a sloping terrain; terrain built | After the two picks, Mode `Grade`, Slope 5%, Transition 5 m; preview curve visible | Viewport plus the command line | ✅
| inspect-curve-form | mhinspectcurve | A road curve on a built terrain, with one section over the max grade | Window open, Metric **Grade**, a failing check, events list, ribbon on | Window and the viewport next to it | ✅
| edit-profile-section | mheditprofile | Plan curve on a built terrain | Section drawn below the curve with grid, grips on, Inspect Curve in profile mode with Accept changes and Cancel | Viewport and the window | ✅
| suggest-route-preview | mhsuggestroute | Hillside terrain with a clear start and end | Three routes previewed, Keep options and route summary on the command line | Viewport plus command line | ✅
| relax-route-form | mhrelaxroute | Same hillside, a sketched curve | Relax Route panel with score, balance triangle, issues; viewport with ghost, relaxed route and pins | Panel and viewport | ✅
| import-survey-points-dialog | mhimportsurveypoints | A PNEZD csv with codes (EP, TOE, SPOT) | Dialog with preview grid, Format PNEZD, summary line | The dialog | ✅
| field-codes-dialog | mheditfieldcodes | Default table | Dialog showing grid, Markers section and buttons | The dialog | ✅
| terrain-to-curves-panel | mhterraintocurves | A built terrain of about 20k vertices | Floating panel with preview contours and spots over the source | Panel and viewport | ✅
| scan-ground-review | mhscantoterrain | Run [this fixture](scan-ground-review.csx) in an empty metre document | Find wall pairs, Use wall, section slider centred | Panel | ✅
| scan-to-terrain-panel | mhscantoterrain | A scan mesh from the examples folder, Z up | Export curves, Run, status showing building and wall counts, Advanced collapsed | Panel and viewport | ✅
| layer-templates-dialog | mheditlayertemplates | Default templates, one terrain | Dialog with the tree expanded and a layer selected | The dialog | ✅
