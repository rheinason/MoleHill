# Deconstruct Terrain

Opens a MoleHill Terrain into an ordinary mesh, curves, zone trees and text, so you can edit them with any Grasshopper component.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Terrain ‣ Deconstruct Terrain

    Nickname
    :   `DeTerrain`

    Panel
    :   No direct equivalent. It is the inverse of [Construct Terrain](construct-terrain.md).

<!-- shot: grasshopper/deconstruct-terrain-canvas | Deconstruct Terrain fed by Terrain Snapshot, with Mesh, Breaklines and Zones outputs wired to Mesh and Curve previews; the Zones output showing a tree of two branches -->

## Usage

1. Wire a **Terrain** into the single input. A plain mesh also works: it is read as a terrain with no
   breaklines or zones.
2. Use the outputs you need. **Mesh** and **Breaklines** are ordinary geometry. **Zones** is a tree
   with one branch per zone.

To edit and put it back, wire the outputs through your edit and into
[Construct Terrain](construct-terrain.md). See the
[deconstruct-edit-construct pattern](index.md#deconstruct-edit-construct).

All geometry on the outputs is a copy. Changing it never changes the terrain it came from.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Terrain | `T` | Terrain | Item | | A MoleHill Terrain, or an ordinary mesh. Required. |

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Mesh | `M` | Mesh | Item | Final terrain mesh. |
| Breaklines | `B` | Curve | List | Hard terrain edges or creases. |
| Zones | `Z` | Curve | Tree | Zone outlines. One zone per branch. |
| Zone Names | `ZN` | Text | List | Zone names in branch order. |
| Name | `N` | Text | Item | Terrain display name. |
| Key | `K` | Text | Item | Stable source key, when there is one. |
| Revision | `R` | Integer | Item | Applied build number. A number beyond the range of an integer is clamped; use **Revision 64**. |
| Diagnostics | `D` | Text | List | Source and processing messages. |
| Zone Keys | `ZK` | Text | List | Stable zone keys in branch order. |
| Revision 64 | `R64` | Text | Item | Lossless 64-bit revision, as text. |
| Unit System | `U` | Text | Item | Source Rhino model unit system. |
| Meters Per Unit | `MPU` | Number | Item | Metres represented by one model unit. |
| Local To World | `X` | Transform | Item | Project-local to real-world transform. |
| Has Project Base | `PB` | Boolean | Item | Whether `Local To World` is a saved MoleHill Project Base. |
| Zone Stack Indices | `ZI` | Integer | List | Original zone stack positions, in branch order. |
| Zone Enabled | `ZE` | Boolean | List | Whether each zone is enabled, in branch order. |
| Zone Elevation Priority | `ZEP` | Boolean | List | Whether each zone orders overlaps by input elevation. |
| Zone Colors ARGB | `ZC` | Integer | List | Zone display colours as signed ARGB integers. |
| Zone Color Override | `ZCO` | Boolean | List | Whether each zone overrides its layer colour. |
| Zone Layers | `ZL` | Text | List | Output layer hints, in branch order. Empty text where a zone has none. |
| Zone Materials | `ZM` | Text | List | Output material hints, in branch order. Empty text where a zone has none. |
| Zone Split | `ZS` | Boolean | List | Split-to-separate-mesh hints, in branch order. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Input is not a MoleHill Terrain or mesh. | Error | The wire carries something else. Connect a Terrain output, or a mesh. |

## Tips

- A zone with no boundaries still occupies a branch, so branch positions line up with the name,
  key and flag lists.
- Zone outlines are only data here. Deconstructing never cuts the mesh. To get one mesh per
  zone use [Partition Terrain](partition-terrain.md).

## See also

- [Construct Terrain](construct-terrain.md)
- [Partition Terrain](partition-terrain.md)
- [MoleHill Terrain Snapshot](terrain-snapshot.md)
