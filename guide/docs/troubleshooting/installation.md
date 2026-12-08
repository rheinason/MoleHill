# Installation problems

## The plug-in does not load, or the panel is missing

MoleHill needs **Rhino 8 for Windows**. It does not load in Rhino 7 or on Mac.

1. Run `mhPanel`. If Rhino says the command is unknown, the plug-in is not loaded.
2. Run `_PlugInManager` and look for **MoleHill**. If it is listed but not loaded, select it and load it.
   Rhino shows the reason it could not load.
3. Run `_PackageManager` and check that MoleHill is installed. If not, install it (see [Installing](../getting-started/installing.md)) and restart Rhino.

## Windows blocked the file

Files downloaded from the internet carry a *Mark of the Web*, and Windows may block them. Rhino then refuses to load the plug-in.

1. Close Rhino.
2. In File Explorer, right-click `MoleHill.Rhino.rhp` ‣ **Properties**.
3. At the bottom of the **General** tab tick **Unblock**, then **OK**.
4. Do the same for `MoleHill.gha` and `MoleHill.Interop.dll`.
5. Start Rhino again.

This mainly affects a package or build you copied by hand. Installing from Rhino's Package Manager
normally avoids it.

![The Properties dialog for MoleHill.Rhino.rhp, with the Unblock checkbox in the Security note at the bottom of the General tab.](../images/troubleshooting/unblock-properties.webp){ .screenshot }

## Version mismatch

The Rhino plug-in (`.rhp`), the Grasshopper components (`.gha`) and the shared bridge (`MoleHill.Interop.dll`) must come from the **same MoleHill version**. They install together in one package. If you mixed versions, for example by copying a newer `.gha` over an older install, Grasshopper reports:

> MoleHill terrain bridge contract mismatch: Grasshopper expects version 4, Rhino provides *n*. Update both MoleHill plugins together.

Reinstall the package from Package Manager, restart Rhino, and remove any hand-copied MoleHill files.

Other messages:

> The MoleHill Rhino plugin is not loaded. Install and load the combined MoleHill package before using Terrain Snapshot.

Run `mhPanel` once so Rhino loads the plug-in, then recompute the Grasshopper component.

## Rhino 8 service releases

MoleHill needs Rhino 8 for Windows, service release 8.9 or later: it is built against Rhino 8.9's
programming interface, and the package is published for Windows only. It is developed and tested on the
current Rhino 8 releases, so a recent service release is the safest choice. If a Rhino update is followed by a load error, update MoleHill to the newest version from Package Manager and restart Rhino. If it still fails, report it with the Rhino build number from **Help ‣ About Rhinoceros** (see [Reporting bugs](reporting-bugs.md)).

## The `.gha` is locked and cannot be replaced

Rhino keeps `MoleHill.gha` open while it runs, so it cannot be overwritten or deleted.
Close Rhino completely (check Task Manager for a leftover `Rhino.exe`) and try again. Installing from
Package Manager handles this for you.

## "MoleHill requires model units"

The Rhino document's units must be a real length unit. Set **File ‣ Properties ‣ Units** to millimetres, metres, feet and so on, then retry. MoleHill prints *MoleHill requires model units. Set File > Properties > Units to a real length unit, then try again.* A document set to no units is refused on purpose, because lengths, tolerances and slopes would have no meaning.

## The MoleHill tab is missing in Grasshopper

- Restart Rhino after installing, then open Grasshopper.
- Check Grasshopper's **File ‣ Special Folders ‣ Components Folder** for `MoleHill.gha`, or that the package is installed.
- The **MoleHill ‣ Revit** tab is *meant* to be absent. It appears only inside Rhino.Inside.Revit.

## See also

- [Installing](../getting-started/installing.md)
- [Grasshopper overview](../grasshopper/index.md)
