# Reporting bugs

A report with a case someone else can run is the most useful thing you can send.

## What to include

1. **The MoleHill version.** Rhino's Package Manager shows it.
2. **The Rhino 8 build.** **Help ‣ About Rhinoceros**.
3. **What you expected and what happened.** Include the Status card text.
4. **A repro case.** Use **Copy Case** on the Status card.

## Copy Case

The Status card at the bottom of the panel has two buttons:

Copy Log
:   Copies the full build log to the clipboard.

Copy Case
:   Exports a repro case bundle of the terrain definition and its inputs and copies the path. When it can, it also copies a runnable test for the developers.

Attach the bundle to the issue. Remove any project data you cannot share before you do.

![The Status card expanded, with the build log and the Copy Log and Copy Case buttons beneath it.](../images/troubleshooting/copy-case-buttons.webp){ .screenshot }

## Where to report

Open an issue on the project's GitHub page, <https://github.com/rheinason/MoleHill>, using the bug template. Security problems should follow the repository's `SECURITY.md` instead of the public tracker.

## Revit

The Revit components have not been verified in a Revit host. Reports from real Revit sessions are very welcome. Include the Revit and Rhino.Inside.Revit versions and the Write Toposolids **Report** output.

## See also

- [Build problems](building.md)
- [Installation problems](installation.md)
