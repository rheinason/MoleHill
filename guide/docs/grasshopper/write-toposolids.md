# Write Toposolids

Creates or updates one Revit Toposolid for each prepared terrain package, and writes the terrain's zones as subdivisions.

!!! warning "Rhino.Inside.Revit only, not yet verified in Revit"
    This component runs **only inside Rhino.Inside.Revit** (Revit 2025 or later). In plain Rhino it does
    not appear on the ribbon. It has not yet been run against a real Revit host. Treat the first runs as
    a test on a copy of your model, and report what you see (see
    [Reporting bugs](../troubleshooting/reporting-bugs.md)).

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Revit ‣ Write Toposolids (visible only in Rhino.Inside.Revit)

    Nickname
    :   `Write Topo`

    Panel
    :   None. Fed by [Prepare Toposolid](prepare-toposolid.md).

<!-- shot: grasshopper/write-toposolids-canvas | Partition Terrain -> Prepare Toposolid -> Write Toposolids with a Boolean Toggle on Run, Revit Toposolid Type and Level parameters wired, Report in a Panel; captured inside Revit -->

## Usage

1. Build the chain: MoleHill Terrain Snapshot or Construct Terrain, then optionally
   [Partition Terrain](partition-terrain.md), then any ordinary transforms to put the terrain in
   project or shared coordinates, then [Prepare Toposolid](prepare-toposolid.md).
2. Wire the **Preparation** output into **Preparation**. That one wire is all a package needs.
3. Wire a **Toposolid Type** and a **Level** (Revit elements) for any Toposolid that does not exist yet.
4. Leave **Run** off first. The component only validates, and says *Validated only. Set Run to write to Revit.*
5. Switch **Run** on to write.

### What happens on a write

- Each Toposolid is matched to its Revit element by the terrain's **key**, stored on the element.
- **Same fingerprint:** the element is left alone.
- **Changed fingerprint:** a replacement is made first, with the old element's type, level and any
  **Preserve Parameters**. The old element is deleted last. The whole step is one undo in Revit.
- **A key missing from the run** never deletes anything.
- **Subdivisions** are matched by host and zone key. If a kept Toposolid has subdivisions this run
  does not recreate (a removed zone, one drawn by hand, or any when **Subdivisions** is off),
  the write is refused before anything changes and the report names it.
- The type or level you wire is checked against the Revit document first. One from another project, or of the wrong kind, is an error before anything is written.
- Units convert from **Meters Per Unit** to Revit's internal units exactly once.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Run | `R` | Boolean | Item | false | Write to Revit. While off, the packages are only validated. |
| Preparation | `P` | Generic | List | | Packages from Prepare Toposolid; one Toposolid each. |
| Toposolid Type | `T` | Generic | Item | | Toposolid type for new Toposolids. A replacement keeps its predecessor's type. Optional. |
| Level | `L` | Generic | Item | | Level for new Toposolids. A replacement keeps its predecessor's level. Optional. |
| Subdivisions | `S` | Boolean | Item | true | Also write each package's zones as subdivisions. |
| Subdivision Type | `ST` | Generic | Item | | Optional Toposolid type for subdivisions. Empty uses Revit's default. Optional. |
| Preserve Parameters | `PP` | Text | List | | Instance parameters copied onto a replacement Toposolid. Optional. |

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Toposolids | `T` | Generic | List | The Toposolid for each package, in input order. |
| Subdivisions | `S` | Generic | Tree | Subdivisions written for each package, one branch per Toposolid. |
| Report | `I` | Text | List | What was created, replaced or kept. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Item *n* is not a Prepare Toposolid package. Connect its Preparation output. | Error | Wire the **Preparation** output, not a mesh or Terrain. |
| Revit is not available. This component runs inside Rhino.Inside.Revit. | Error | You are not inside Revit. |
| Nothing was written: *reason* | Error | The write was aborted. Nothing in Revit changed. |
| Validated only. Set Run to write to Revit. | Remark | **Run** is off. |
| Validation errors on the packages, types or levels | Error | Listed one per line. Nothing is written. |

## Limits

- Revit builds its own surface from the points, so a MoleHill breakline is not guaranteed to be an edge.
- Subdivisions written by the older Python adapters are keyed differently and will not be matched. Delete them once and let this component recreate them.

## See also

- [Prepare Toposolid](prepare-toposolid.md)
- [Inspect Toposolids](inspect-toposolids.md)
- [Partition Terrain](partition-terrain.md)
