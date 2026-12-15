# Capture list: interface

Default light theme, panel docked at default width unless stated, disposable slot, crop from
`GetWindowRect` on the slot PID. Scene: one document in metres with a terrain "Site" built from the
sample points and breaklines in `examples/` (Triangulate + Grade Pad + Remesh), Live on.

| Slug | Page | Scene and what must be visible | Crop |
|------|------|--------------------------------|------|
| `interface/panel-overview` | index | Whole panel; Modifiers tab; Terrain Settings open, Status collapsed. Add numbered callouts 1-5 (toolbar, Terrain Settings, Status, tab strip, card stack). | Panel only | ✅
| `interface/toolbar` | toolbar | Two terrains in the document; picker closed; Live ticked. | Toolbar rows only | ✅
| `interface/tab-strip` | tabs | Strip with Modifiers selected at default width, and again with panel 240 px wide (icons only). | Two crops side by side | ✅
| `interface/card-anatomy` | cards | One expanded Grade Pad with one boundary. Callouts: accent strip, grip, arrow, enable box, icon, name, status word, duplicate, delete, summary line, a section heading, a result row. | The card | ✅
| `interface/editor-sources` | editors | A Sources row (Boundaries) with 2 objects and 1 layer assigned; Layers popover open showing Find a layer... and one watched layer with Remove. | Row plus popover | ✅
| `interface/editor-colour-ramp` | editors | Slope analysis card, Mapping section: ramp collapsed with histogram, then expanded with stop table, Presets and Save. | Card section, two states | ✅
| `interface/terrain-settings` | settings | Terrain Settings expanded, every row visible, Images row with one picture frame assigned (`1 Obj` and its status line), Output Layers showing "MoleHill Terrain". | The card | ✅
| `interface/rhino-toolbar-geometry` | rhino-toolbar | MoleHill toolbar group docked; Geometry tab, all buttons visible. | Toolbar | ✅ Tab chosen with `_-ShowToolbar "Geometry"`, main window captured with PrintWindow, then `_-ShowToolbar "Standard"` restores the tab. Captured in the slot's dark theme.
| `interface/rhino-toolbar-document` | rhino-toolbar | Same group, Document tab. | Toolbar | ✅ As rhino-toolbar-geometry, with `"Document"`.

Save as `guide/docs/images/interface/<slug>.webp`, quality 85, no personal paths in frame.
