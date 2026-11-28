# mhSoftEditCurves

Moves a group of curves with a soft falloff, like a proportional edit: points near the base move fully, points near the edge of the radius hardly at all.

!!! reference "Reference"
    Command
    :   `mhSoftEditCurves`

    Rhino toolbar button
    :   **Soft Edit Curves** (Geometry tab)

    Related panel
    :   Contours and breaklines that you want to reshape smoothly

## Usage

1. At **Select curves to soft edit**, select the curves and press ++enter++.
2. At **Select base point**, click the centre of the edit.
3. At **Select radius for falloff or press Enter <value>**, click to set the radius, type it, or press ++enter++ to keep the remembered value. The first default is 10 metres, converted to model units.
4. At **Select offset direction and magnitude**, move and click. A preview shows the edited curves. Options can be changed before the click.

## Options

Falloff
:   `Linear` or `Smooth`. Default `Smooth`.

Output
:   `Copy` or `Replace`. Default `Replace`. `Copy` leaves the originals and adds the edited curves.

FixEnds
:   `No` or `Yes`. Default `Yes`. With `Yes`, the ends of each curve stay put.

Movement
:   `Free` or `CPlane`. Default `CPlane`: the move is constrained to the active construction plane.

## Results

Curves within the radius are edited. Curves the radius does not reach are left alone. The command reports `The falloff radius does not reach any selected curves.` if none are within reach, and `Offset must be greater than zero.` for a zero move. If the edit cannot be committed for every curve, the document is restored to its previous state.

## Tips and limitations

- The radius is measured in plan.
- Set a vertical construction plane and use `CPlane` movement to raise or lower a stretch of contour; use a horizontal one to push curves sideways.

## See also

- [mhLiftCurvesWithLine](mhliftcurveswithline.md)
- [mhSlopeCurveSection](mhslopecurvesection.md)
