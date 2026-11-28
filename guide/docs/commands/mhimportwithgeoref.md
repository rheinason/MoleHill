# mhImportWithGeoref

Imports or pastes geometry that is at real-world coordinates and moves it into the local model, using the saved project base.

!!! reference "Reference"
    Command
    :   `mhImportWithGeoref`

    Rhino toolbar button
    :   **Import With Georef** (Document tab)

    Related panel
    :   None

## Usage

1. Type `mhImportWithGeoref`. A project base must be saved; otherwise the command says so.
2. At **Import geometry with georef**, choose `Paste` or `File`.
    - `Paste` runs Rhino's Paste on what is on the clipboard.
    - `File` opens the **Import Georeferenced Rhino File** dialog and imports the chosen file.
3. If you pasted, or the importer left nothing detectable, the prompt **Select imported objects to remap** asks you to select them.

## Results

Every newly added model-space object is moved by the inverse of the project base mapping, including hidden and individually locked objects. Layout (page-space) geometry is left alone. If the import or the transform fails, every object the import added is removed and your earlier selection is restored.

## Tips and limitations

- Objects on locked layers fail with an explicit message to unlock and retry; MoleHill does not override layer locks.
- To copy out of a local file at real-world coordinates, use [mhCopyWithGeoref](mhcopywithgeoref.md); then `Paste` here in another local project.

## See also

- [mhExportWithGeoref](mhexportwithgeoref.md)
- [mhCopyWithGeoref](mhcopywithgeoref.md)
- [Georeference](../concepts/georeference.md)
