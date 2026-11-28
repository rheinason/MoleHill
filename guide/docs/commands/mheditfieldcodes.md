# mhEditFieldCodes

Opens the field code table: what each surveyor's code means and how a crew marks the start, end, arc and closure of a run.

!!! reference "Reference"
    Command
    :   `mhEditFieldCodes`

    Rhino toolbar button
    :   None of its own. It is the right-click macro of the **Import Survey Points** button (Document tab).

    Related panel
    :   Used by [mhImportSurveyPoints](mhimportsurveypoints.md)

<!-- shot: commands/field-codes-dialog | Field Codes dialog with the rule grid (Code, Role, Layer, Closed, Note), Markers section and button row -->

## Usage

1. Type `mhEditFieldCodes`. The **Field Codes** dialog opens.
2. Edit the table and press **Save**, or **Cancel**.

## The dialog

A grid has one row per rule with the columns **Code**, **Role**, **Layer**, **Closed** and **Note**.

Role
:   What a coded point becomes: a breakline, a contour, a boundary, a spot point, or ignored. Ignore is a decision: points are recognised and deliberately not drawn.

Layer
:   Relative to the survey's own layer tree, which is named after the imported file. Leave it blank to use the role's sublayer (Breaklines, Contours, Boundary, Spots).

Closed
:   Runs of that code close into a loop by default.

Add, Remove
:   Add a rule, or remove the selected one.

Markers
:   How your office marks a run. Several spellings per box, separated by commas: **Start**, **End**, **Arc**, **Close**, **Continuation** (the suffix that continues a run on a later point) and **Unmatched Codes** (the layer for codes with no rule).

Restore Defaults, Import…, Export…
:   Replace the whole table with the shipped codes, or load or save it as a file (`field-codes.json`).

## Results

The table is saved with your Rhino settings, not in the document. It applies to the next [mhImportSurveyPoints](mhimportsurveypoints.md).

## Tips and limitations

- Marker spellings are data. If your crews write `BEG` for ST, add it here and runs close where they should.
- The shipped table includes codes such as EP, TC, TOE, TOP, CL, BDY, BLD, SPOT and GND.

## See also

- [mhImportSurveyPoints](mhimportsurveypoints.md)
