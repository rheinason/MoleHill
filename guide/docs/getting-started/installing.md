# Installing

MoleHill is installed from Rhino's Package Manager. One package contains the Rhino plug-in, the
Grasshopper components and the Rhino.Inside.Revit components, so there is only one thing to install.

!!! reference "Reference"
    Rhino command
    :   `_PackageManager`, `mhPanel`
    Requires
    :   Rhino 8 for Windows

## Requirements

- Rhino 8 for Windows. MoleHill is built for Rhino 8 and is not available for earlier versions.
- The document's **model units** must be a real length unit (millimetres, metres, feet and so on).
  A document set to "None" or "Unitless" is refused, and MoleHill prints
  *MoleHill requires model units. Set File > Properties > Units to a real length unit, then try again.*
  in the command line. Set the units before you create a terrain.
- Revit 2025 or later with Rhino.Inside.Revit, only if you want the Toposolid components.

## Install

1. In Rhino, run the command `_PackageManager`.
2. Search for `MoleHill`.
3. Select it and click **Install**.
4. Restart Rhino when it asks.

<!-- shot: getting-started/package-manager | Rhino Package Manager dialog with MoleHill found by search, Install button visible -->
<!-- verify: exact button names and the restart prompt in Rhino 8's Package Manager dialog; and whether -beta versions need a "pre-release" toggle to appear in search -->

### Beta and stable versions

MoleHill is published as a series of `-beta` releases and, from time to time, a stable release. The
version in the Package Manager is the one you are running; see the project's
[changelog](https://github.com/rheinason/MoleHill/blob/main/CHANGELOG.md) for what each one changed.
At the time of writing the current release is **1.7.1-beta**.

A beta is a working release, but its file format can move forward between
versions. A document saved by a newer MoleHill may open read-only, or not at all, in an older one, so
keep a copy of important files before updating or trying a beta.

## Open the panel

Run the command `mhPanel`. The MoleHill panel opens docked in Rhino. You can also open it from
Rhino's **Panels** list, where it is named **MoleHill**, and dock it like any other panel.

![The Rhino window with the MoleHill panel docked at the right of an empty document, showing the empty "Create a terrain to start" state.](../images/getting-started/panel-docked.webp){ .screenshot }

`mhCreateTerrain` also opens the panel, after creating a terrain from your current selection. See
the [Quick Start](quick-start.md).

## What is installed

| Part | Where you meet it |
|------|-------------------|
| Rhino plug-in | The **MoleHill** panel and the `mh...` commands. Type `mh` in the command line to list them. |
| Grasshopper components | The **MoleHill** tab in Grasshopper. See [Grasshopper](../grasshopper/index.md). |
| Rhino.Inside.Revit components | A **MoleHill > Revit** tab with **Write Toposolids** and **Inspect Toposolids**. It appears only inside Rhino.Inside.Revit and stays hidden in plain Rhino. |

<!-- verify: the Revit components are labelled unverified in a Revit host in the README; keep this row's wording cautious until verified -->

The Grasshopper components need no separate installation. Restart Grasshopper (or Rhino) after the
first install and look for the **MoleHill** tab.

## If Windows blocks the plug-in

Files that arrive through a browser or a synced folder can carry Windows' "Mark of the Web", and Rhino
then refuses to load them. This mostly affects people who copy a `.rhp` or `.gha` file by hand. If Rhino
reports that it could not load MoleHill:

1. Find the file in Windows Explorer (`MoleHill.Rhino.rhp`, or `MoleHill.gha` in
   `%AppData%\Grasshopper\Libraries\`).
2. Right-click it and choose **Properties**.
3. Tick **Unblock** at the bottom of the General tab and click **OK**.
4. Restart Rhino.

## Updating

Run `_PackageManager` again. When a newer version is available, the Package Manager offers to update.
Close Grasshopper definitions you care about first, and restart Rhino afterwards so the new version
loads. Your terrains are stored in your `.3dm` files and are not affected by an update, apart from
the version note above.

## Uninstalling

Run `_PackageManager`, select MoleHill in the installed list and uninstall it, then restart Rhino.
Terrains in your files are kept as data, but they are not shown or rebuilt without the plug-in. To keep
the geometry, run [`mhConvertToRhino`](../commands/mhconverttorhino.md) on each terrain before you
uninstall.

## Installing from source

If you build MoleHill yourself, load `MoleHill.Rhino.rhp` with `_PlugInManager` and copy `MoleHill.gha`
into `%AppData%\Grasshopper\Libraries\`. The repository's README has the build commands. Most users
should use the Package Manager.

## Next

[Quick Start](quick-start.md)
