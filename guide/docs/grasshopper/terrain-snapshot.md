# MoleHill Terrain Snapshot

Reads the latest finished terrain from the MoleHill panel into your Grasshopper graph and keeps it up to date.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Terrain ‣ MoleHill Terrain Snapshot

    Nickname
    :   `Terrain Snapshot`

    Panel
    :   The terrain selected in the panel's terrain picker. Its Modifiers, Zones and Triangulate inputs all feed the snapshot.

<!-- shot: grasshopper/terrain-snapshot-canvas | Terrain Snapshot component on the canvas beside a Panel, status message line reading "Live: Hill", outputs Terrain and Name wired to a Deconstruct Terrain -->

## Usage

1. Build a terrain in the Rhino panel and let it finish building.
2. Add **MoleHill Terrain Snapshot** to the canvas.
3. Right-click it and choose **Choose MoleHill terrain**, then pick the terrain by name.
4. Wire its **Terrain** output into any component that takes a Terrain, such as
   [Deconstruct Terrain](deconstruct-terrain.md) or [Partition Terrain](partition-terrain.md).

From then on the component re-solves whenever the terrain finishes a new build. Edit a curve in Rhino
and the graph downstream follows.

Under the component's name it shows what it is following:

| Shows | Meaning |
|-------|---------|
| `Live: <name>` | Bound to that terrain. |
| `Live: choose terrain` | Nothing chosen yet. |
| `Following panel selection` / `Following: <name>` | Follows whichever terrain is selected in the panel. |
| `Input: <name>` | The **Terrain** text input is overriding the menu. |
| `Frozen: <name>` | A frozen copy is being used. |
| `Frozen · source changed: <name>` | A frozen copy whose source terrain has since changed. |

## Menu

Right-click the component for these items.

Choose MoleHill terrain
:   Lists the terrains of the active Rhino document and binds the component to the one you pick.
    A terrain whose name is not unique is listed with the first four characters of its identifier.
    The binding is saved with the Grasshopper file and survives renaming the terrain.

Follow panel selection
:   Instead of one fixed terrain, the component follows whichever terrain is selected in the panel.

Freeze completed terrain
:   Copies the last finished terrain into the Grasshopper file and stops listening to the panel. The
    graph then solves without Rhino's terrain being present.

Refresh frozen terrain
:   Re-reads the terrain once from its source and keeps the component frozen.

Resume live terrain
:   Discards the frozen copy and goes back to live updates.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Terrain | `T` | Text | Item | empty | Optional terrain name or identifier (GUID). Empty uses the terrain chosen from the menu, or the panel's selection in follow mode. If two terrains share a name, give the GUID. |

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Terrain | `T` | Terrain | Item | The live MoleHill Terrain snapshot. |
| Name | `N` | Text | Item | The terrain's name. |
| Revision | `R` | Integer | Item | The applied final build number. |
| Diagnostics | `D` | Text | List | The terrain's build messages. |
| Key | `K` | Text | Item | Stable terrain key. |
| Revision 64 | `R64` | Text | Item | The revision as text, for builds numbered beyond the range of an integer. |
| Unit System | `U` | Text | Item | The model unit system the terrain was built in. |
| Meters Per Unit | `MPU` | Number | Item | Metres represented by one model unit. |
| Local To World | `X` | Transform | Item | The transform from project-local to real-world coordinates. |
| Has Project Base | `PB` | Boolean | Item | True when `Local To World` is the terrain's saved Project Base. |
| Status | `St` | Text | Item | `Current`, `Rebuilding`, `Failed`, `Unavailable`, `Frozen` or `FrozenSourceChanged`. |
| Fingerprint | `Fp` | Text | Item | A SHA-256 fingerprint of the terrain's content and source geometry. It changes whenever the result changes. |

## What it will and will not hand over

Snapshot only returns a **completed final** build. It never hands over a preview. While the panel
shows a preview, or before the terrain has built at all, the status is `Unavailable` and the
message says to wait for the final build, so the geometry downstream never silently changes from
approximate to final.

While the terrain is rebuilding, or its last build failed, the component keeps the last completed
terrain on its output and raises a warning. The status output says `Rebuilding` or `Failed`.

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| No active Rhino document. | Error | Open a Rhino document. |
| The MoleHill Rhino plugin is not loaded. Install and load the combined MoleHill package before using Terrain Snapshot. | Error | Run `mhPanel` once so Rhino loads the plug-in, or reinstall the package. See [Installation problems](../troubleshooting/installation.md). |
| MoleHill terrain bridge contract mismatch: Grasshopper expects version 4, Rhino provides *n*. Update both MoleHill plugins together. | Error | The Rhino plug-in and the Grasshopper components come from different versions. Reinstall the package and restart Rhino. |
| Choose a MoleHill terrain from the component menu or supply the Terrain text input. | Warning | Nothing is bound yet. Use **Choose MoleHill terrain**. |
| No terrain is selected in the MoleHill panel. | Warning | In follow mode with nothing selected in the panel. |
| No MoleHill terrain matches '*text*'. | Warning | The Terrain input names no terrain in the document. Check the spelling, or use the GUID. |
| Terrain '*name*' has no completed build to snapshot. | Warning | Build the terrain in the panel. |
| Terrain '*name*' is showing a preview. Wait for its final MoleHill build before taking a snapshot. | Warning | Wait for the rebuild to finish, or press **Rebuild**. |
| The bound MoleHill Rhino document is not open. Open the source document to resume this reference. | Error | A saved binding points at a Rhino file that is not open. |
| Several open Rhino documents share this MoleHill document identity. Close the copies or choose the intended terrain again. | Error | Two copies of one file are open. Close one, or choose the terrain again from the menu. |
| This saved terrain binding has no document identity. Choose the terrain again from the menu. | Error | A binding saved by an older version. Choose again. |
| Could not compare the frozen terrain with its source: *reason* | Warning | Freezing still works; only the source-changed check failed. |

## Tips and limitations

- Snapshot binds by the terrain's identity, not its position in the list. Renaming a terrain in Rhino
  updates the component's displayed name.
- Use **Freeze completed terrain** before sending a definition to someone who does not have the Rhino
  file open. Use **Refresh frozen terrain** to update the copy deliberately.
- Snapshot needs the Rhino plug-in. A graph that uses only Construct Terrain and the other
  components does not.

## See also

- [Deconstruct Terrain](deconstruct-terrain.md)
- [Partition Terrain](partition-terrain.md)
- [Grasshopper overview](index.md)
- The `TerrainSnapshotBranches.gh` example, in `examples/Grasshopper` in the repository, wires two independent snapshots into Deconstruct Terrain.
