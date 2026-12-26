# Earthworks

Reports the volume of earth cut and filled between the terrain and a reference surface, without colouring the terrain.

!!! reference "Reference"
    Panel
    :   Analysis ‣ Add Analysis ‣ Earthworks
    Command
    :   [`mhExportTerrainReport`](../commands/mhexportterrainreport.md) (export the figures as CSV)

![The Earthworks card comparing to the original terrain, with the Results summary of cut, fill, net and mode.](../images/analysis/earthworks-card.webp){ .screenshot }

Earthworks is the figure behind a cut-and-fill schedule. It measures the same two surfaces as
[Cut / Fill](cut-fill.md) but only reports volumes. It is also the reference the
[zone](../zones/index.md) cards measure against, so zone quantities need an enabled Earthworks card.

## Usage

1. Grade the terrain.
2. Add an **Earthworks** card. Its collapsed summary reads "Net 1,240 m³ · Estimated".
3. Open the card to see cut, fill and net, and to choose what it compares against.

## Properties

### Comparison

Compare To
:   **Original**, **Terrain** or **Geometry**. Default **Original**. See
    [Comparing terrains](comparing-terrains.md).

Terrain
:   The terrain to compare against. Shown when **Compare To** is **Terrain**.

Geometry
:   Mesh, surface or extrusion objects and layers used as existing ground. Shown when **Compare To** is
    **Geometry**.

Measure to
:   **Formation** (default) or **Finished surface**. Under a zone with a
    [build-up](../zones/index.md#build-ups), Formation measures to the bottom of the build-up, so the
    material dug out to make room for it counts as cut. Finished surface measures to the top. Zone
    earthworks follow the first enabled Earthworks card. Without build-ups the two are the same.

Boundary
:   Closed curves that limit the area the volumes are totalled over. Optional. It is a hard limit: a face
    counts only when its centre lies inside (or on) one of the curves, so several curves add their areas
    together, and overlapping curves count the overlap once.

## Results

Summary
:   Four lines, selectable and copyable:
    - **Cut**: volume removed.
    - **Fill**: volume added.
    - **Net**: cut minus fill.
    - **Mode**: "Estimated from terrain delta" when comparing against the terrain's own initial
      triangulation, "Exact" when an explicit reference is used.
    - **Measured to**: "formation under zone build-ups", when it was.

Volumes are exact integrals of the difference between the surfaces, not a per-face sample. In **Original** mode
the answer is labelled "Estimated" because the reference is this terrain's own starting mesh rather than
a surveyed surface.

## Tips and limitations

- With no grading modifier in the stack the card warns "Nothing has moved the ground yet, so cut and fill
  are zero everywhere."
- Only enabled Earthworks cards count towards zone earthworks. The first one enabled is used.
- Figures go to the CSV from [`mhExportTerrainReport`](../commands/mhexportterrainreport.md) and to a
  [Report Table](../annotation/report-table.md).

## See also

- [Cut / Fill](cut-fill.md)
- [Comparing terrains](comparing-terrains.md)
- [`mhBalancePad`](../commands/mhbalancepad.md)
