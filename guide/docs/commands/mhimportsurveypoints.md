# mhImportSurveyPoints

Reads a surveyor's coded point file and draws it as points, breaklines, contours and boundaries on its own layer tree.

!!! reference "Reference"
    Command
    :   `mhImportSurveyPoints`

    Rhino toolbar button
    :   **Import Survey Points** (Document tab). Right-click runs [mhEditFieldCodes](mheditfieldcodes.md).

    Related panel
    :   The layers it creates can be assigned to a [Triangulate](../modifiers/triangulate.md) card

![The Import Survey Points dialog on a PNEZD file with format, separator, header rows, units, the preview grid and the row summary.](../images/commands/import-survey-points-dialog.webp){ .screenshot }

## Usage

1. Type `mhImportSurveyPoints`. The **Import Survey Points** file dialog opens, filtered to `.csv`, `.txt`, `.pnt`, `.asc` and `.nez`.
2. The **Import Survey Points** dialog shows the file and a preview. Choose the settings and press **Import**.
3. If the file was imported before, the prompt reads `"<name>" was imported before (N objects). Replace them (terrains wired to those objects by ID lose them), or add a new survey beside them`. Choose `Replace` or `AddAsNew`.
4. If the survey is far from the origin and the document has no project base, the prompt reads **Place the survey**: `SetProjectBase` (default) or `RealWorldCoordinates`.

## Options

The import dialog:

Format
:   The column order: `PNEZD`, `PENZD`, `ENZ`, `NEZ` or `XYZ` (P point number, N northing, E easting, Z height, D description or code). Default `PNEZD`. Check the preview: easting must land in X and northing in Y. PNEZD writes them the other way round, and a file read the wrong way still parses.

Separator
:   `Detect`, `Comma`, `Tab`, `Semicolon` or `Space`. Default `Detect`.

Header Rows
:   Rows to skip at the top. 0 to 50.

File Units
:   `Same as document`, `Metres`, `Feet (international)` or `Feet (US survey)`. Default `Same as document`.

Vertical Offset
:   Added to every height, to reconcile a delivered datum with this document's. It belongs to this file, so it is not remembered between imports.

## Results

Points are drawn on a layer tree named after the file. Coded runs become the kind of line their code says, using the field code table (see [mhEditFieldCodes](mheditfieldcodes.md)): breaklines, contours, boundaries, spot points, or nothing for ignored codes. The command line reports how many rows were read and drawn, how many points matched an ignore rule, codes the table does not know (drawn as plain points) and the first few unreadable rows. The import is one Undo step; a failed import is rolled back, including a project base created for it.

## Tips and limitations

- Survey layers are separate from every terrain's own layers. Assign them to a terrain's sources by layer or by object.
- Replacing an earlier import keeps its layers, so sources wired by layer keep working; sources wired by object ID go stale.
- `SetProjectBase` saves a project base at the survey's centre without moving existing geometry. [mhClearProjectBase](mhclearprojectbase.md) removes it.

## See also

- [mhEditFieldCodes](mheditfieldcodes.md)
- [mhOrientToOrigin](mhorienttoorigin.md)
- [Georeference](../concepts/georeference.md)
