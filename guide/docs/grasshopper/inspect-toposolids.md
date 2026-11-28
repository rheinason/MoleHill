# Inspect Toposolids

Reads MoleHill's identity and the editable shape of Revit Toposolids back into Grasshopper.

!!! warning "Rhino.Inside.Revit only, not yet verified in Revit"
    This component runs **only inside Rhino.Inside.Revit** (Revit 2025 or later) and is hidden in plain
    Rhino. It has not yet been run against a real Revit host.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Revit ‣ Inspect Toposolids (visible only in Rhino.Inside.Revit)

    Nickname
    :   `Inspect Topo`

    Panel
    :   None.

<!-- shot: grasshopper/inspect-toposolids-canvas | Inspect Toposolids fed by a Revit Toposolids parameter, Keys, Fingerprints and Is Subdivision in Panels; captured inside Revit -->

## Usage

1. Wire Revit **Toposolids** or subdivisions, for example the **Toposolids** output of
   [Write Toposolids](write-toposolids.md).
2. Read the outputs. **Keys** and **Fingerprints** show the MoleHill identity written on each element, and are empty for a Toposolid MoleHill did not write.
3. Optionally set **Meters Per Unit** for the output geometry. Empty uses the Rhino document's units.

Use it to check what is in Revit before a write, and to bring a Toposolid's sketch profile and shape points back as Rhino geometry.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Toposolids | `T` | Generic | List | | Revit Toposolids or subdivisions. |
| Meters Per Unit | `MPU` | Number | Item | document units | Metres per output unit. Optional. |

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Keys | `K` | Text | List | MoleHill key; empty for a Toposolid MoleHill did not write. |
| Fingerprints | `F` | Text | List | Geometry fingerprint written with the key. |
| Is Subdivision | `S` | Boolean | List | True for a subdivision of another Toposolid. |
| Type Ids | `TI` | Integer | List | Toposolid type element id. |
| Level Ids | `LI` | Integer | List | Level element id. |
| Host Ids | `HI` | Integer | List | Host Toposolid id of a subdivision; -1 otherwise. |
| Profiles | `P` | Curve | Tree | Sketch profile edges, one branch per Toposolid. |
| Shape Points | `SP` | Point | Tree | Shape-editing points, one branch per Toposolid. |
| Report | `I` | Text | List | One line per Toposolid. |

An element id larger than a Grasshopper integer reads as -1.

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Revit is not available. This component runs inside Rhino.Inside.Revit. | Error | You are not inside Revit. |
| Item *n* is not a Revit Toposolid. | Warning | That item is skipped. |

## See also

- [Write Toposolids](write-toposolids.md)
- [Prepare Toposolid](prepare-toposolid.md)
