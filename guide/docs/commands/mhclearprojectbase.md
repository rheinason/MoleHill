# mhClearProjectBase

Deletes the saved project base. No geometry is moved.

!!! reference "Reference"
    Command
    :   `mhClearProjectBase`

    Rhino toolbar button
    :   None of its own. It is the right-click macro of the **Orient To Origin** button (Document tab), tooltip "Clear Project Base (does not move geometry)".

    Related panel
    :   None

## Usage

Type `mhClearProjectBase`. There are no prompts and no options.

## Results

The saved mapping (`MoleHill_ProjectBase`) is removed and the command line reports `cleared the saved project base. Document geometry and legacy CPlanes were not moved or deleted.` Older named planes `FOTM` and `Georef` are not deleted; they are no longer used as a fallback until you orient again. If nothing was saved, it reports `no saved project base was found.`

## Tips and limitations

- Afterwards the conversion and georeferenced import and export commands have nothing to work from until you run [mhOrientToOrigin](mhorienttoorigin.md) again.
- Geometry stays where it is, so the link between local and real-world coordinates is lost. Convert what you need first.

## See also

- [mhOrientToOrigin](mhorienttoorigin.md)
- [Georeference](../concepts/georeference.md)
