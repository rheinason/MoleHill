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

Boundary
:   Closed curves that limit the area the volumes are totalled over. Optional.
    <!-- verify: confirm Boundary is a hard limit on the volume total and what happens with several curves -->

## Results

Summary
:   Four lines, selectable and copyable:
    - **Cut**: volume removed.
    - **Fill**: volume added.
    - **Net**: cut minus fill.
    - **Mode**: "Estimated from terrain delta" when comparing against the terrain's own initial
      triangulation, "Exact" when an explicit reference is used.

Volumes are exact integrals of the difference between the surfaces, not a per-face sample. In **Original** mode
the answer is labelled "Estimated" because the reference is this terrain's own starting mesh rather than
a surveyed surface.
<!-- verify: wording of Estimated vs Exact; the code marks any comparison without an explicit reference as estimated even though the volume integral is exact -->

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
