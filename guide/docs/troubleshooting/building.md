# Build problems

A terrain **builds** when its sources change, when you press **Rebuild**, or, with **Live** switched on, automatically.

## Status line messages

The Status card shows these. The first line of the log is what the collapsed row shows.

| Message | What it means | What to do |
|---------|---------------|------------|
| `Scheduled rebuild #n.` | A rebuild is waiting for you to stop editing. | Nothing; it starts shortly. |
| `Queued rebuild #n; current build will stop at the next safe checkpoint.` | You edited while a build was running. The running build is stopped and the new one starts. | Nothing. |
| `Previewing terrain #n...` / `Building terrain #n...` | A preview or full build is running. | Wait. |
| `Preview #n: snapshot starting...` / `Build #n: snapshot starting...` | The build has just started and is reading your sources. | Wait. |
| `Preview updated in …` then `Final rebuild queued.` | A fast approximate preview is shown; the exact build follows. | Wait for **Built in …**. |
| `Built in …` followed by a `summary:` timing table | The final build finished. | The table shows which stage took the time. |
| `Build succeeded.` | Finished with nothing to report. | |
| `Build #n failed.` followed by the error text | The build stopped on an error. | Read the error. Press **Copy Case** and see [Reporting bugs](reporting-bugs.md) if it is not clear. |
| `Skipped final rebuild #n; manual rebuild required.` | You declined the slow-build warning. | Press **Rebuild** when ready. |
| `Skipped preview #n; waiting for a smaller change or manual rebuild.` | The preview was declined as too slow. | Make a smaller change or press **Rebuild**. |
| `Skipped final rebuild #n after long-run warning.` / `Skipped preview #n after long-run warning.` | You pressed **Cancel** in the Slow Build Warning. | Press **Rebuild** when ready. |
| `Build reset. Rebuild to resume terrain outputs.` | **Reset Build** cleared the queue and cached state. | Press **Rebuild**. |
| `<Preview or Build> #n cancelled.` / `… cancelled; newer request queued.` | A newer edit replaced this build. | Nothing. |
| `MoleHill requires model units. Set File > Properties > Units to a real length unit, then try again.` | The document has no real length unit. | Set the document units. |

When grading finds problems the collapsed row reads **Grading:** with counts, for example
*Grading: 1 error, 2 warnings*. Open the card for each numbered diagnostic with its code.

### Messages from cards

These appear in the Status log under the card's name.

| Message | What it means | What to do |
|---------|---------------|------------|
| Grade Pad has no valid closed boundaries. | None of the assigned curves is closed. | Close the curves. |
| Grade Path width must be positive. | **Width** is 0 or negative. | Set a width. |
| Grade Path has no valid paths. / Grade Line has no valid design lines. | No usable curves. | Check the assigned curves. |
| In-Situ Stair riser height must be positive. | **Riser Height** is 0 or negative. | Set it. |
| In-Situ Stair has no valid reference surface. | The surface cannot be read as a stair run. | Assign a sloping surface. |
| In-Situ Stair preview deferred to full rebuild. | The stair is built only in the full build. | Wait for the final build. |
| Retaining Wall has no curve inputs. | Nothing is assigned. | Assign wall curves. |
| Retaining Wall produced no accepted wall pairs. | No two curves paired up as a wall. | See [Missing walls](output.md#missing-walls). |
| Retaining Wall constrained rebuild discarded terrain detail … the incoming mesh was kept and the wall breaklines were not inserted. | Inserting the rails would have lost detail, so MoleHill kept the terrain as it was. | See [Missing walls](output.md#missing-walls). |
| Remesh skipped because its breaklines could not be inserted: … | Breaklines conflict with the mesh. | Fix crossing or duplicate breaklines. |
| *Label*: no valid closed boundary curves were found; the modifier was not applied. | Project To has no usable boundary. | Close the boundary curves. |
| *Label*: assign one target mesh or terrain. | Project To has no target. | Assign one. |
| *Label*: the target terrain has no completed final mesh yet. | The terrain it projects onto has not built. | Build that terrain first. |
| Add Geometry needs at least three unique points after deduplication. | Too little geometry. | Assign more points. |
| *Label*: *n* inserted line(s) could not be traced through the terrain and were kept as drawn. | A grading note. | Review the result. |
| The terrain is *x* from the world origin, where Rhino's display and some of its mesh tools round coordinates to about *y* … Expect slivers, merged points and failed wall or grading insertions. | The site is far from the origin. | Run `mhOrientToOrigin`. It moves the project to the origin and keeps the georeference. |

## Cards that say "Not applied"

A card that cannot change the terrain yet is skipped, passes the terrain through untouched, and
is reported as **Not applied**, with the reason. The card's header counts it as *1 info*; tick **Show Issues** on the card to draw the note in the viewport. The full reason is a line in the Status log, under the card's name. This is information, not an error, and costs no rebuild time.

| Reason shown | Card | What to do |
|--------------|------|------------|
| Not applied — no geometry selected. | Add Geometry | Assign points, breaklines or boundaries. |
| Not applied — no lines selected. | Grade Line | Assign design lines. |
| Not applied — no boundaries selected. | Grade Pad | Assign boundary curves. |
| Not applied — no paths selected. | Grade Path | Assign centerlines. |
| Not applied — no reference surface selected. | In-Situ Stair | Assign a reference surface. |
| Not applied — no target selected. | Project To | Assign a target mesh or terrain. |
| Not applied — no wall curves selected. | Retaining Wall | Assign wall curves. |
| Set a Rounding Length to round creases. | Smooth, **Round Creases** mode | Set **Rounding Length** above 0. |
| Set a Height to displace by. | Displace | Set **Height** to a non-zero value. |
| Set a Noise Size. | Displace, noise | Set **Noise Size** above 0. |
| Set the Tile Size the image covers on the ground. | Displace, image | Set the tile size, or a **Mapping** rectangle. |
| Its boundaries are no longer in the document. Pick new ones, or clear them to displace the whole terrain. | Displace | The assigned boundary objects were deleted. |
| (an image error) | Displace, image | The image file is missing or unreadable. Fix the path. |

Other cards, such as Sculpt, are never reported as not applied.

![A Grade Pad card with no boundaries, and the Status log line that gives the reason: Not applied, no boundaries selected.](../images/troubleshooting/not-applied-card.webp){ .screenshot }

## Slow rebuilds

Rebuild time grows with the size of the terrain and with expensive cards: Remesh, Grade Pad, Grade Path, Retaining Wall and In-Situ Stair. These help:

- **Switch Live off** while you set up. Edits then queue without rebuilding, and you press **Rebuild** once. The **Live** checkbox is on the top toolbar.
- **Work on a coarse terrain first.** Use [Simplify](../modifiers/simplify.md) or a larger **Detail Size** (Settings) while designing. Refine at the end.
- **Edit what you must, leave the rest.** A card whose inputs did not change reuses its earlier result, so an edit costs in proportion to what it changes.
- **Do not worry about adding or renaming cards.** Adding a card with nothing assigned, or renaming one, rebuilds nothing.
- **Large terrains are handled in windows and tiles.** Grade Pad, Grade Path and wall insertion work only around what they grade, and Remesh reuses every tile an edit did not touch. A small edit far from a pad does not redo it.
- **Reset Build** (toolbar) cancels the running worker and clears queued rebuilds and cached preview state. Use it when a build seems stuck.

### The Slow Build Warning

MoleHill asks before a rebuild that is likely to be slow. After a build has run, it warns only when
the last one was slow: a preview over 1.5 s or a full rebuild over 5 s. Before anything is measured
it warns by size, only when expensive cards are on and the terrain has at least 250,000 faces for a preview
or 1,000,000 for a full rebuild. The message reads, for example:

> The last exact rebuild for this terrain took 12.4 s. Continue with another full rebuild?

**Continue** builds; **Cancel** skips it. Tick **Don't show this warning again for this terrain**, or
clear **Warn Before Slow Builds** in Settings, to stop being asked.

## Card order

Cards run from the bottom of the stack up, and each works on the result of the one below it. If a result
surprises you, check the order first against the
[recommended order](../concepts/build-stack.md#recommended-order): walls and breaklines, then grading,
then remesh, then sculpting and smoothing.

## See also

- [Output problems](output.md)
- [Interface](../interface/index.md)
- [Reporting bugs](reporting-bugs.md)
