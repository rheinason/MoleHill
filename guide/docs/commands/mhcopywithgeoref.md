# mhCopyWithGeoref

Copies selected local geometry to the clipboard at real-world coordinates, ready to paste into a file that is already at real-world coordinates.

!!! reference "Reference"
    Command
    :   `mhCopyWithGeoref`

    Rhino toolbar button
    :   None of its own. It is the right-click macro of the **Export With Georef** button (Document tab).

    Related panel
    :   None

## Usage

1. At **Select geometry to copy at real-world coordinates**, select objects and press ++enter++. A project base must be saved.
2. Switch to the destination file and use Rhino's ordinary **Paste**.

## Results

Detached copies are moved through the project base mapping and placed on the clipboard; the copies are then discarded. Your source objects, their IDs, your selection and the document's modified state are untouched. The command line reports `copied at real-world coordinates. Use Paste in the real-world file, or mhImportWithGeoref Paste in a local project.`

## Tips and limitations

- For a destination modelled near its own saved local origin, use [mhImportWithGeoref](mhimportwithgeoref.md) with `Paste` instead of ordinary Paste, so the destination's own mapping is applied.

## See also

- [mhExportWithGeoref](mhexportwithgeoref.md)
- [mhImportWithGeoref](mhimportwithgeoref.md)
