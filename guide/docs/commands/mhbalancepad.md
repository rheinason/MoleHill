# mhBalancePad

Moves one or more pad boundary curves up or down until the pad's cut and fill balance, then writes the balanced heights into the curves.

!!! reference "Reference"
    Command
    :   `mhBalancePad`

    Rhino toolbar button
    :   **Balance Pad** (Geometry tab)

    Related panel
    :   [Grade Pad](../modifiers/grade-pad.md) card

## Usage

1. At **Select closed pad boundaries to balance**, select the closed curves and press ++enter++. Each must be a flat closed polyline with at least three corners.
2. The prompt reads **Balance against the ground '<card>' grades (its slopes are used). Press Enter to balance** when the curves are boundaries of a Grade Pad card on the active terrain. Otherwise it reads **Balance against the finished terrain. Press Enter to balance**. Set options if needed, then press ++enter++.
3. The search runs. Each step grades the pad once. Press ++esc++ to stop; nothing is moved.

## Options

Mode
:   `Together` or `Each`. Default `Together`. Shown only when you selected several pads. `Together` moves all the pads by one amount until the set balances; `Each` balances every pad on its own.

CutSlope, FillSlope
:   The batter slopes used when the curves do not belong to a Grade Pad card. Default about 33 degrees (1:1.5). Type a number in the unit shown. Hidden when a card's own slopes are used.

Units
:   `Percent`, `Promille`, `Ratio1toN` or `Degrees`. Shared with the panel. See [Units and slopes](../concepts/units-and-slopes.md).

TargetNet
:   The net cut minus fill you want, in volume units. Default 0, a balanced pad. A positive value leaves surplus cut to export.

Output
:   `Copy` or `Replace`. Default `Replace`.

## Results

The pad curves are moved vertically. The command line reports each pad and the overall result, for example `Converged after 14 grades: moved 0.420, cut 310.2 m3, fill 308.9 m3, net 1.3 m3.` Volumes are exact. "Balanced" means within a millimetre of the balancing height for the pad's area. If the search stops early the status says why: **No balance within reach**, **Balance stopped at the search limit**, **Balance stopped: the volumes do not change steadily with height** or **Balance stopped: a grade fell back**. The closest result measured is kept. One Undo step (`Balance Pad`).

## Tips and limitations

- When the curves belong to a Grade Pad card, the card's slopes and reach are used and its other pads are graded alongside, held where they are. Balance one card's pads at a time: curves from different cards, or only some from a card, are refused.
- Select an active terrain with a current build first; otherwise the command asks you to rebuild.
- Batter slopes must be steeper than flat.

## See also

- [Grade Pad](../modifiers/grade-pad.md)
- [Units and slopes](../concepts/units-and-slopes.md)
