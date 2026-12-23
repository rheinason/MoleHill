# Scan to Terrain remake

Open plan · 22 December 2026

## First build

Direct creation, drawn crop/exclusion, keep/remove, edit undo, a west–east section slider,
optional wall selection and independent extraction are implemented. The table records fresh
Core runs with `tools/MoleHill.ScanReview --review-ground` at 1 m requested spacing.
The inferred share includes gaps identified from texture density. It describes raster support,
independent of the accuracy of a surface inferred beneath buildings.

| Site | Direct faces | Inferred nodes | Available wall pairs | Faces with first pair | Curve extraction with boundaries off |
|---|---:|---:|---:|---:|---|
| Varðin | 39,186 | 9.4% | 14 | 39,256 | Stalled at 0.268 m |
| Grønalid | 94,536 | 45.5% | 46 | 94,582 | Stalled at 0.261 m |
| Vardalag | 235,216 | 36.7% | 159 | 235,338 | Triangulation failed |

The first pair exercises insertion only. It has no special standing as a surveyed wall. All three
default curve runs met their two internal targets. Optional small-object lowering raised the inferred
share to 23.0%, 55.2% and 50.1% respectively. It stays off by default in direct review.

The remaining design below includes proposed capabilities. Arbitrary sections, picking existing
boundaries, persistent edits, reviewing other feature families and creating a curve-driven terrain
from the reviewed ground remain open. The current export path starts again from the original scan.

## Design goal

**A designer should be able to move the edge of a drive, raise a terrace or correct a bank by editing a few ordinary Rhino objects.** The proposed default is a live MoleHill terrain with those objects already wired into its cards. Keep the reviewed mesh as a reference for checking the rebuild and as an optional exact source. A contour drawing can be generated from the finished terrain as an annotation.

The first build handles local corrections during review. The next test is whether a designer can make a similar change **after creation**, without reopening the scan or fighting hundreds of nearby points.

### What makes an input editable

* Start from the reviewed site boundary and exclusions. Trace supported changes of slope as short, coherent 3D breaklines. Split at junctions and changes of function. A shared edge has one owner. Colour alone cannot establish a height break.
* Give accepted retaining walls paired rails on their own card. Keep an ordinary bank as crest and toe breaklines. Never drive the same edge twice.
* Seed broad slopes with sparse spot heights. Rebuild and add support where a significant error persists. Prefer a missing crest or toe over a string of spots. Avoid dense points next to an editable edge that would hold its old profile in place. Include a short level curve only where it replaces several inputs and helps describe the landform.
* Compare the actual proposed MoleHill stack with the reviewed surface. Track coverage, signed error, curve controls, short fragments, spots and how many objects need changing for representative edits. Report errors on inferred ground separately. Keep survey control and critical height breaks explicit.

On the three textured scans a 1 m extraction interval reduced contours from 1,121 to 721 compared with 0.5 m, but spots rose from 2,274 to 3,076. That experiment changed spacing while retaining the same vertical targets. Fewer contours alone is a poor measure of editability.

### Buildings with optional footprint hints

Implemented in the export workflow on 2026-12-23: multi-angle wall checks, independent fits for
separated roof islands, and optional closed-polyline layer hints. See the [measured results](scan-to-terrain.md).
The remaining work includes roofs flush with uphill terrain outside the raised mask, individual object
selection, overlay and offset checks, per-house review and editable footprint output.

A roof finder replaced the raised-area candidates later the same day (`ScanRoofMask`, `ScanBuildings.Finder.cs`,
`.Linework.cs`). Buildings stay context: ordinary solids no terrain reads. Before and after on three whole scans,
where "good" is at least 90% of the roof within 0.3 m:

| Scan | Good, before | Good and certain, after | Approximate, before | Certain but approximate, after | To check |
|---|---|---|---|---|---|
| Grønalid | 44 of 62 | 49 of 56 | 18 | 7 | 20 |
| Varðin | 7 of 7 | 7 of 7 | 0 | 0 | 1 |
| Vardalag | 55 of 91 | 80 of 89 | 36 | 9 | 44 |

The buildings to check are mostly trees, banks and the blurred edge of the scan. The roof-against-tree score was
fitted on Vardalag and checked on Grønalid. The ground step is being replaced: it judges each raised region whole, and a roof joined to a hill by a blurred
wall goes back to the ground with it. On made-up sites with exact answers (`tools/MoleHill.ScanTruth`) it takes 56% of
building area for ground. A minimum cut over the surface takes 12% and finds the school, but also takes gardens held up
by walls; next, each cut piece is classified before the ground is filled. Still open: a building the ground filter takes for terrain (the school
in Vardalag) is not found, and courtyard roofs remain approximate.

1. **Find walls and roofs from the scan alone.** Keep steep faces from the original mesh before flattening the surface or filtering for roofs. Look for straight runs at multiple angles and check whether the same line persists at different heights above local ground. For clouds, check the original points where sampling permits. Take sections perpendicular to each run, then look for corners where the higher sides face the same interior. Use these groups alongside connected roof planes, eaves, ridges and gaps to propose separate buildings before testing roof fit. Two neighbours may share an orientation. A valley between connected wings may belong to one building. Keep a roof-only route for occluded walls and roofs flush with uphill terrain.
2. **Optionally match existing plan geometry.** Offer an explicit Rhino layer or object picker for closed outlines. Suggest a layer named `Bygningar` when present. Allow any name and no selection. Preview overlap in model coordinates, flag incompatible units or offsets and ignore invalid or unsupported shapes. Never silently transform the scan or the input layer.
3. **Use agreement to resolve ambiguity.** Two supported outlines in one raised region suggest a split. One outline may cover several houses or omit an extension. Treat the outline as a possible wall line and account for roof overhangs. Only scan evidence supplies heights. Preserve unmatched scan detections. A stale outline over empty ground cannot create a house, cut ground or impose a breakline.
4. **Fit and review each house.** Regularise the footprint, then fit the simplest roof that captures the main ridges and wings. Offer separate editable footprints and context solids. Preserve the evidence for uncertain splits and approximations. Explicit ground corrections remain independent of context output.

Raising the roof-face limit from 12 to 20 reduced approximate fits from 53 to 34 across 153 buildings. It changed no footprint or detection count. Measure missed, merged, falsely split and spurious houses independently from roof quality. Use manually reviewed site crops as the reference, never the same hint polygons used as input.

## What I found

I ran the [Core review tool](../tools/MoleHill.ScanReview/README.md) twice on the same Varðin harbour mesh with 999,999 triangles, its texture and building detection enabled. For the second run I changed only `IncludeAreaBoundaries` to false in a temporary copy of the runner. Kerb and paving edge detection stayed on. This is the effect of unticking **Paved and soft boundaries** under **Outputs**.

| Varðin, 0.5 m contour interval | Boundaries on | Boundaries off |
|---|---:|---:|
| Contours | 101 | 129 |
| Spots | 260 | 292 |
| Paving inputs | 29 closed outlines | 43 colour edges |
| Worst primary miss | 0.249 m | 0.268 m |
| Worst secondary miss | 0.499 m | No separate test |
| Recovery result | Met both targets | Stalled at one sample |

The checkbox changes the breaklines **and the test**. With outlines, the primary 0.25 m target covers smooth soft ground and the 0.50 m target covers paving and rough ground. Without outlines, one 0.25 m target applies across scored ground. The second run's single miss was about 18 mm over target. Comparing the two maxima as if they measured the same ground would be misleading.

Three places on the site explain why a successful recovery can still produce a poor starting point.

* **Harbour shed.** The filter filled 9.4% of the 2.16 ha ground footprint overall. A section through the shed shows an interpolated descent towards the shore. A designer needs to decide where the working platform ends and the drop begins. The roof fit cannot answer that.
* **Shoreline.** Both runs found 14 wall pairs, seven buildings and no kerb pairs. Wall candidate 6 has 5.43 m of observed rail and a 1.08 m mean step. The texture places it at the water's edge. Compare candidate 11 on the road bend. Both have 100% observed rail length. That tells us how much was traced, without establishing either one's identity. The scan footprint also extends into the water.
* **Paving.** The largest paved outline has 538 fitted pieces and 1,226 control points. The 55 non-duplicate paved and soft outlines together have 3,431 controls. A count of output curves hides the editing burden. The user should be able to select the edge of a drive independently of the road and yards it joins.

These are observations from one textured mesh. The [earlier site review](scan-terrain-output-review.md) also documents reconstruction fills on Vardalag and vegetation beside buildings on Grønalid. None of these runs supplies surveyed ground truth. The small unmeasured area reported by recovery and the much larger area interpolated by the ground filter describe different things.

## The proposed command

Keep one document-owned, modeless Rhino window beside a free viewport. Use a short row of views, a contextual inspector and a fixed action bar. A designer can revisit any view. A simple ground job can go straight from **Ground** to **Create terrain**.

### 1. Select the site

Pick a mesh or cloud. Show the footprint immediately, with model units, source density, colour and retained point classes. Offer **Use full scan**, **Draw boundary** and **Pick boundary**. Flag disconnected regions, sparse coverage and suspicious height ranges before the user spends time on a run. Let the user exclude water or an unreliable fringe. Never assume the lowest elevation is sea level.

Filter with a surrounding margin for context, then clip the result to the chosen site. Keep excluded cells out of interpolation anchors, area budgets and scoring. Show discarded islands explicitly. If the first version can only handle one connected site, offer a choice of island.

### 2. Check the ground

Start with a shaded surface. Toggle the original scan and an overlay showing where ground was inferred. Drag a section across the site to compare the scan top, ground anchors and the proposed surface. In Rhino allow arbitrary section directions, with a common vertical scale when comparing edits. Show differences as heights and areas in document units.

| Local action | Effect |
|---|---|
| **Keep ground** | Restore usable source heights inside a closed region, for example a terrace the filter removed. |
| **Remove object** | Drop the selected observations and refill from supported surroundings. Show the new inferred area. |
| **Exclude area** | Clip out water, survey gaps or unwanted context. Never silently fill it back in. |
| **Add breakline** | Use a trusted 3D curve to hold a crest or toe through an uncertain patch. |

Store these as reversible edits in model coordinates. Show affected regions on hover and provide **Undo edit**, **Disable** and **Reset region**. Exclusion wins. Conflicting restore/remove edits use the latest explicit action. Never restore a height where there is no observation. Flag conflicts with supplied ground classes and crossing breaklines. If a patch lacks anchors, show the unsupported area and offer exclusion or another source.

### 3. Review features only where useful

Run feature detection on demand. Group candidates by location and type. Prioritise items that affect the ground, then large unsupported spans and ambiguous fits. Zoom to one candidate, inspect its cross-section and accept, split, adjust or dismiss it. Allow a selection box and bulk decisions. Reviewing hundreds of suggestions individually should never be a prerequisite for creating terrain.

* **Walls and kerbs.** Select the top and toe as a pair. Show measured and bridged spans, drop and width. A dismissed wall leaves the underlying slope in place. Only accepted pairs shape the final terrain. Keep undecided pairs out by default.
* **Paving and roads.** Keep surface class, physical step and road identity separate. Colour can suggest an area. Require height evidence for a kerb. Split long edges at junctions, fit shared straight runs and arcs once, and derive closed zone loops from those runs. Suggest a road only where opposing edges, width and continuity support one. Leave drives and yards available as paving.
* **Buildings.** Offer footprints first and optional roof solids second. Show the measured fit and fallback per building. A bad roof should be skippable without losing the ground. Removing a building from the drawing leaves the ground underneath unchanged. Restoring its heights is a separate ground edit.
* **Uncoloured clouds.** Keep ground, sections, supplied classes and measured steps available. Explain which suggestions need colour. Keep empty bins and unsupported interpolations visible.

Give each feature three distinct decisions where applicable. **Show** affects the viewport, **Use in terrain** affects the build, and **Export** adds optional drawings. Required source geometry travels with the terrain automatically.

### 4. Create the terrain

| Choice | What drives the new terrain | What the designer edits |
|---|---|---|
| **Editable terrain** (proposed default) | Boundaries, 3D breaklines and sparse spots, with accepted wall and kerb pairs wired to the appropriate cards | Individual Rhino inputs and MoleHill cards |
| **Ground mesh** (current default) | A validated Exact TIN Mesh of the reviewed ground, incorporating accepted edges once | The source mesh and subsequent grading modifiers |
| **Export only** | No terrain created | A fresh grouped layer tree, preserving the existing workflow |

The mesh route skips contour recovery. Exact TIN ignores loose point and curve sources, so do not wire a second set of terrain drivers. A live terrain here means a normal MoleHill terrain linked to its created inputs. Editing the original scan would not automatically reinterpret the site. A saved, rerunnable scan recipe can follow once matching edits to changed sources is reliable.

The editable route previews the actual proposed modifier stack, including wall pairing and border trimming. Show a difference overlay against the reviewed surface, the worst misses with **Zoom to**, uncovered area, inferred area and source complexity. Distinguish a budget stop from a successful fit. Offer a return to Ground or an explicit choice to accept the displayed misses.

Create and select the terrain with one action. Reveal its Triangulate card, keep the scan intact and allow one Undo to restore the original document. Cancel creates nothing. A failed required write rolls back the new objects, terrain and layers together.

## What to build and what to reuse

1. **First usable version — ground through to grading.** Keep mesh/cloud capture and the Core ground filter. Separate the cleaned ground from optional feature fitting. Add site clipping, evidence masks, sections, reversible keep/remove/exclude regions and a direct mesh handoff. Start with explicit recomputation after edits. Prove that a designer can correct the harbour site, create a terrain and add a pad without generating any contours.
2. **Editable terrain and review.** Separate candidate detection from accepted breaklines. Cache immutable stage results against source, settings and edits. A contour interval change should reuse the ground. A roof detail change should only refit context. A wall decision must invalidate dependent ground shaping and recovery. Keep cancellation and stale-preview guards. Rebuild from the accepted inputs and report differences before commit.
3. **Better linework and context.** Introduce shared edge runs and junction editing. Compare controls per run, false wall detections and missed kerbs on labelled site crops. Add optional roofs, saved corrections and re-analysis after source changes. Require review when an old decision no longer matches its evidence.

Reuse [ScanTerrainPipeline](../src/MoleHill.Core/Scan/ScanTerrainPipeline.cs) in stages. Today wall and paving lines enter the reference before small-object cleanup and can protect heights from it. Merely hiding rejected curves at export would leave their effects behind. Keep ground evidence separate from the final mesh, including changes made by later cleanup. Keep all spatial edits and tests in Core.

Give the scan command its own review UI. Keep [Terrain to Curves](../guide/docs/commands/mhterraintocurves.md) focused on an existing surface. Reuse recovery, fitted geometry and output styles. The [terrain controller](../src/MoleHill.Rhino/Services/Controller/TerrainController.Terrains.cs) already offers `CreateTerrainFromTinMeshId` and `CreateTerrainFromSources`. Coordinate naming, source assignment, optional cards and Undo in one host transaction. Verify the resolved object IDs and layer roles instead of relying on matching terrain names.

## Acceptance checks

* On Grønalid, first run **without hints**. Near (85.1, −17.8) the 485 m² rejected region spans two apparent houses joined by vegetation. Check for two separately editable footprints. Near (53.6, −19.9), test the complex roof rejected despite 84% planar share. Include an attached wing and a tree-only region as negative controls for splitting and detection.
* A diagnostic sweep of steep faces at 2° intervals on those crops found two spatially separate 34°/126° corner pairs and a 15 m run with returns on the complex building. At (52.1, −63.7) roadside vegetation produced a 9 m run with a rise over 1.5 m in all 17 sections but no compatible long return. Use this case to check false positives. These observations describe candidate lines only. Verify footprint separation, overhang offsets and roof fit on independent crops before adopting thresholds.
* Repeat with matching, missing, shifted, outdated and merged building outlines. Compare against the same independently reviewed crops. No hints and an empty hint layer must give identical results.
* Move a drive edge and raise a terrace on the created terrain. Verify that the intended slope follows the edit, adjacent ground stays stable and there is no Exact TIN override. Changing contour annotation spacing must leave the terrain unchanged.

* On Varðin, exclude the water, inspect the shed in section, restore a terrace and undo the edit. Reject the shore rail, accept a road rail, then verify the rejected pair has no residual effect compared with a build that never included it.
* On Grønalid, fix a single car or shrub without changing supported heights outside the edit and its declared transition. On Vardalag, distinguish texture gap fills, object fills and uncovered output. Compare with independently marked examples before claiming better detection.
* On synthetic sloping, terraced and sparse classified clouds in metres and millimetres, verify physical equivalence, valid ground topology, preserved exclusions, no accidental interior openings and no fabricated measured evidence.
* For both handoffs, compare the final Rhino build to its preview, then edit a source, rebuild, save and reopen. Exercise Stop, Cancel, stale results, repeat names, failed writes and one Undo in a disposable Rhino. Verify that preview and optional drawing toggles leave the terrain identical.
* Record correction count, time to first usable terrain, heaviest editable run, missed area and worst signed deviation separately. Measure performance changes through the hosted validation lane after adding a scan fixture.

The accompanying local HTML concept illustrates sections, candidate decisions, handoff choices and the two actual Core runs. It uses the initial filtered grid for shading and sections. It does not modify Rhino or recompute geometry after a decision.
