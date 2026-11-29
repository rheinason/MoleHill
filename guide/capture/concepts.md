# Capture list: concepts

Same conventions as `interface.md`. Scene: terrain "Site" as in the interface shots.

| Slug | Page | Scene and what must be visible | Crop |
|------|------|--------------------------------|------|
| `concepts/build-stack-order` | build-stack | Modifiers tab: Triangulate (bottom, Pinned), Grade Pad, Remesh, Smooth, all collapsed. Add an arrow annotation "applied first to last" running bottom to top. | Card stack | ✅
| `concepts/layer-tree` | layers | Rhino Layers panel with `MoleHill Site` expanded: `Input` and `Output` branches, a few output sub-layers (Terrain, Annotation, Contours). Run `mhApplyLayerTemplate` first so layers exist. | Layers panel | ✅
| `concepts/layer-template-editor` | layers | Layer Templates dialog (`mhEditLayerTemplates`), template "MoleHill Terrain", one layer selected so Color, Print Color, Print Width and Receives show. | Dialog | ✅
