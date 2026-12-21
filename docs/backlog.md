# Backlog

The separate [Rhino UI design backlog](ui-backlog.md) tracks approved Penpot
directions, open visual issues and the next UI review decisions.

Feature work that is agreed in principle but not scheduled. Ordered by tier, not by date. An item
leaves this file when it ships (the architecture doc and the folder `README.md` absorb it) or when it
is explicitly dropped (say so in the entry rather than deleting it).

Derived from a 2026-09-12 comparison against Civil 3D, Bentley OpenSite, Vectorworks Landmark and
Trimble Business Center. The framing question was *what do those tools have that MoleHill does not* —
so every entry below names both the reference feature and the MoleHill family it would join.

Expanded 2026-10-15 with selected artist-workflow ideas inspired by Blender, Gaea, VFX and architectural
visualisation, especially direct control, readable results and reuse between files.

## The test every entry has to pass

**This input obviously makes that output.** What this rules out is narrower than it first looks, and the
distinction is worth stating exactly, because two of the entries below turn on it.

**A modifier with no Rhino geometry input is itself the input.** Its parameters *are* the design — there
is nothing drawn in the document for the result to contradict, so it cannot drift from anything. Smooth,
Remesh, Retopo, Simplify (B6), crest rounding (B12) and angle-of-repose relaxation all sit here. That a
modifier reads the terrain and changes it everywhere is not a problem; that is what a modifier is. Judge
these on whether the result is good, not on whether the flow is intuitive.

**A modifier with geometry input takes that geometry as the design**, and parameters only modulate how
it is applied. A Grade Path's centreline at 42.30 puts the corridor top at 42.30, readable off the curve
before the build runs.

**The break is when the two mix** — when a modifier accepts drawn geometry as its design and then
derives or overrides part of that design from somewhere else, usually the terrain. Now the drawn thing
no longer says what will happen, and the user has to hold a second, invisible rule in their head to
predict the output. "Take this curve, but put the invert 0.3 m below existing ground" is the failure
case; so is "take this curve, but lift it where the fall is too flat".

The corollary is that for those mixed cases **help belongs upstream, in the curve.** That is already how
the product works: `mhDrapeCurve` puts a curve on the terrain, `mhSlopeCurve` / `mhSlopeCurveSection`
grade it, `mhOffsetFeature` offsets it preserving longitudinal grade, and `mhInspectCurve` reports
whether the result breaks a rule. A command that helps draw the curve, plus a rule that reports on it —
never a modifier that silently moves it.

---

## Accepted

### B1 + B2 — Watershed / catchment delineation and ponding — **shipped**

**Shipped 2026-09-13**, as **two** analyses over one shared Core routing: **Catchments** and **Ponding**,
sharing `DrainageAnalysisDefinition` and a pass-scoped `BasinGraphCache` — the arrangement Earthworks and
Cut / Fill already had. B2's entry wondered whether it should be one analysis with a depressions toggle;
two won, because the questions are asked separately. "Where does water go" draws forty polygons on a real
survey; "did I build a bathtub" usually draws nothing and is worth leaving on permanently, and forcing
the first to be on to get the second would make the check that catches errors the one people switch off.

Kept here only for the four places these entries were wrong, since each cost a rebuild to find:

- **"It wants the colour-ramp apparatus to tint basins"** (B1) — half right, and the wrong half is the
  interesting one. A ramp maps a position on a continuum, so near values read as near colours; a basin
  index is a *name*, and basin 4 is not more than basin 3. Catchments colour categorically from
  `CategoricalPalette` and the card declares no ramp row. Ponding *does* ramp, because ponded depth is a
  measurement — the distinction is the whole reason the two cards differ.
- **"The lowest saddle on its watershed rim"** (B2) — the spill is the lowest *lip*, which is not the
  lowest point of the catchment boundary. A depression's catchment runs up to the watershed divide and
  usually reaches the terrain edge far below the depression itself, so the naive reading is an order of
  magnitude low. It is a bottleneck path: the minimum over routes out of the maximum crossing along the
  route.
- **"Threshold on both impounded volume and depth"** (B2) — depth only, in `ModelLength`. `ParameterUnit`
  has no volume member, this product does not show unlabelled numbers, and depth is the figure a reader
  can actually judge: "50 mm standing water" means something where a cubic-metre threshold has to be
  re-derived per site. Catchment merging is a *share* of the terrain (`Percent`) for the same reason, and
  because a share is scale-free.
- **"Flat and near-flat regions are the hard part"** (B1) — right, but incomplete. Flat regions were
  tractable. The unforeseen difficulty was **cycles**: wherever water converges on a vertex, the two
  faces sharing that vertex's opposite edge each fall towards it and each leave through their shared
  edge, so face-to-face routing loops. That is the bottom of every valley and the low corner of every
  graded pad, not a rarity. Cycles are the same phenomenon as flat regions — a connected set of faces
  with no outlet among themselves — and go through the same spill routine.

See `docs/architecture.md` → "Analysis vs
annotation", and `src/MoleHill.Core/Analysis/README.md`.

Not done, and deliberately: nested or merged ponds (one spill level per depression), pond volume at a
*stated* level rather than at the spill, and catchment export for a downstream hydrology tool — the last
is the boundary this backlog draws, and wants B4's CSV writer (now shipped) rather than anything new here.

---

### B3 — Difference surface — **shipped**, on Cut / Fill rather than Earthworks

**Shipped 2026-09-12.** Kept here only to record the one place this entry was wrong, since the mistake is
easy to repeat: it was written as "an extension of the existing Earthworks analysis", listing a cut/fill
colour map as the first thing to add. That map already existed, as the separate **Cut / Fill** analysis —
which resolves the per-face delta and already pins zero through `RangeShape.SymmetricAboutZero`. Both
analyses derive from `ReferenceComparisonAnalysisDefinition`; Earthworks owns the *volumes*, Cut / Fill
owns the *delta*.

So the genuinely missing half was the drawn output, and it landed on Cut / Fill, which already holds the
field and the ramp:

- **Delta contours** at a stated depth, stepping out from zero both ways — "cut deeper than 1 m" as a
  line — on a `CutFillContours` layer role.
- **The balance line**, the same field at exactly zero, on its own `BalanceLine` role because it is a
  decision rather than a depth. Omitted where the delta never changes sign; a site that is all fill has
  no line where cut meets fill, and drawing one at the shallowest edge would invent a boundary.

The mechanism is a per-vertex field overload on `ContourGenerator` — elevation contouring is now that
same marching-triangles pass with the field left null. Unmapped vertices carry NaN and every face
touching one is skipped. See `docs/architecture.md` → "Analysis vs annotation".

**Not done, and deliberately:** major/minor layer separation for delta contours (elevation contours have
it; nobody has asked for it here), and delta contour *labels*.

---

### B4 — Volume and quantity reporting — **shipped**

**Shipped 2026-09-14**, as both outputs the entry asked for, over one assembled report:
`Core/Reporting` (`ReportDocument` / `ReportTable` / `ReportColumn` / `CsvWriter`) holds the form,
`Services/TerrainReportBuilder` fills it from the last build's summaries, and the two outputs only lay
it out — `mhExportTerrainReport` as CSV (right-click on the LandXML export button), and the new
**Report Table** annotation as text and rules on a `ReportTable` role. Neither computes a figure, so
they cannot disagree about a volume.

The entry's open question resolved as it leaned: the drawn table is an **annotation**. It describes the
terrain, its output is drawing, and being rebuilt with the terrain is the whole argument — a quantity on
a sheet must not be left over from a design two revisions ago.

Kept here only for the three things the entry did not foresee, each of which shaped the result:

- **It cannot run with the other annotations.** Its input is every *other* stage's output, and zones run
  *after* analyses and annotations — so a report built in the annotation stage draws the previous build's
  zone schedule, or nothing at all on a first build. It runs last, after scatter, and uncached: a correct
  cache key would have to fingerprint every stage's results, which costs more than the few hundred text
  entities it lays out.
- **"Every figure is unit-bearing" is a statement about the column, not the cell.** A cell reading
  `1250.00 m²` is a string no spreadsheet can sum, and a bare `1250` says nothing; the unit belongs in the
  heading, which fixes both and is also what the drawn table wants. And there are two slope units in play,
  not one: the drawn table carries its own, because a drawing's unit belongs to the document, while the
  CSV follows the per-user `SlopeUnitPreference`, because an export is something you read.
- **The hard part is what the report declines to say.** A quantity nothing measured is blank, never zero
  — in a quantity report a zero is a claim, and "no ponding analysis is switched on" must not read as
  "the terrain holds no water". Sections that measured nothing are dropped rather than printed as empty
  headings, and the zone totals row sums only the zones that were actually measured and says so.

See `docs/architecture.md` → "Rhino: quantity reporting" and `src/MoleHill.Core/Reporting/README.md`.

**Not done, and deliberately:** a per-pond and per-catchment schedule (the drainage analyses summarize to
totals today, and a row per pond needs them to keep per-feature results), cost rates against quantities,
and page-fitting the drawn table — it is one column block, and splitting it across sheets is Rhino's
layout job, not the terrain's.

---

### B6 — Surface simplification with a stated error bound

**Delivered 2026-09-14.** The Rhino modifier now provides constraint-preserving maximum-deviation,
target-count and retain-percentage modes, backed by exact surface-overlay verification and honest
fallback diagnostics. Automated, scale and disposable-Rhino validation were completed; only larger release-characterization timings
remain open. The existing point reducer remains a separate Toposolid export implementation.

**Reference:** Civil 3D's surface simplification (point and edge decimation, to a percentage or to a
maximum change in elevation). The prerequisite for using real survey or LiDAR data at all.

**What MoleHill has:** the algorithm, in the wrong place. `Core/Interop/ToposolidPointReducer` already
does error-driven reduction — spatial extrema, then iterative insertion of the largest measured
reconstruction error until a tolerance or point cap is met — but it exists only to serve the Revit
Toposolid export path.

**Where it fits:** promote it to a **modifier**, early in the stack (it is input conditioning, like
Triangulate's boundary pre-filter). Parameters: mode (max vertical deviation / target point count /
percentage) and the active mode's value. Boundary and effective persistent constraints are always
protected; there is no exemption switch.

**Shape:** mostly a lift-and-generalise of the existing reducer, plus the modifier descriptor and
schema rows. The real work is the constraint interaction, below.

**Notes:**

- **Constraints must be exempt from reduction.** Breaklines, wall rails, grade-path road edges and the
  boundary are the terrain's meaning; decimating them is a bug, not a simplification. The persistent
  hard-constraint stack already knows which vertices those are.
- "Reduce a 2 M-point import to 50 k within a stated vertical tolerance" is the target use case, so the
  numbers matter — this wants a benchmark alongside `mhBenchmarkLargeTin`.
- Pairs with a future LAS/CSV import (see Candidates). That item is much less attractive without this
  one, and this one is useful on its own for GeoTIFF-derived terrain today.

---

### B7 — Grasshopper terrain workflow redesign

**In progress.** The live reference/contract foundation, terrain-aware Grade Pad and bracketed balance
helper are implemented. Since 2026-10-05 the Revit step is compiled: Write/Inspect Toposolids in
`MoleHill.Revit.gha` replace the pasted Python adapters (one wire from Prepare Toposolid; hidden outside
Revit; unverified in a Revit host). Disposable Rhino 8/Grasshopper validation covers independent bindings,
rename and panel-selection stability, `.gh` save/reopen, frozen lifecycle, failed-status holding,
and native `.3dm` source reopen. Full scope, remaining modifier/zone/Revit/usability phases,
legacy `.gh` component/wire upgrade by direct deserialization (the normal `GH_DocumentIO.Open` path
still stalls in automation), and other
acceptance checks are in
[the Grasshopper redesign plan](grasshopper-redesign-plan.md).
The plan's delivery-gate audit records which phase evidence is complete and which acceptance fixtures
remain.

Make the Grasshopper surface usable as a coherent terrain-design environment:

1. Robust, live terrain references in multi-terrain documents: select by readable name and retain
   stable identity through renames and panel selection changes.
2. Modifier-to-component parity with consistent terrain data, constraints, units, and diagnostics.
3. Dependable zones through GH editing, branching, partitioning, and export.
4. Verified, approachable Rhino.Inside.Revit workflows.
5. Icon and naming parity with native MoleHill.
6. Exploratory grading and cut/fill balancing, with outputs that let users reproduce a chosen design.

The main workflow is **minimal Rhino terrain → live/frozen snapshot → GH modifiers → chosen result**.
To return, users bake the successful inputs and manually recreate the native modifier, or bake the mesh
and use **Exact TIN Mesh** as a geometry checkpoint. The latter does not restore modifier history or
semantic constraint/zone data. Neither stack-to-graph nor graph-to-stack conversion is in scope.

Begin with a complete reference → Grade Pad → volume comparison
→ chosen-input workflow, then broaden coverage. B10's swale mode provides a subsequent exploration case.

B7 is an umbrella; each sub-item closes on its own evidence (see the plan's delivery sequence and
decisions D1–D14):

- **B7a — Reference, contracts, first workflow** (phases 1–2): `MoleHill.Interop` bridge, bound/follow
  reference with stale-while-rebuilding status and content fingerprint, in-place component upgrades
  (Terrain-or-Mesh inputs, Terrain output casting to Mesh), terrain-aware Grade Pad, volume comparison,
  bracketed-bisection balance helper.
- **B7b — Modifier coverage** (phase 3): remaining parity-matrix entries. Retopo terminal; Sculpt stays
  Rhino-only.
- **B7c — Zones** (phase 4): full zone workflow through editing, branching and partitioning. The
  native boundary-priority comparator now lives in Core; GH still needs the full zone semantics and
  must use that resolver before matched multi-zone acceptance.
- **B7d — Rhino.Inside.Revit preparation** (phase 4): configured example `.gh` files with the Python
  adapters pre-wired, labelled unverified in Revit. Revit-host verification is descoped.
- **B7e — Usability and release** (phase 5): icons, discovery, previews, performance, examples. Native
  artwork is embedded for the new modifier routes and a validated two-branch Snapshot example ships;
  final release review and representative modifier examples remain.

---

### B8 — Boundary roles

**Implemented.** Triangulate now exposes multi-source Outer, Hide, Show, and Data Clip rows. Data Clip
clips raw inputs exactly; the other roles conform and trim both final and baseline meshes after the
modifier stack, before analyses, zones, preview, and bake. Legacy Boundary references migrate to Outer.

**Reference:** Civil 3D's boundary types — outer, hide, show, data clip — and Blender's Mask modifier.

**Previous state:** one kind of boundary did three jobs at once. Triangulate's Boundary was a
work-region pre-filter and an explicit constraint loop, with border peeling as a separate mechanism.
Those different intentions were fused into one control, which is why "hide this region" had no answer.

**Where it fits:** not a new family — a **role on the boundary input**, the same move `LayerRole` made
for output. Proposed roles:

- **Outer** — the terrain's extent. What the current boundary means when it constrains.
- **Hide** — the region is not drawn and not part of the surface, but the input data underneath is
  kept. The "a building sits here" and "grey out the neighbour's land" cases, and categorically
  different from deleting the input.
- **Show** — a region punched back through a Hide.
- **Data clip** — discard input *before* triangulation, for speed, with no effect on meaning. This is
  precisely what the work-region pre-filter already does, currently indistinguishable from Outer.

**Why it is worth doing properly:** holes, masks, the work region and peeling stop being four unrelated
features and become one concept with a role, which is the same simplification that made output routing
tractable. It also unblocks the masking need without adding a mask.

**Notes:** Hide has to decide whether hidden faces are absent from analyses and volumes or merely not
drawn. Almost certainly absent — a hidden region is not part of the surface — but that makes it a build
concern, not a display one, and the answer must be the same for earthworks, zones and bake.

---

### B9 — "Project To" modifier (conform to a target) — **shipped**

**Shipped 2026-09-14.** The card accepts exactly one Rhino mesh or one other MoleHill terrain, then
Strength, optional Boundaries, and an inward Feather distance. No boundary means the whole overlapping
XY footprint. Multiple closed loops use even-odd nesting, which gives donut holes without a separate
hole input; the same contained feather applies around outer and hole rims. Missing target coverage keeps
the incoming terrain unchanged. Terrain targets fingerprint their final mesh, update dependants, and
cannot be selected where that would introduce a projection cycle.

**Reference:** Blender's Shrinkwrap, and Civil 3D's Paste Surface as the strength-1 special case.

**Naming:** **Project To**, not Shrinkwrap. Rhino 8 already uses `ShrinkWrap` for hull-mesh creation;
Project To says that this operation is a World-Z projection toward another terrain surface.

**What it does:** pull the terrain onto a **target** — another terrain or a mesh — with a
**strength** of 0–1, limited to a **boundary** region, feathered over a falloff distance. Strength 1
inside a boundary is Paste Surface. Strength 0.4 is a partial blend. A narrow feathered ring along the
site edge is a tie-in to existing conditions, which is the case that comes up constantly and currently
has no answer at all.

**Where it fits:** a **modifier**, mid-stack (after grading, before finishing).

**Why 2.5D makes it easy:** the projection direction is always world Z, so none of Blender's
nearest-surface-point / normal-direction ambiguity applies — it is a height lookup and a lerp.
`MeshHeightProjector` is already the fast XY→Z lookup, and the target/strength/boundary/falloff
vocabulary is the one `SculptConstraintMask` established.

The Rhino-mesh target uses ordinary source tracking. A MoleHill-terrain target reads its latest final
mesh directly and participates in dependent rebuild scheduling.

---

### B10 — Swale / ditch — **shipped**, as the Grade Line modifier

**Shipped 2026-09-16, and not in the shape this entry first proposed.** It was scoped as a *mode on
Grade Path*; it ships instead as a sibling modifier, **Grade Line**, which is the corridor grader run at
width zero. The reasoning: a swale is not the only thing a width-less corridor is good for. A crest, a
toe, a bench edge, a wall rail and a ditch invert are all the same geometry — a drawn line at an
authored elevation with ground battering away from it — so the general form earns its own card, and the
swale is what you get when both sides cut.

**What ships:**

- **Grade Line** (`kind: "grade-line"`), a modifier and a matching Grasshopper component. Design lines
  in, the curve's Z is the finished elevation, batters run to daylight.
- **Per-side cut and fill slopes** — four optional overrides behind an *Asymmetric Sides* toggle. This
  is the entry's "optional asymmetric left/right side slopes", generalised: each side gets its own cut
  *and* fill, so a ditch with a steep backslope and a flat foreslope is four numbers on one card.
- **A grading mode on Retaining Wall**, using the same core: each rail batters away from its partner,
  so a wall can daylight into the bank above and the fill below without a second modifier.

**The V-swale is Grade Line with both sides cut.** The trapezoidal case — a flat invert width — stays
Grade Path with a small width, which it already did; no relabelling of Cut Slope / Fill Slope was
needed, because in the line form the two sides are named directly.

**There is no per-side enable, and that is deliberate.** A line at an authored elevation is a
discontinuity: if one side got no batter, its faces would run from that elevation straight to whatever
existing vertices were nearest — an uncontrolled slope, not untouched ground. So both sides always
resolve and the control is the slope each leaves at. "This side needs no grading" is a measurement, not
a switch: where the terrain already meets the line the batter builder reports `Flat` and emits nothing,
which is also what makes stacked Grade Lines on `mhOffsetFeature` offsets compose into a compound
cross-section.

**Both original rejections stand, and the shipped feature honours them:**

- **No invert authored relative to existing ground.** The curve's Z is the design, full stop. The help
  belongs upstream in the curve — `mhDrapeCurve`, `mhSlopeCurve` / `mhSlopeCurveSection`,
  `mhOffsetFeature`.
- **Minimum longitudinal fall is reported, not enforced.** Nothing lifts an invert to fix its fall.
  `mhInspectCurve`'s Off/Report/Warn rules are still where a minimum-grade check belongs, and B2's
  ponding analysis catches it on the built surface.

Pairs directly with B1/B2 — the point of a swale is where the water goes, and the drainage analyses are
what prove it works.

---

### B11 — Survey field codes to breaklines

**Reference:** Civil 3D description keys and figure-prefix databases.

**Not general point import.** Rhino already imports point files and LAS/LAZ point clouds, and those
points feed a terrain like any other points — a MoleHill CSV reader would duplicate the host for no
gain. What Rhino does not do is read the **code** on a surveyed point (`EP`, `TC`, `TOE`, `CL`…) and
turn coded runs into breaklines, which is the step that otherwise means re-drawing the surveyor's
linework by hand.

**Shipped 2026-09-17** — `mhImportSurveyPoints` reads a coded survey file into figures on named layers,
`mhEditFieldCodes` edits the per-user code table, and the two share one Document-toolbar button. Still open: the two Eto dialogs and the toolbar button are unverified in a
real installed build, because a worktree copy of the plugin shares its GUID with the installed one and
cannot be loaded alongside it.

**Scope:** a CSV/point reader that carries codes through (column mapping for PNEZD/ENZ, delimiter,
units), a user-editable code table mapping codes to breakline / contour / boundary / spot roles, and
run-ordering rules (figure-number suffixes, start/end markers, the `-` continuation convention, arc and
close flags — all four in v1). Output is ordinary Rhino curves and points on named layers.

**Notes:**

- It is an input-preparation **command** (`mhImportSurveyPoints`), a sibling of
  `mhValidateTerrainInputs` and `mhDrapeCurve`, not a modifier. `mhEditFieldCodes` is its right-click
  variant, so it shares the toolbar button rather than taking one of its own.
- Code conventions are office- and surveyor-specific, so the code table must be user-editable and
  persistable, in the same spirit as the layer templates — but **per-user in AppData only**, with no
  document-embedded copy. Layer templates need one because a document must *draw* consistently for the
  next person; a code table is consumed once at import and leaves ordinary curves behind.
- **This entry was ambiguous where it mattered.** It said output is "assigned to the terrain as sources"
  and also that the command "does not mutate a terrain definition". Those reconcile exactly one way:
  each code rule names a destination **layer**, and the user assigns that layer through the ordinary
  source editor — `SourceReferenceSet` already carries `LayerPaths`. That also makes a revised survey a
  re-import rather than a reassignment.
- **PNEZD is not XYZ.** Northing is Y and Easting is X, so the first two coordinate columns are swapped
  against the obvious reading, and a mis-mapped file yields a silently transposed terrain that parses
  cleanly and that no test can catch. The import dialog must preview parsed rows, not just offer a
  format dropdown.
- **Project base versus real world is a third of this feature, not a line of it.** A survey arrives in
  real-world coordinates and the document usually is not. Three separate answers: horizontal placement
  goes through `DocumentCommandService.ResolveProjectBase` (**not** straight to `TryGetTransform`, or a
  document holding a legacy `FOTM`/`Georef` CPlane imports silently offset by the whole site
  translation); with no base saved and coordinates far from origin the import offers to set a base at
  the survey centroid rather than dropping a UTM point cloud into a tolerance-sensitive pipeline; and
  **vertical datum is an offset on the import dialog**, because the project base is XY-only on purpose
  (`TryValidateProjectBasePlane` rejects a non-zero origin Z) and a datum belongs to the *delivery*
  rather than the site — two surveys on two datums can land in one document. Making the project base a
  full 3D datum is a separate entry if it is ever wanted; it would touch validation, legacy migration,
  LandXML export, GeoTIFF import and every saved document.
- Still sits below B6 for the raw-point-volume case.

---

### B12 — Crest and toe rounding, as a Smooth mode

**Reconfirmed 2026-10-02** as a wanted terrain-shaping feature.

**Reference:** Blender's Bevel, applied to creases rather than to edges of a solid.

**What it is:** grading produces razor-sharp batter crests and toes; real ground does not. Round creases
sharper than a threshold dihedral angle by a stated radius, so graded terrain reads as landform instead
of CAD. None of the civil packages do this.

**Where it fits:** **a mode on the existing Smooth modifier**, not a new modifier. Smooth today is a
global Laplacian with no notion of where the creases are, which is precisely the thing this mode adds —
same modifier, same card, same place in the stack, with a mode switch between "smooth everything" and
"soften the creases". That keeps the stack from growing a near-duplicate entry and makes the
relationship legible: both are softening operations, differing in what they target.

**Shape:** `FeaturePolylineGraph` already extracts boundary ∪ creases at a crease angle for the
isotropic remesher, so crease detection exists. The new work is the rounding profile itself — displace
vertices within the radius toward a fitted arc across the crease — and it wants enough mesh resolution
to round into, so it inherits Smooth's existing "remesh first" regularity warning.

**Notes:** must **not** round constraint creases. A retaining wall top, a road edge and a kerb are sharp
on purpose, and the persistent hard-constraint stack already identifies them. A rounded wall top would
be an obvious bug, so this exclusion is part of the first implementation, not a refinement.

**Plan, agreed 2026-10-15** (supersedes the note above where they differ):

- **Profile: a parabolic vertical curve of horizontal length L across each crease**, the road designer's
  answer to a grade change. A crease whose grade changes by κ moves a point at plan distance d from it by
  κ·(L/2 − d)² / 2L: κL/8 on the crease, nothing at L/2. That is exactly a box blur of width L across
  the kink, so bands of neighbouring creases (a short batter's crest and toe) add up correctly into an
  S-curve. Crests only drop, toes only rise, plan never moves, and detail inside the band rides on top.
  Built as a line integral of κ along the creases against a radial kernel whose every line projection
  is that box, so bends and pad corners round continuously and no fold is counted twice (summing each
  chain's nearest point counted a pad corner up to 4×).
- **The control is a length, not a radius.** It reads in plan, and a radius is ill-defined across
  unequal grades. `RoundingLength` is `[ModelLength]`; `CreaseAngle` is a true dihedral angle
  (`ParameterUnit.Degrees`), defaulting low (10°) because a 1:3 batter meets level ground at only 18°.
- **The constraint exclusion is loosened.** Constraint creases (pad edges included) round like any
  other; what must stay sharp is named with the card's **Protect** curves, which in this mode keep their
  creases sharp. Wall faces (≥70°) are never touched — walls are never buried — and the offset fades to
  zero over L/2 approaching Protect curves, walls, the mesh border and the card's boundaries, so nothing
  steps where rounding stops.
- **Resolution is handled, not just reported:** triangles in the band that are coarser than L/4 are
  midpoint-split first (`LocalMeshRefiner` with a whole-triangle gate), so a pad top meshed from its
  outline alone does not sink whole. A wall face never asks for a split, though one sharing a split
  edge is bisected to stay conforming; its height never changes. Previews skip the split (final builds
  do it), and it is refused with a diagnostic when the band would need over 500k vertices. (A chamfer is
  still reported if any remains.)
- **Grasshopper parity is deferred** to B7b's parity matrix.

---

### B13 — Gradient compliance analysis, against a settable standard

**In progress. Stage 1 landed 2026-09-27:** the level-area check, the rule set stored in full on the
definition, the Standard dropdown with "(modified)" provenance, inheriting the document's standard on a
new card, categorical preview, the card summary and a report section. **Live-verified 2026-09-27** in a
disposable Rhino 8 slot on a 1:100 and a 1:30 landing: the areas and colours were exact, and the card
rows, Add Analysis inheritance, save/reload, the drawn report table and rebuild-on-curve-move all worked.
Presets shipped: ADA 2010 and Approved Document M Vol 2, both
checked against the published text. DIN 18040 and AS 1428.1 are paywalled, so they are not presets yet.
Still open from stage 1: the user library in AppData (export/import JSON). **The *Edit…* rule-table
dialog is dropped (2026-09-28):** every other setting in the product is edited in place on its card, and
a dialog would be the one place a standard is edited out of sight of the terrain it governs. The only
rule that was not editable inline, the ramp going table, is now rows on the card (2026-09-28): a gradient
and a going per row, added and removed in place, plus Interpolate once there are two rows. Live-verified
the same day by clicking the card's own buttons: add copies the steepest row and marks the standard
modified, delete removes the right stored row though rows display gentlest first and clears the mark, and
an emptied table reads "No limit".

**Stage 2 landed 2026-09-27, live-verified 2026-09-28** on a 1:15 plane in a disposable Rhino slot: a route straight uphill reads as ramp, one along the contour fails on cross slope, and a landing on it takes the level-area verdict, all at exact areas: routes with a corridor width.
The footprint-averaged gradient is split against the nearest route segment into running and cross slope.
Running slope is classed walk / ramp / fail against two limits, and cross slope against its own limit.
Where a level area overlaps a route, the level area's verdict wins. Ramps preview blue: allowed, but not
a walk. Both presets gained verified route limits (ADA §403.3, §405.2; ADM §1.13(c), Table 1). The
general band table (N bands with run length and rise) is deferred to stage 3, where length is measured.

**Stage 3 landed 2026-09-28, live-verified the same day** (the live run caught detected landings creeping up the ramp and under-reading its rise by 22 mm, fixed by measuring rise between the landings' levels): runs along routes, with landings
**detected** as level stretches of at least the minimum length (the owner chose detection over drawn
landings). Walk and ramp runs are checked for rise, and ramps for going against a per-gradient table,
interpolated as Approved Document M allows. The presets gained verified figures: ADA §405.6 760 mm rise
and §405.7.3 1525 mm landings; ADM §1.13(c) 500 mm walk rise, §1.26(c) 500 mm flight rise, Table 1
goings and §1.26(i) 1.5 m landings. Failing runs colour their whole corridor stretch and detected
landings show teal. Rule-set lengths carry a metres-to-model factor, so presets land correctly in any
document unit. The going table is edited as rows on the card (see above). Not done:
separate head/foot landing length (ADM §1.26(h), 1.2 m), and total-rise limits (ADM §1.26(d), 2 m).

**Reference:** none of the civil packages has a real equivalent. The nearest thing in MoleHill is
`mhInspectCurve`'s Off/Report/Warn rules, which apply the same idea to a single curve.

**What it is:** accessibility gradient rules checked over the built surface and reported as pass / ramp /
fail. The rules vary by country and must be settable per project.

**Why it is not a slope analysis with a threshold.** Slope analysis measures the *steepest* gradient of a
face, in whatever direction it falls. Accessibility rules are *directional* and differ by direction:
running slope along the line of travel, and cross slope perpendicular to it. A threshold is wrong both
ways:

- It **misses failures**. A path at 1% running and 3% cross has a fall-line gradient of about 3.2%. That
  passes a 5% threshold, but the cross slope, which is what tips a wheelchair, fails.
- It **flags good design**. A correct 1:12 ramp with a flat cross slope reads red against a 5% threshold.
- **Some rules are not per-face at all.** "Too much rise without a landing" and "landing too short" exist
  only along a route.
- **Per-face slope overreports on a TIN.** One sliver triangle trips the threshold, whereas the rules are
  measured over a length. The check averages over a stated footprint.

Only the **level-area** case (landings, turning spaces, plazas: "this slope or less in every direction")
really is a thresholded slope, and it is the first stage below.

**Where it fits:** an **analysis**. It measures the terrain and moves nothing. Its route input only says
which direction to measure in, so it passes the test at the top of this file.

**Inputs:**

- **Routes:** curves from the ordinary source picker, plus a width. Grade Path centrelines and widths
  can be picked up automatically too, since those usually *are* the accessible routes.
- **Level areas:** closed boundary curves, with no direction.

**Core:** step along each route at a set interval. At each station, average the terrain gradient over the
footprint and split it into running and cross components against the curve tangent. Classify each
station into the gentlest gradient band it fits, or fail it. Then merge stations into runs, total the
rise per run, and check run length, rise and landing length against that band.

**Output:**

- **Categorical preview** over the route corridors and level areas: pass / ramp / fail. Categorical like
  Catchments rather than a colour ramp, because the classes are verdicts, not measurements.
- **Callouts** on failing stretches, e.g. "cross 3.1%, ch 12.0–18.5".
- **A terrain summary** for B4's report: compliant length, ramp length and failure count. Values that
  were not measured stay nullable, and the fields must be added to `CloneAnalysis`.

**The standard is data, not code.** A **rule set** carries every limit, and it is shaped for the most
complex standard, not the simplest one. ADA has one ramp limit plus a maximum rise per run. Approved
Document M ties the permitted going length to the gradient and interpolates between the listed values.
DIN 18040 and AS 1428.1 split walkway and ramp tiers, each with its own cross-slope and landing rules.
One model covers all of these:

```
RuleSet
  Name, Source (the clause each limit comes from)
  Gradient bands: { max running slope, max run length?, max rise?, label ("Walk", "Ramp") }
    + interpolate between bands (on/off)
  Cross slope: max, per band or single
  Landings: min length, max slope in any direction
  Level areas: max slope in any direction
  Measurement length (averaging footprint)
  Each rule: Off / Report / Warn
```

Nothing in the analysis is specific to any one country.

**Setting it:**

- **Card:** a *Standard* dropdown with built-in presets, the user's saved rule sets and "Custom". Every
  limit is a row on the card, edited in place; there is no separate editor dialog (see the stage 1 note
  above). Every slope is read and shown through `SlopeInput`.
- **The definition stores a full copy of the rules**, not a preset name, with "based on ADA 2010 ·
  modified" provenance. This departs from `mhInspectCurve`, whose thresholds are per-user, and it is
  deliberate. Which standard applies is a fact about the project: the next person to open the file must
  get the same verdict, and a plugin update that corrects a preset must not silently change the verdict on
  an old project.
- **User library** in AppData, exportable and importable as JSON so an office can share its rule sets. It
  follows the layer-template pattern of a per-user library plus a document-embedded copy.
- **Project default:** a new card takes the standard used last in the document, so the country is set
  once per project.

**Presets:** ADA, Approved Document M, DIN 18040 and AS 1428.1 to start, each citing its clause. **Every
number is verified against the published text before it ships.** A wrong built-in compliance preset is
worse than none, and for countries with no preset the user duplicates the nearest one and edits it.

**Staging:** each stage is useful on its own.

1. Level areas, plus the rule-set model and its storage (one level-area limit is enough at first).
2. Routes: running and cross slope per station, then gradient bands.
3. Runs and landings: rise and length accumulation, band-dependent going limits and interpolation.

**Notes:** the rule-set storage and editor dialog are the larger part of the work, not the geometry.
Curve inputs on an analysis card already exist (`SourceReferenceSet`, as used by the Cut / Fill boundary
and the Waterflow sources), so routes and level areas reuse that; only the width is new.

---

### B14 — Paint where a modifier applies

**Accepted 2026-10-02; not scheduled.** Paint an editable influence mask on the terrain to control
where a modifier acts. Start with Smooth: full influence where painted, none outside, and a soft
transition at the edge. Brush radius and strength, erase, soften and invert make the region adjustable
without drawing a precise boundary curve for every local edit.

The mask is authored input, visible as a viewport overlay and saved with the modifier. Users must be
able to inspect and revise it after reopening the document. Painting changes the mask; the modifier's
existing parameters still describe what happens within it. Existing breakline and Protect behavior
must remain respected. Define how the mask combines with existing boundaries before implementation.

Keep the interaction consistent with Sculpt and Rhino's undo workflow. This extends where an operation
applies; grab-and-pull terrain shaping already belongs to Sculpt. Start with one useful modifier and
prove that its mask remains attached to the intended region through terrain edits and remeshing before
extending support. Compatibility with other modifiers needs an explicit decision per operation.

**2026-10-15 follow-up:** still of interest, but mask visibility and the tool's WYSIWYG focus are the
main concerns. The affected region and feather must remain easy to inspect; drawn boundaries should
remain a clear alternative. Resolve that interaction before expanding the painting workflow.

---

### B15 — Reusable terrain recipes between files

**Selected 2026-10-15; not scheduled.** Save and reapply a useful modifier setup as a named preset,
with a few meaningful controls and access to the underlying stack. Rebind document-specific geometry
when applying it in another file, preserve real-world sizes across document units, and identify any
external dependencies. Inspiration: Blender asset libraries and reusable VFX setups.

**Partly shipped 2026-11-23** (branch `ui-structure`): Import / Export Terrain Definition in the panel's
terrain menu moves a whole terrain between files as a `.mhterrain` file. Assigned layer paths travel,
picked objects and links to other terrains do not, lengths convert to the document's units, and an
import preview lists the layers to reassign. Still open: named presets of a partial stack, a few exposed
controls, and rebinding sources as part of applying one.

---

### B16 — Scatter presets using the user's own blocks

**Selected 2026-10-15; not scheduled.** Save block mixes, weights, spacing, filters and variation for
reuse between files. Prefer this simpler scope to a habitat simulation; MoleHill supplies no blocks.
Explore settings-only presets with assignable asset slots and portable presets carrying the user's
selected block definitions and dependencies. Import or explicitly remap assets in the receiving file
so a moved source file or an unrelated block with the same name cannot silently change the result.
Inspiration: personal asset libraries and Rhino's embedded/linked block workflows.

---

### B17 — Curvature and landform analysis — **shipped**

**Shipped 2026-10-16** as the Curvature analysis: Landforms (Convex / Planar / Concave from mean
curvature; an eight-class set was dropped in review as too many) or a continuous Curvature value (mean,
profile, plan) on the ramp, with a Landform Size and a Flatness Tolerance (height off flat across one
landform size, so the threshold scales with the size). The 5 m default read a broad 8 m mound as Planar,
so Landform Size now defaults to Auto (a tenth of the plan's shorter side, shown greyed in the box) — resolved
2026-10-16.

**Selected 2026-10-15.** Colour convex shoulders, concave hollows, ridges and valleys,
with a feature-size control that distinguishes broad landforms from small surface detail. Add this
to the analysis family using its existing colour-ramp and legend workflow. Inspiration: Gaea and
Houdini terrain-feature analysis.

---

### B18 — Image and noise displacement — **shipped**

**Shipped 2026-10-16** as the Displace modifier: world-XY Perlin noise or a heightmap image, an optional
drawn Mapping rectangle (start point = image bottom-left) placing the image, boundaries with feather,
hard constraints and walls held, contours not held (they are initial input). The undersampling warning
now asks for 16 samples across the tile, not half a pixel, and keeps its Remesh advice within a 2M-face budget —
resolved 2026-10-16.

**Selected 2026-10-15.** Add controlled vertical offsets to the incoming terrain from
an image or procedural noise. Start with real-world texture size, displacement height, rotation and a
neutral image value, with visible mapping geometry and drawn application regions plus feathering.
Painted masks remain an option subject to B14's visibility concerns. This modifies existing ground;
the GeoTIFF DEM input supplies absolute source elevations. Inspiration: Blender's Displace modifier.

---

### B19 — Shape-preserving smoothing

**Selected 2026-10-15; not scheduled.** A Smooth mode that removes small bumps while retaining the
broad mound, ridge or valley. A feature-size control defines unwanted roughness, with shape retention
keeping the larger landform readable. Inspiration: Blender's Surface Smooth and shape-preservation
controls. Distinct from B12's targeted crest/toe rounding.

---

### B20 — Landform sharpening

**Selected 2026-10-15; not scheduled.** Strengthen shoulders, ridges and valley bottoms that have become
soft through interpolation or repeated editing. Explore curvature-based sharpening as a counterpart to
Smooth, with a readable feature scale and bounded effect that preserves valid 2.5D ground. Inspiration:
Blender's sharpening/detail filters and terrain-processing workflows.

---

### B21 — Suggested routes between picked points — **shipped**

**Follow-up 2026-10-16** (user report): on rolling ground the defaults gave sub-metre segments and corners
of 0.1–2 m under a 10 m minimum radius, the number dots sat under other routes, and a route read 17.6% in
Inspect. Fixed: radius is a requirement (consolidate within 5%, then give every corner room at any cost),
profile thinned to 0.1 m, automatic cell = span/200, numbers drawn last and spread along the routes, and
Inspect writes grades in the slope unit (the 17.6% is tan 10°: a degree limit read as percent — the likely
cause, confirmed by the user). `RouteHillySiteTests` holds the case. Live-tested 2026-10-16 in a disposable
Rhino on the same hilly site: every corner 10.00 m, Inspect agrees with the readout (+10.00° where it used to
read 17.6%), 157–203 control points per 300 m route instead of 439–551, numbers drawn on top in larger dots.

**Second follow-up 2026-10-16** (user file, a climb needing ~1.8x the straight distance at 10%): the routes
zig-zagged in ~3 m legs and rounding left 34–74 corners sharp. The search now carries the arrival heading and
prices a turn at 2R·tan(θ/2); a leg straightened too short for its climb is re-straightened held to the
length it needs (and `MakeRoom` respects that floor) before falling back to the grid path. On the user's
ground: wide switchbacks, two routes with every corner at 10 m, the third with 7 tight corners at its far
hairpins. `RouteSwitchbackTests` holds it (it fails at a 2.8 m median leg without the turn cost).

**Third follow-up 2026-10-16**: the user scored their hand-drawn road against the suggestions and asked for
a complexity measure ("grade breaks, total turning and control points as a number"). Added `RouteComplexity`
(curvature change x reference radius + grade change / limit; control points and straight-piece counts were
rejected as representation-dependent) in the readout and user text, and a `Simplicity` option (default 2)
that widens the turn radius, the rounding radius and the profile tolerance. The user's road is a reference
for the kind of curve wanted, not a target. Still open: ranking alternatives by anything but search cost,
and building arcs as single spans so control points drop too. The number dots were still covered by the
route lines (Rhino paints thick lines after dots within one display channel); lines now draw in DrawForeground
and numbers in DrawOverlay, verified live over a MoleHill terrain preview.

**Shipped 2026-10-16** as `mhSuggestRoute`: A* over a sampled height grid with a hard max grade, distance /
steepness / earthworks weights, up to three distinct alternatives, a grade-limited profile, a minimum plan
radius and a Layer option. Short straightened segments left 9–11 corners under the
10 m radius; the plan is now simplified to make room first (1, 0 and 0 left on the live site, each explained) —
resolved 2026-10-16.

**Selected 2026-10-15.** Suggest alternative paths between picked points, trading off
distance, steepness and estimated earthworks. Output ordinary editable Rhino curves for inspection
and refinement before assignment to Grade Path. This is an upstream curve-generation workflow: the
grading modifier continues to follow its authored geometry. Inspiration: least-cost terrain routing
and civil alignment exploration.

---

### B22 — Drape Curve robustness and a section variant — **shipped**

**Shipped 2026-10-16** (unreleased). `mhDrapeCurve` takes any number of meshes and surfaces with `Hit` =
Top/Lowest and `Miss` = Split/Bridge/KeepZ; a split ends on the terrain's edge (bisected), polyline corners
are stations, every curve is reported and the good ones commit. `mhDrapeCurveSection` is the button's
right-click: a picked stretch draped with a `Transition` tie-in at both ends. The kernel is Core's
`CurveDrape`. Live-tested in a disposable Rhino 2026-10-16. Follow-up the same day: `Loose=Yes` moves only
the curve's own edit points (a polyline's vertices, otherwise its Greville points) and adds none, so the curve
keeps its type, degree and point count — Rhino's ProjectToMesh Loose; `Miss` is then KeepZ/Bridge.

**Selected 2026-10-15.** `mhDrapeCurve` takes exactly one target, and one curve that fails to project fails
the whole command. Accept several meshes and surfaces (topmost or lowest hit), give stations that miss the
terrain a policy (split, bridge with linear Z, or keep the original Z), report per curve so the good ones
still come out, and add a section variant for tie-ins on the button's right-click.

---

### B23 — Balance Pad command — **shipped**

**Shipped 2026-10-16** (unreleased) as `mhBalancePad`. The search range comes from the terrain under the
footprint, the tolerance is pad area x 1 mm, and a curve owned by a Grade Pad card is balanced with the
card's slopes against the mesh that card receives (not the finished terrain, which already carries the
pad). The search grades with plain `PadGrader.Grade`, not the stage's windowed grading, so the stage's
volumes can differ slightly. Live-tested in a disposable Rhino 2026-10-16.

**Selected 2026-10-15.** Find the pad elevation whose cut and fill balance for a closed curve and its batter
slope, and write it into the curve's Z, reusing the Grasshopper bracketed balance helper. The result lives
in the curve, so the drawn input still says what the pad will do (auto-balance as a modifier stays declined).

---

### B24 — Long-section round trip (prototype) — **shipped as a prototype**

**Superseded 2026-11-28 by B34 (profile mode).** **Redesigned 2026-11-22 as `mhEditProfile`**: the drawn round trip was fragile (the frame lived in user
text, so moving the drawing shifted every elevation; Rhino edits that made new objects broke the link) and
not very useful (no elevation scale, no grade readout, slopes read wrong at exaggeration). It is now a live
preview session beside the curve with dragged bends, typed grades, snaps and a session undo; see
`docs/architecture.md`. Vertical curves at bends are the next step (not started).

**Shipped 2026-10-16** (unreleased) as `mhExtractProfile` / `mhApplyProfile` (one button, Apply on the
right-click). The design line carries its frame as `MoleHill.Profile.*` user strings. Live-tested in a
disposable Rhino 2026-10-16. The three open items were closed the same day and live-tested: Enter at the
placement prompt redraws an existing section in place (the old drawing's group is deleted, origin and
exaggeration kept); `Ground` = ActiveTerrain/Objects/None takes the ground line from any meshes or surfaces;
and a smooth curve applies with `Fit=EditPoints` by default, keeping its type and point count and reporting
how far it strays between edit points (`Fit=Exact` gives the exact polyline, as polylines always get).

**Selected 2026-10-15.** `mhExtractProfile` unrolls a plan curve into a flat long section (ground line,
the curve's Z at a chosen exaggeration, station ticks); edited with ordinary Rhino tools, `mhApplyProfile`
maps it back by station, keeping the plan XY and refusing a profile that doubles back.

---

### B25 — Terrain to as few editable curves as possible — **first pass shipped**

**First pass 2026-10-16** (unreleased) as `mhTerrainToCurves` over Core's `TerrainCurveRecovery`: border
loops, spot points on peaks and pits that top their three-ring neighbourhood, then contours added greedily
at the worst-missed vertex until within tolerance. Design decisions taken: deviation is measured at the
terrain's vertices (not the full overlay — the simplified border changes the domain, which the overlay
evaluator refuses); a contour that collapses becomes a spot point. Live-tested in a disposable Rhino 2026-10-16.

**Follow-up 2026-10-16**, live-tested:
- **Ridge and valley lines** come from flow accumulation after priority-flood depression filling (downhill for
  valleys, on the inverted terrain for ridges), not from the Curvature analysis: curvature gives regions, and
  a line is what is needed. Each line must earn its length (cut the summed miss by three tolerances per terrain
  vertex along it). Measured: on a crease lying on mesh edges they save contours (1 line + 65 contours vs 78
  live; 3 + 41 vs 47 in tests); on rough fractal ground they do not (151 x 151, 0.25 m: 11 + 229 vs 212). So
  `mhTerrainToCurves` has `RidgesValleys=Auto`, which runs both and keeps the smaller result (twice the time).
  On a raster DEM a crease between grid vertices is traced up to half a cell off, which is why lines help
  little at fine tolerances there.
- **Several contours per round**: one more per 5,000 vertices, up to eight, at worst vertices 10% of the plan
  diagonal apart, traced in one contour pass.
- **Contours are simplified by height**: a dropped point is judged by the terrain under the simplified chord,
  so steep stretches keep their points. Before this, simplified contours could cross on steep ground and leave
  a miss no spot point could fix (the fractal run stopped at 0.41 m against 0.25 m).
- **Real data**: no DEM is in the repository, so the stand-in is a 151 x 151 fractal terrain (22,801 vertices,
  about 20 m relief): within 0.25 m in about 12 s (212 contours, 214 spots), within 0.5 m in about 3 s (86
  contours). A real survey or DEM is still the check to run; the spot count on rough ground is high.

**Selected 2026-10-15; needs design.** From a DEM- or point-cloud-derived terrain, recover a minimal set of
curves and spot points that rebuild it within a stated tolerance: landform lines (B17) and extremum
points first, then contours where the rebuilt surface deviates most, repeated until within tolerance, so
the terrain stays editable afterwards. B6 inverted: the output is editable input, not a reduced mesh.

### B31 — Spot Heights and Spot Slope as one card each — **shipped** (branch `ui-structure`)

**Done 2026-11-23**, as the design review's Steps 34-36 (decision record in `docs/ui-backlog.md`). Five
cards became two: **Spot Heights** and **Spot Slope**, each with a full-width **Points / Curves / Grid**
placement, the placement's sources and spacing visible, and a closed **Label Settings** section. Flow
Arrows is Spot Slope on a grid; Spot Heights on a grid is new. Each placement keeps its own sources.
Schema 34 migrates saved cards in place - id, name, position, enabled state, sources, block and formatting
kept - with a characterization test per old type (`SpotLabelMigrationTests`). Live-checked 2026-11-23: a
.3dm saved by the 1.6.0 build with all five old cards opened with every card, setting and source intact.

### B32 — Scatter Sequence view — **shipped** (branch `ui-structure`)

**Done 2026-11-23**, as design review Step 61. Along a curve, Block Mix opens with a full-width **Random /
Sequence** choice. In Sequence, rows show a drag grip, the inclusion checkbox and the block's place in
the cycle, with no weight or share; dragging a row reorders the cycle. The compatibility question was
settled by keeping weights in the model and hiding them: in a sequence weight plays no part, so the
checkbox alone decides (`ScatterObjectDefinition.EffectiveWeight`), and schema 34 unticks any block a
saved sequence left out with weight 0. Weights are kept for switching back to Random. Live-checked: a
baked sequence read A B C …, then C A … after moving C to the top and unticking B. Repeat counts (one
block twice in a row) were not part of Step 61 and are not built; a block listed twice still appears
once per cycle.

### B33 — Exact long-section profiles

**Measured 2026-11-23, not scheduled.** Section Along Curve samples at a fixed spacing (Auto = Detail
Size), so a knife-edge crest between two samples is cut off. Measured on a 0.1 m survey mesh with a sharp
1.5 m ridge: the old 1 m default missed the crest by 1.36 m, Auto at 0.25 m by 0.38 m. Sampling also at
every point where the curve crosses a mesh edge makes the profile exact for a piecewise-linear surface
(the terrain is one), at a cost proportional to the edges crossed. `TerrainSectionSlicer.SampleAlongCurve`
is the one place to change; `MeshSectionIndex` already indexes the edges.

### B34 — Profile mode: edit a curve's long section with Rhino's own tools

**Built 2026-11-28** (unreleased; live-verified: grips, Split, Join, trim and splice, Accept, Undo, save and reopen, Cancel, and the three slope commands in true grades). Replaces `mhEditProfile` (never released) and supersedes B24's
Extract/Apply. Seen live, Edit Profile's drag session worked but did not look or feel like Rhino, and a
Rhino-styled redraw would still have been MoleHill re-inventing grips, snaps and undo. The owner's
direction: MoleHill draws the section and its grid, the user edits a real curve with any Rhino tool, and
accepts when happy.

**The mode.**
1. **Enter** on a plan curve. MoleHill draws its long section as a **real curve** in the document, behind
   it a non-selectable overlay (grid, elevation and station scale, ground line). The overlay is the frame,
   so it cannot be moved by accident: B24's bug (the frame lived in user text, so moving the drawing shifted
   every elevation) cannot recur. Moving the curve against the fixed grid means what it shows: up raises.
2. **Inspect Curve floats on top**, reading the section in true units (grades corrected for exaggeration,
   the user's limit checks), with **Accept changes** and **Cancel**.
3. **Edit with anything**: grips, gumball, Ortho, Rebuild, Fillet, **Trim, Split, Join**, drawing a new
   piece and splicing it in (`mhReplaceCurveSection`, which already keeps the base curve's id), and
   MoleHill's slope commands.
4. **Accept** writes the section back to the plan curve as one ordinary Rhino undo step, then the section
   and overlay disappear. **Cancel** removes them and leaves the plan curve as it was.

**Rules.**
- **The section is tracked through edits that replace it.** By id first. When a command deletes a tracked
  curve and adds curves inside the section area (Trim, Split, Join), the added curves become the section.
  If tracking is ever lost, Accept asks which curves are the section rather than failing.
- **A trimmed or split section is allowed.** Accept reads every piece by station: stations a piece covers
  take its heights, gaps keep the plan curve's own. A piece that doubles back in station is refused with
  where it does so. Vertical steps are kept (a wall face).
- **Only what changed moves** (Edit Profile's `ProfileEditor` behaviour, kept): an untouched stretch of the
  plan curve keeps its own points exactly; a smooth curve stays smooth by default.
- **Slope commands work in the section's frame.** `mhSlopeCurve`, `mhSlopeCurveSection` and
  `mhSlopeControlPoints` recognise a section curve and take and report **true** grades: typing 2% gives a
  true 2%, drawn 10% steep at 5x. This is what makes grading in the mode feel like Rhino.
- **Persistent.** The mode survives save and reopen (the section is a document object, the frame and link
  are document state); Accept and Cancel work after reopening.
- **The inspector rule changes deliberately.** `mhInspectCurve` still never edits geometry itself; in the
  mode it accepts edits the user made with Rhino tools, as one Rhino undo step. The old objection (a second
  editing surface with its own preview and undo) does not apply.

**Plan.** Restore B24's drawing from 1.7.0-beta, keep `ProfileEditor`'s touched-span logic, delete Edit
Profile's session, snaps and conduit, then build the mode state, tracking, Accept/Cancel on the inspector,
and frame-aware slope commands. Vertical curves at bends remain the step after.

### B35 — Zones pass

**Postponed 2026-12-21** after a release review (rendered at 240 and 360 px). 1.8.1 is merged into the branch.
Before it ships:
- **Compatibility.** The new zone fields need a schema bump, or 1.8.x drops them on save. A bumped file is
  unreadable to 1.8.0 and earlier, which then erase its terrains on save. Wait until 1.8.1 has spread.
- **Build-up result.** The per-layer volumes sit in a scrolling box about two and a half lines high. Show all.
- **Hatch Scale** reads `0.00` when it means automatic; show it blank with the inherited value greyed.
- **One place to edit a build-up.** The same layer editor is open under the zone and in the library.
- Results: slope shows three decimals, and the min / average / max triples are not labelled.

**Agreed 2026-12-18. Steps 1-3 done (afb0090a); step 4 implemented on `zones-pass` 2026-12-18:** a
document-level library (`BuildUpDefinition`, saved beside the terrains), formation meshes, per-layer
quantities, Earthworks **Measure to** (formation by default), and section bands. Per-layer 3D solids
are not built: the formation surface is the only 3D output, by choice. Zones are a strong feature with low use. The likely reasons: zone
meshes draw black by default (H18 in `ui-backlog.md`), and the only output is coloured meshes, so it is not
clear why to make a zone. Order agreed with the owner:

1. **First impression.** Fix H18: a new zone shows its source-layer colour, or a colour from a palette,
   never the template's black. Clean up H5 (the Zones Add menu differs from the other tabs) and H12 (the
   tab note uses the retired "Use input Z" wording).
2. **Material and output layer.** `CollageZoneDefinition` already has `MaterialName`, `LayerName` and
   `SplitToSeparateMesh`. All three are saved and fingerprinted, but the Rhino build ignores them
   (`TerrainBuildService.Zones.cs` sets `MaterialName = null`; the output layer always copies the input
   layer's path) and the card shows none of them. Wire up material and layer through the card, and make
   `SplitToSeparateMesh` work or remove it. Material means assigning a Rhino material: texture mapping
   and scale are Rhino's job, not MoleHill's.
3. **Plan hatches and outline curves per zone**: the resolved, priority-applied outlines, with a hatch
   pattern per zone, so zones produce a site plan as well as 3D colour.
4. **Build-ups (the big one).** Each zone carries a multi-layer build-up (e.g. paving, bedding, sub-base),
   each layer with its own thickness, material and output layer. Earthworks then measure to formation
   level, not finished level, and sections draw the build-up layers with their materials and layers.
   Decided 2026-12-18: build-ups are **reusable named types** that zones reference (like Revit compound
   structures), and thickness is measured **straight down in Z**. Decided 2026-12-18 too: where two
   zones' formation levels differ, the step at the seam is vertical (as Vectorworks' "cut into site model"
   and Revit's excavation do). Extending a layer past the zone edge (Civil 3D's subbase extension) belongs
   to the kerb, not the zone.

**Already in progress elsewhere:** writing zones as Revit Toposolid subdivisions with materials.

**Later:** rate / unit cost per zone, feeding the Report Table and CSV, during the planned table pass.

**Declined:**
- *Zone labels* (name, area): not the zone's job.
- *Perimeter / edge length*: kerb and edging quantities come from kerb curves, not zone perimeters.
- *Per-zone slope limits* and *zones as the scope for other cards* (Smooth, Remesh, Within Region): it
  would confuse users about what a zone is.
- *World-scaled texture mapping*: Rhino's job.
- *Creating zones from Scan to Terrain*: wait until Scan to Terrain is more mature.

### Smaller command follow-ups

A **minimum-fall mode** on `mhSlopeCurveSection` (re-profile only the flat or
uphill parts), and **more fixes in `mhValidateTerrainInputs`**.

---

## Explicitly declined

- **Viewport grading handles that override authored inputs.** Declined 2026-10-02: pad/path/wall
  handles introduce a less controllable, un-Rhino editing surface and break the rule that drawn inputs
  say what the terrain will do. Edit the source geometry directly with Rhino's controls.
- **Generic shaping strength and variation controls.** Declined 2026-10-02 as difficult to recreate
  and intuit. Do not add a separate variation system or a blanket strength slider across operations.

- **A table-based curve / feature-line elevation editor** (Civil 3D's feature-line elevation editor: a
  grid of stations with elevation, grade in, grade out, insert PI). Declined as un-Rhino. Editing
  geometry through a spreadsheet is not how this product works, and it would reintroduce the second
  editing surface that `mhInspectCurve` was deliberately built to avoid. If stationed elevation editing
  ever returns, it belongs on the grading modifier — editing the definition and rebuilding through the
  pipeline — not in a grid.
- **Auto-balance as a Rhino-panel modifier.** See B7: reframed into Grasshopper rather than dropped.
- **Pipe networks and stormwater design**, **parcel and zoning layout**, **corridor assemblies and
  subassemblies**, **data shortcuts / multi-user referencing**. Out of scope — each is a product, not a
  feature. Exporting catchments (B1) so a real hydrology tool can consume them is the right boundary.

---

## Candidates — not accepted, not scheduled

Raised for consideration; none agreed. Kept here so they are not re-derived from scratch.

*(Swale, Project To, boundary roles and survey field codes were promoted to Accepted — see B8–B11 —
and gradient compliance checking became B13. Aspect (B5) shipped and its entry is gone; B1, B2 and B3
shipped and are kept only to record where they were wrong.)*
- **Solar exposure / shade-hours analysis.** Per-face insolation over a date range, ramped.
  `mhSetSunNorth` means sun is already in the vocabulary, and the analysis family's ramp apparatus is
  ready. Something the civil packages do not offer at all.
- **Terrain statistics.** Min/max/mean elevation, plan and surface area, slope histogram, face count and
  triangle-quality distribution — read-only, in the panel. Cheap, and it makes B4's report richer
  without inventing new numbers.
- **Setting-out / stakeout point export.** A CSV of grid points or triangle vertices at a stated
  interval. Nearly free now that B4's `Core/Reporting` CSV writer exists, and LandXML export already covers the
  machine-control case.
- **Cut/fill area tables per cross-section.** Stationed section series, grid arrangement, station labels
  and cut/fill shading already exist in Cross-Sections. The remaining proposal is to measure the true
  cut/fill areas per station and expose them as a table/export, independent of drawing exaggeration.

### Blender-modifier analogues

The modifier stack is already Blender-shaped, so Blender's list is a reasonable source of ideas — but
only where 2.5D terrain makes the idea *simpler* than it is in Blender, and where the host does not
already own the problem.

- **Crest and toe rounding** — promoted to **B12**, as a mode on the Smooth modifier.
- **Landform stamp brush for Sculpt.** Raised 2026-10-02 as a potentially useful brush: apply a
  mound, hollow, berm or custom height patch with adjustable size, orientation and strength. Explore
  this within the existing Sculpt interaction and saved edits, rather than a separate stamp-object
  workflow. Revisited 2026-10-15: appealing, but limited by Sculpt's 2.5D height-only representation;
  keep that limitation explicit when evaluating useful stamps. Still a candidate, not an accepted
  implementation scope.
- **Cage editing of input geometry.** The preference expressed 2026-10-02 is to manipulate the source
  inputs directly with a cage, using Rhino's editing model. A separate terrain lattice would be harder
  to control and adjust; do not treat it as a requested new modifier. Grab-and-pull sculpting and
  curve-driven ridge/valley shaping already exist and are not new backlog features.
- **Angle-of-repose relaxation** (the useful half of an erosion modifier — Blender's thermal-erosion
  addons). Enforce a maximum stable slope across the whole terrain: iteratively move material from
  anything steeper than the repose angle to its downhill neighbours until nothing exceeds it. Answers
  a question that is asked on every project — "nothing steeper than 1:3 anywhere" — and answers it by
  *fixing* the terrain rather than colouring it red, which is all the slope analysis can do today.
  Constraint-aware (walls and road edges exempt) and unit-aware through `SlopeInput`.
  **Flagged as worth exploring, with the outcome genuinely uncertain.** The uncertainty is entirely
  about the *result*, not the flow: this takes no geometry input, so its parameters are the design and
  there is nothing drawn for it to drift from — by the test at the top of this file it is in the clear,
  exactly like Smooth or Remesh. The open question is whether relaxation produces a surface a designer
  would keep. It moves material everywhere at once, so it may well satisfy the slope rule and still look
  soft and lumpy. Worth a throwaway prototype on a real graded scene *before* any modifier work: run it
  over a real graded scene, look at the output, and only then decide whether it is a modifier, a one-shot
  command, or a bad idea. If the global version disappoints, the fallback is a boundary-limited one —
  same algorithm, smaller claim.
- **Full hydraulic erosion** is the same machinery run for naturalism rather than compliance —
  worthwhile for restoration and mounding work, but strictly after the repose version, which is the
  part with a client asking for it.
- **Solidify / terrain base.** Give the terrain thickness: vertical skirt down to a flat base at a
  stated elevation or depth, producing a closed solid. Wanted for physical models and 3D print, for
  presentation blocks, and for renders where an infinitely thin sheet reads wrong. Probably a **bake**
  option rather than a modifier, since the result is terminal geometry and nothing downstream should
  grade it.
- **Global noise / detail field** — promoted to **B18** on 2026-10-15, alongside image displacement.
- **Displace** — previously considered and skipped because Rhino already provides texture mapping,
  GeoTIFF supplies height inputs and Sculpt stores offsets. Reopened and promoted to **B18** on
  2026-10-15 for the explicitly selected image/noise offset workflow on existing terrain, with simple
  scale controls and visible application regions.
- **Mask, Decimate, Remesh, Smooth** map onto Boundary roles, B6, the Remesh modifier and the Smooth
  modifier respectively — recorded here so the mapping is not re-derived. **Lattice, Array, Mirror,
  Boolean** do not survive the move to 2.5D in a form worth having.
