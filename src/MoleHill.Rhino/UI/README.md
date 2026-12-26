# MoleHill.Rhino/UI

An editable Penpot reference generator lives in [`tools/penpot`](../../../tools/penpot/README.md).
It builds card libraries and panel boards from the UI source, with explicit fidelity and
native-import verification limits; it does not change the running panel.

The dockable terrain panel (Eto.Forms) and its dialogs. Composes reusable card/editor primitives - add
fields by composing them, not by copying boilerplate.

A slider row that declares `LiveScrub` commits on a throttle while it is dragged
(`UiTiming.SliderStreamSeconds`, `streamCommits` on `CreateSliderNumericEditor`), so the build
scheduler sees a stream and the terrain follows the hand; one undo step still covers the gesture.
Other sliders commit once the value rests, because their commit saves the document and relays the
panel out. Plant and Orient opt out (`streamSliderCommits: false`): each of their builds moves
document objects.

Compact scatter ratio editors stop, unhook and dispose their debounce timer idempotently on UnLoad.
Focus callbacks ignore unloaded controls; LoadComplete creates a fresh timer when a tab is reattached.
UnLoad can fire more than once during a card refresh, so it must never stop an already disposed timer.

Plant/Orient share schema rows for Sources, Heading, Scale and Offset, with seeded controls under
Variation. `MoleHillPanel.ObjectPlacement.cs` adds Show Base, Change Base and Release Selected/All;
the schema adds placed/skipped feedback. Picking and geometry changes stay in the controller; a
temporary document-scoped Rhino conduit previews the base in front of terrain. Bake keeps placements
live; Release keeps the pose and stops the card controlling it.

Layer source popovers use a native `GridView` for available layers. Filtering replaces its data store;
keyboard navigation only selects and scrolls the existing rows. Enter commits the selected layer and
Escape closes the popup from either the search box or the grid.

- `ScanGroundReviewPanel.cs` — the default modeless scan workflow. A section slider projects onto the
  reviewed TIN. Custom messages dispatch native polygon picks and command outcomes. Ground rebuilds
  reset wall selections. Preview toggles and section changes only redraw. Export curves leaves review.
- `TerrainCurveExtractionPanel.cs` + `.Scan.cs` — the shared modeless, document-owned panel (the command waits in a
  command-line get, so views stay navigable) for
  `mhTerrainToCurves` and `mhScanToTerrain`. The root owns common recovery controls and lifecycle;
  the optional Scan partial adds mesh/cloud preparation controls. Its footprint hint layer picker
  defaults to Scan only and lists layers named Bygningar first. All settings, output and preview toggles live in one scrollable surface, with fixed status
  and Keep/Cancel buttons. Changes debounce and cancel older pure workers; generation checks discard
  stale results and Keep accepts only the current completed preview. Native viewport resources belong
  to `Services/Commands/TerrainCurveExtractionPreview`; the panel adds no document objects. Closing owns timer,
  Escape-handler and conduit cleanup. Settings use model-unit length/area labels and shared slope
  parsing. See [Scan to Terrain](../../../docs/scan-to-terrain.md).
  Scan controls include physical minimum patch area, roof detail/face limits, and independent road
  alignment/height tolerances. The source is suppressed during drawing unless Show source is checked;
  classification sample points are opt-in. Dark green horizontal contours and muted draped area
  outlines have explicit explanations. Measured kerb accuracy remains separate.

- `CurveProfileControl.cs` — the read-only plan-station chart in `mhInspectCurve`. It paints the curve
  coloured by the selected metric, the terrain line, violation bands, events, a scrub cursor with its
  readout, and the legend ramp that says what the colours mean. Colour comes from the service-side
  `CurveReviewMetricSeries`, the same ramp the viewport conduit uses. Its one gesture is hover, which
  raises `HoverStationChanged` so the conduit can slide its viewport marker — the chart reports and
  scrubs, it never edits. It follows the existing Rhino-aware `UiTheme` rather than introducing a second
  palette.

- `MoleHillPanel.cs` + `MoleHillPanel.*.cs` partials - the panel, split by concern. The main file keeps
  only the controls and card state, construction, the controller subscription and `RefreshUi`; a new
  section or tab is a new partial, not an addition to it. The fixed sections: `.Toolbar.cs` (terrain
  selector, New/Copy/Delete, Rebuild/Live, Bake/visibility/lock), `.Settings.cs` (the Terrain Settings
  card), `.Tabs.cs` (tab strip, lazy rebuild of the visible tab, scroll restore, each tab's add
  toolbar); shared pieces: `.Controls.cs` (styling, button factories, help), `.Colors.cs` (optional
  colour editor, ARGB/opacity packing), `.Mutations.cs` (the single
  path from a card edit to the controller);
  `.Actions.cs` (terrain-level create/copy/delete/convert/bake/rebuild/reset actions),
  `.Cards.cs` (the stack card: every family fills a `CardSpec` and `CreateCard` builds the one fixed two-line header - grip, arrow, enable, bare type icon, name over "Type · summary", status, actions - with `TextLine` ellipsizing both lines and `DisclosureArrow` shared with section headers), `.RuntimeDiagnostics.cs` (generic per-card issue
  counts and redraw-only **Show Issues** binding), `.Editors.cs` (form-control vocabulary -
  `CreateSourceEditor`/`CreateNumericEditor`/`CreateDropDownEditor`/...), `.Schema.cs` (schema to
  card-row builder for registry-driven modifier, analysis and annotation cards), `.Status.cs` (the detailed live/final build log,
  copy log, copy case, and structured diagnostic formatting), and per-tab card builders `.Modifiers.cs`, `.Zones.cs` (with `.BuildUps.cs`, the document build-up cards in a folding section at the foot of the Zones tab and the layer-list editor they share with the builder window, and `.Pickers.cs`, the picker rows),
  `.Analysis.cs`, `.Annotations.cs`, `.Objects.cs`, `.LayerPickers.cs`. The Analysis and
  Annotations tabs are separate top to bottom - separate stacks, toolbars, card maps, card builders and
  definition types - because analyses and annotations are separate content families
  (`docs/architecture.md` -> "Analysis vs annotation"). Only the Analysis tab has an eye button: it gates
  analysis output alone. Annotations are always drawn, so the Annotations tab has no such toggle and the
  per-card checkbox is the only control. Each tab's partial also owns that tab's type labels, colours
  and collapsed summaries. The toolbar's editable terrain selector combines active-terrain selection
  and rename in one field. Bake is grouped with the visibility/lock output actions. One
  "Output Layers" row names the layer template the terrain routes through, opens the editor, and creates
  its layers; there are no per-terrain or per-card layer pickers. Expanded Smooth/Sculpt cards show a sampled mesh-quality
  warning when an uneven incoming TIN has no earlier Remesh modifier. Any modifier card draws the
  `ModifierStageReport` its stage left (Displace's sampling readout): the warning on the warning surface,
  the rows through `AddResultRows`. A `FilePath` schema row is a text box with a Browse button
  (`CreateFilePathEditor`). Triangulate keeps its source rows
  together, then shows a Boundaries group with standard Outer/Hide/Show/Data Clip object-and-layer rows,
  a Rectangle shortcut on Data Clip, Contour Mode, and a titled Peel Border settings group.
  Project To starts with a Target group: choosing a MoleHill terrain clears its Rhino mesh source and
  assigning a mesh clears the terrain choice; cycle-producing terrain choices are omitted. Boundaries,
  Strength, and Feather then use the ordinary schema rows.
  Simplify likewise uses ordinary schema rows: its Mode choice reveals Maximum Deviation, Target
  Vertices, or Retain Percentage, and its collapsed summary shows the active request. Measured
  reduction/error details stay in build diagnostics rather than document state.
- `MoleHillPanel.Transfer.cs` - the terrain menu (the ⋯ beside New/Copy/Delete): Import and Export Terrain
  Definition, and the import preview anchored below the terrain selector, which lists the assigned layers
  this document has and those to reassign. What travels is `Services/Persistence/TerrainTransfer`'s rule.
- `MoleHillPanel.CompareTerrain.cs` - the comparison rows shared by Cut/Fill, Earthworks and the section
  cards: the "Compare To Terrain" dropdown and a status row that says when the chosen terrain is
  building, unbuilt, empty, edited without a rebuild, or newer than this terrain's results, with a button
  that runs the rebuild without switching terrains. Sections add an "Also Draw" list for profiles drawn
  without comparing.
- `MoleHillPanel.AnnotationStyle.cs` - the Annotations tab's Text Style row (the style the terrain's text
  binds to, its height and font, a picker that edits the document's template copy, and Edit… into Rhino's
  Document Properties) and each annotation card's Text Size row. There is no control to set a fixed text
  height: bake stamps the style and resets the size, so it would preview and bake differently. Legacy
  fixed-height cards say so and offer Follow Style.
- `ColorRampControl.cs`, `ColorRampBar.cs`, `ScrubField.cs`, and `MoleHillPanel.ColorRamp.cs` - the
  colour-ramp card, declared by `ParameterDescriptor<AnalysisDefinition>.ColorRamp()` and rendered for Slope,
  Elevation and Cut/Fill. It replaced three separate things: the "Coloring & intervals" group, the
  read-only legend below it, and the "Mapped" summary row between them - a legend you can edit needs no
  separate editor. Collapsed it is a legend (histogram, ramp, ticks, mapping controls); clicking the ramp
  grows handles on the *same* bar and reveals a stop table, so there is never a second gradient on screen;
  double-clicking a stop's displayed value opens inline exact entry in the analysis's own units.
  `ColorRampBar` is the only painter and it paints through `AnalysisColorMapper`, so the strip and the
  terrain mesh cannot disagree about a colour. `ScrubField` is the drag-to-change numeric chip (alt-click
  resets, plain click opens a text box for an exact value). Edits commit through
  `MutateAndRefreshAnalysisLive` while the pointer is down and `MutateAndRefreshAnalysis` once on release.
  That split is load-bearing, not an optimisation: a plain analysis mutation saves the document, the save
  raises StateChanged, and StateChanged rebuilds the card - mid-drag that destroys the control being
  dragged, so the gesture died on its first mouse-move and edits looked like they did nothing. The bar
  also takes an explicit pointer capture, since neither Eto nor the native frameworks capture on their
  own and the drag would otherwise end the moment the cursor left the strip. A move received without the
  primary button closes a capture-lost gesture before its coordinates can snap a stop to an end. The same live/final split
  applies to the top toolbar's line-weight and opacity sliders (`MutateSelectedTerrainLive`), which were
  serializing the whole terrain to JSON and rebuilding every card on every slider tick. Expansion state
  is session-only, held in `_expandedColorRamps`, never written to the document.
- **Panel edits use Rhino Undo/Redo.** Ordinary commits register one serialized terrain-state record in
  `TerrainController`; sliders, live numeric fields, and ramp drags bracket their existing refresh
  deferral as one undo gesture. Mouse-up/blur commits the pending value and flushes the deferred document
  save before the gesture closes, so the panel never owns a second history stack and Rhino geometry plus
  terrain state remain in one record for compound actions.
- `MoleHillPanel.Cards.cs` also owns the two non-card grouping primitives, so the panel has one visual
  language for "a group of rows". `SectionHeader` is the collapsible one (Terrain Settings, Status,
  Variable Width Matching): the card's `DisclosureArrow`, the card's header fill and padding, and the
  whole strip is the hit target. `CreateSectionRule` is the static one (Peel Border, analysis summaries):
  a caption and a rule. Both replaced `GroupBox`, whose border boxed in content the surrounding card had
  already grouped, and a boxed icon-button chevron that was a different glyph at a different height from
  every card in the stack. There are now no `GroupBox` uses left in the panel.
- **Tab layouts are built lazily.** A controller state change marks all five tab layouts dirty and
  rebuilds only the one on screen; the rest build when they are next shown (`RebuildVisibleTabLayout`).
  Rebuilding all of them on every mutation was four fifths wasted work, and card rebuilds are the
  expensive part of a refresh. The rebuild also restores the scrollable's position, so editing something
  below the fold no longer throws you back to the top of the list.
- **Status changes do not rebuild cards.** The controller raises `StatusChanged` when only the build
  status moved (an object edit scheduling a rebuild, build start, progress, mid-edit frames, and a
  finished build whose card results are unchanged); `HandleControllerStatusChanged` updates the status
  line alone. A full relayout cost 45-66 ms on a 100k-face terrain's wall edit, on the UI thread.
- `UiMetrics.cs` and `UiControls.cs` - the panel design-system foundation. `UiMetrics` combines
  active-font measurement with semantic spacing, height, icon, card, and breakpoint tokens;
  `UiControls` owns the native-first button/label/input roles and standard card/form layouts. Choose a
  semantic role instead of assigning a new local size or colour. Every icon action - inside a card or in
  the top toolbar - uses the one `Icon` role, which pins width *and* height, because a minimum width of
  zero let each button take whatever its glyph asked for and a row of icon actions came out at several
  different sizes. Glyph and box are sized against Rhino's own panel toolbars (the Layers panel docks
  right beside ours), which is the comparison that shows when they are too big.
- **A widget in a property row fills the widget column.** Pass `expandWidget: true` and give editors no
  fixed `Width`; a control sized to itself lines up with nothing else on the card, and the row that looks
  hand-placed is the one that was. `UiMetrics.LabelColumn` is sized for the longest labels the cards
  actually use, so labels are not clipped mid-word; below `RowBreak` the row stacks and the label gets a
  full line regardless.
- **A text box that fills the rest of a row needs `Width = UiMetrics.FillFieldMin`.** Eto's WPF text box
  otherwise keeps its 100 px default inside an expanding `StackLayout` item even where less is left, and
  runs under the buttons after it. Found live at the 240 px panel on every card header's name box.
- `PropertyRow.cs`, `AdaptiveControlGroup.cs`, and `AdaptivePrimaryActionRow.cs` - responsive panel
  primitives. Simple properties remain side-by-side at narrow Blender-like widths, equal columns and
  action groups reflow independently, and resizing does not rebuild the full panel or drop editor focus.
  The supported compact target is 240 logical Eto pixels with no horizontal scrolling. Secondary card
  metadata and toolbar commands yield before essential titles, inputs, and primary actions. `UiTiming.cs`
  centralizes editor debounce intervals.

Horizontal scrolling is a design failure, not a responsive fallback. Panel and picker scrollables hard-
disable their native horizontal scrollbar; child layouts must reflow, hide secondary content, or move
low-priority actions into overflow while remaining pinned to the available client width.
The panel pins each tab to that width with `UiControls.FitContentToWidth`, which also re-syncs when
content growing past the fold brings in the vertical scrollbar. Dialogs keep `ExpandContentWidth` with the
margin on the scrollable, not the content: the pinning stopped the scan dialog's Shown event from firing.
- `RefreshUi` treats missing model units as a document state: the status card explains how to set units,
  and creation/build controls stay disabled while non-destructive inspection remains available.
- Expanded zone cards show last-final-build quantities for the resolved zone output: plan/surface area,
  elevation, slope, mesh counts, and Earthworks cut/fill when a reference is configured.
- `SearchableMenu.cs` - the Add Modifier / Analysis / Annotation / Object drop-down and every picker's
  list: a borderless popup with a search box (dropped for 8 entries or fewer), because an Eto
  `ContextMenu` cannot host one. A picker passes swatch images and the current choice to highlight. Filtering is
  `Registry/AddMenuSearch` (pure, tested): every typed word must match the label, its initials, the
  descriptor subtitle or a modifier's `SearchKeywords`; an empty query keeps menu order.
- `BlockSelectorDialog.cs` / `BlockThumbnailRenderer.cs` - the Insert-style block picker for Scatter (multi) and annotation cards (single).
  Scatter ratios use editable numeric text beside the slider (Enter/blur commits; Esc cancels).
  The Scatter schema exposes whole-block region filtering and capped Enscape/native-block preview.
- `MoleHillPanel.Scatter.cs` - grouped Scatter schema sections, zone checkboxes, physical density
  display with a gross-area estimate, completed-result/rejection counts, and the per-card bake action.
  Block mix rows include thumbnail, enable, weight share and current placed count; stale counts are
  labelled pending. Section expansion is retained across card refreshes.
  It opens from the lightweight definition-name list, then queues Eto-drawn isometric thumbnails only
  for rows the grid formats; one UI-timer tick renders one thumbnail so documents with hundreds of blocks
  do not pay the whole library's mesh/render cost before the dialog appears. Thumbnail cache keys include
  document, definition id, and size, and definition-table changes invalidate that document's entries.
- `MoleHillPanel.AnnotationBlocks.cs` - the annotation card's Block row: pick, copy the built-in block, edit, field status.
- `SurveyImportDialog.cs` - how to read a survey point file, with a live preview of the first rows.
  **The preview grid is the point of the dialog, not decoration:** PNEZD writes northing before
  easting, so a file read as XYZ parses perfectly and yields a terrain transposed about the 45 degree
  line that no later stage and no automated test can detect. Showing resolved X/Y/Z/code lets the
  user see easting in the X column before committing. Also carries the per-delivery vertical offset,
  which is not saved because a datum belongs to the file rather than the site.
- `FieldCodeTableEditorDialog.cs` - editor for the per-user survey field code table: a `GridView` of
  code rules (code, role, layer, closed, note) plus the marker spellings the office's crews type, and
  JSON import/export. The marker fields are the part that is easy to leave out and expensive to omit -
  hard-coding ST and END would work for one office and fail silently for the next, since the codes
  would still parse and the runs would simply never close. A blank Layer follows the role's own input
  layer, which is what lets one layer assignment pick up a whole survey. Edits are made against a
  clone and written only on Save.
- `LayerTemplateEditorDialog.cs` - graphical layer-template editor: a `TreeGridView` of the layer
  hierarchy with display/print color swatches, plot-weight and a read-only Receives column, a properties
  panel for the selected layer including which output role it receives, multi-template management, and
  JSON import/export. The role binding lives on the node, so it survives renaming or re-parenting a layer.
  Receives is a checklist, not a single choice, so several kinds of output can share one layer; ticking
  a role that is on another layer moves it, since one role landing on two layers would duplicate its
  output. Receives lists every role that *lands* on a layer, not the one bound to it — a role with no layer of
  its own resolves into an ancestor's, so binding alone would have shown nothing where retaining walls
  actually go. Roles whose layer the template does not list are offered as "Add N missing role layer(s)",
  which adds a row at the path each already resolves to, so nothing moves. Selecting the Annotation role
  exposes the document's Rhino dimension styles as the shared annotation-style picker; annotation cards
  no longer need independent text-height settings. `SlowBuildWarningDialog.cs` is the other dialog.
- `TerrainInputValidationDialog.cs` - short-lived, document-parented Eto dialog for selecting the
  cleanup operations and shared tolerance used by `mhValidateTerrainInputs`. Overkill removes both
  duplicate selected objects and later retraced segments inside a joined polycurve, retaining one
  unbroken traversal. The dialog
  previews operation counts and leaves document mutation to `TerrainInputCommandService`.
- `SculptToolbarForm.cs` - the floating sculpt mini-toolbar: borderless, non-activating, Topmost,
  pinned over the active viewport corner while a sculpt session runs (brush buttons, radius/strength
  sliders, falloff, Done). Only edits session prefs; returns focus to Rhino after every interaction so
  viewport shortcuts keep working. Owned by `Services/Sculpt/SculptSessionController`.
- `PanelIcons.cs` - 16x16 panel tab/badge icon loader. `PanelButtonIcons.cs` - theme-aware vector line
  icons on one optical canvas for universal compact actions. Named workflow actions stay as text, while
  icon-only actions always use a standard hit box and tooltip. Card headers expose duplicate/delete as
  direct icon actions; `UiTheme.cs` owns semantic colours for custom surfaces and state.
  `UiTokenGuardTests` holds both files to that: a colour literal or a literal padding/spacing anywhere
  else in this folder fails the build. Card-family accents come from descriptors via
  `UiTheme.TypeAccent`.
- `IconButton.cs` - every icon-only action (toolbar and card headers): a drawn 22 x 22 control, bare glyph at
  rest with hover/pressed fills and a focus ring, Enter/Space activate. Native WPF buttons always paint
  their chrome (the old WinForms `FlatStyle` reflection was a no-op on WPF), and it marks its mouse
  events handled so a click never also collapses the card behind it.
- `CardSection.cs` - every collapsible group inside a card (Settings, Boundaries, Variation, Base): the shared
  disclosure arrow, a bold heading, a rule and an optional summary of what is set. Schema rows declare them
  with `ParameterDescriptor.Section` (rows after it belong to it) and `AddSchemaRows` draws them for every
  family; hand-placed cards (Triangulate) construct one directly. Open/closed is a per-user preference per
  card type (`Services/SectionExpansionPreference`, plug-in settings), never document state.
- `PickerField.cs` - Blender's library field: the chosen document thing (material, build-up, layer,
  pattern) as swatch + name + chevron in one drawn field, opening a `SearchableMenu`. Rows declare it with
  `ChoicePicker` on a `Choice`; `MoleHillPanel.Pickers.cs` builds the row (short label, field, x back to the
  default) and the swatches. Opt-in: the zone and build-up cards use it, other cards keep
  their drop-downs.
- `BuildUpSectionView.cs` - a build-up drawn as a small section, layers to scale and led out to their names;
  what a zone shows of its build-up. A click goes to the build-up's card, the one place it is edited.
- `BuildUpBuilder.cs` - the small window that makes a build-up in place, from a zone's Build-up list or **Add
  Build-up**. It edits a draft through the card's own layer editor and hands it over once, on Create.
- `HatchSwatch.cs` - fills an area as a section would (solid, or pattern lines on paper); used by the section
  view, the layer list and the pattern pickers.
- `SwatchList.cs` / `SwatchListRow.cs` - Blender's UI list: colour, name and value per row, one row
  selected, edited once under the list. The build-up layers use it, with add/remove/move buttons beside.
- `CardSectionToggle.cs` - a `CardSection` heading's on/off checkbox (Blender's panel-header switch),
  declared with `Section(toggle:)`; the rows inside grey while it is off.
- `SegmentedControl.cs` - fixed 2-3 mode choices (schema rule; document lists and longer lists stay
  drop-downs, `PreferDropDown` opts out). Segments are sized to their labels, drop one font step before
  ellipsizing, and show per-option help (`ChoiceOptionHelp`). A `FullRow` choice is a card's primary mode:
  first, unlabelled, full width.
- `NumberField.cs` - every number a user types, card rows and dialogs alike: a native text box with the
  unit inside ("2.500 m") and drawn arrows, read by Core `UserNumber` ("3.5", "3,5", "2,5 m" on any
  machine). It keeps the NumericStepper surface (Value, DecimalPlaces, Min/MaxValue, Increment,
  ValueChanged on commit, never per keystroke); the stepper read "3,5" as 35, and a guard keeps it out of UI/.
- `TextLine.cs` / `DisclosureArrow.cs` - the header's ellipsizing single line (height measured, not
  `Font.LineHeight`, which under-reports on WPF) and the drawn disclosure triangle.
- `UiDialogs.cs` - the one frame for every modal dialog: `Frame` (title, padding, Rhino styling),
  `SetContent` (gives every text entry the panel's input look), `Actions` (secondary actions on the left,
  then the primary action and Cancel on the right, in Rhino's order; Enter and Escape wired), `ButtonRow`,
  `Intro`/`Note`/`Heading` text, `Field`/`FieldPair` rows on the shared label column, `Search`
  ("Filter layers…"), and `PromptText` for a one-line name. The dialogs had each assembled these by hand
  and drifted: primary-first in some and Cancel-first in others, two heading styles, colon labels, units
  in a label beside the field, inputs without the input look. `DialogGuardTests` fails on a dialog not
  framed by `Frame`, a Default/Abort button set outside `Actions`, and a label ending in a colon.
- `CardStack.cs` - every tab's card stack (modifiers, objects, zones, analyses, annotations): toolbar
  and notes, cards in their accent strips, and for a reorderable stack the drag grip, drop targets and
  drag feedback. Stacks differ only in drag key and drop action; the list arithmetic is
  `Services/Controller/StackReorder` (modifiers are drawn bottom to top).

Use native Eto controls for ordinary buttons, inputs, lists, and selectors. Use `Drawable` only for
interaction or visualization Eto cannot express cleanly, such as ramps, scrub fields, swatches, and drag
handles. Modal dialogs are built through `UiDialogs`. The floating windows (Sculpt toolbar, Relax Route,
Curve Review, Terrain to Curves / Scan to Terrain) keep their own compact layouts and have not been through
the design review.

Conventions settled in the 2026-11 design review (`docs/ui-backlog.md` keeps the decision record):

- **Card header:** two fixed lines at every width - grip, disclosure arrow, enable box, bare type icon and
  the custom name on the first; "Type · summary" on the second. Both ellipsize, with the full text in the
  tooltip; the header never wraps or grows a third line. Source cards summarise as "n objects · n layers".
- **Card chrome:** keep the coloured accent strip and the existing borders. Duplicate and delete stay
  visible as bare icon actions.
- **Labels:** Title Case, no colon, full words, the modifier vocabulary. A source picker's heading carries
  its count ("Sources — 3"), with the object/layer breakdown in the tooltip; there is no separate count row.
- **Units** live inside the number field, never in the label. Numbers use a point decimal.
- **Choices:** two or three fixed modes are a segmented control; a card's primary mode comes first and
  spans the row unlabelled. Document lists and longer lists stay drop-downs.
- **Grouping:** essential inputs stay visible; secondary settings go in a `CardSection`, closed by default,
  remembered per user. Computed values go under one **Results** section.
- **Order:** modifiers are drawn bottom to top at every width, Triangulate at the bottom.
- **Tabs** stay on one row; labels show only when all five fit, with name and purpose in the tooltip.

Tabs: Modifiers, Objects, Zones, Analysis, Annotation. There is no Markers tab: markers are still built
from persisted definitions (`Services/Build/TerrainBuildService.Objects.cs`) so older documents keep rendering
them, but spot elevation and slope labels are authored as annotations now, and the unreachable marker card
builder was deleted. The panel talks to `Services/Controller/TerrainController`;
it holds no terrain logic. No automated UI tests (needs the Rhino runtime) - verify UI changes by compile
and a Rhino smoke load.
