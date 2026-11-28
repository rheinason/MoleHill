# mhExportTerrainReport

Writes the selected terrain's measured quantities to a CSV file: the per-zone schedule, earthwork volumes, drainage figures and planting.

!!! reference "Reference"
    Command
    :   `mhExportTerrainReport`

    Rhino toolbar button
    :   None of its own. It is the right-click macro of the **Export LandXML** button (Document tab), tooltip "Export Terrain Report (CSV)".

    Related panel
    :   The terrain selected in the panel; compare the **Report Table** annotation

## Usage

1. Select the terrain in the panel.
2. Type `mhExportTerrainReport`. The **Export Terrain Report** save dialog opens with `<terrain name> report.csv` suggested.
3. Choose a file name.

The command has no prompts and no options.

## Results

A CSV file, written as UTF-8 with a byte order mark so Excel reads the units correctly. The command line reports `exported N table(s) for '<name>' to <path>.`

The report holds what the last build measured. A terrain that has not been built since its last edit exports what it last measured, rather than quietly recomputing.

## Tips and limitations

- With no terrain selected the command reports `no terrain is selected.` With nothing measured yet it says `nothing to report yet — build the terrain, and add a zone, analysis or scatter to report.`
- Slope values follow your slope unit preference.

## See also

- [mhExportLandXml](mhexportlandxml.md)
- [Annotation](../annotation/index.md)
