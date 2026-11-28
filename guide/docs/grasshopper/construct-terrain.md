# Construct Terrain

Packages an ordinary mesh, breaklines and zone outlines as one MoleHill Terrain value.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Terrain ‣ Construct Terrain

    Nickname
    :   `Terrain`

    Panel
    :   No direct equivalent. It is the inverse of [Deconstruct Terrain](deconstruct-terrain.md).

<!-- shot: grasshopper/construct-terrain-canvas | Construct Terrain with a TIN Surface mesh on Mesh, a curve parameter on Breaklines and two zone outlines on Zones as separate branches, Name panel reading "Hill" -->

## Usage

1. Wire a terrain **Mesh** (a 2.5D triangle mesh, for example from [TIN Surface](tin-surface.md)).
2. Optionally wire **Breaklines**, the curves the mesh keeps as edges.
3. Optionally wire **Zones**: a tree of closed curves where each branch is one zone.
4. Optionally name it with **Name** and give it a stable **Key**.

The **Terrain** output now carries all of that on one wire and can go into the grading, surface and
partition components.

Most inputs after **Name** are details that [Deconstruct Terrain](deconstruct-terrain.md) hands out
and that you only wire here to put them back after editing. For a new terrain you rarely need them.

## Zones

Each tree branch is one zone. Several closed outlines in a branch are classified by odd and even
containment: a curve inside another is a hole in it, and separate curves are separate parts of the
same zone. A zone is only region data. It does **not** split the terrain. Use
[Partition Terrain](partition-terrain.md) for that.

Zones left without a name are called `Zone 1`, `Zone 2` and so on, in branch order. A zone with no
key uses its tree path as its key.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Final 2.5D terrain mesh. Required. |
| Breaklines | `B` | Curve | List | | Optional hard terrain edges or creases. |
| Zones | `Z` | Curve | Tree | | Optional closed zone outlines. Each tree branch defines one zone. |
| Zone Names | `ZN` | Text | List | | Optional zone names, in branch order. |
| Name | `N` | Text | Item | `Terrain` | Terrain display name. |
| Key | `K` | Text | Item | empty | Optional stable source key. |
| Zone Keys | `ZK` | Text | List | | Optional stable zone keys in branch order. |
| Revision 64 | `R64` | Text | Item | `0` | Optional source revision, as a signed 64-bit integer written as text. |
| Diagnostics | `D` | Text | List | | Optional source and processing messages to carry along. |
| Unit System | `U` | Text | Item | the document's | Source model unit system. Normally left empty. |
| Meters Per Unit | `MPU` | Number | Item | 0 | Metres represented by one model unit. 0 uses the document's. |
| Local To World | `X` | Transform | Item | | Optional project-local to real-world transform. |
| Has Project Base | `PB` | Boolean | Item | false | Whether `Local To World` is a saved MoleHill Project Base. Ignored unless a transform is wired. |
| Zone Enabled | `ZE` | Boolean | List | | Enabled state for each zone branch. A zone without an entry is enabled. |
| Zone Elevation Priority | `ZEP` | Boolean | List | | Use input elevation to order overlapping zones. A zone without an entry has it on. |
| Zone Colors ARGB | `ZC` | Integer | List | | Zone display colours as signed ARGB integers. A zone without an entry gets a default green. |
| Zone Color Override | `ZCO` | Boolean | List | | Override the source layer colour for each zone. Off when missing. |
| Zone Layers | `ZL` | Text | List | | Optional output layer hint for each zone. |
| Zone Materials | `ZM` | Text | List | | Optional output material hint for each zone. |
| Zone Split | `ZS` | Boolean | List | | Native split-to-separate-mesh hint. Partitioning in Grasshopper stays an explicit step. A zone without an entry has it on. |
| Zone Stack Indices | `ZI` | Integer | List | | Original zone stack positions, in branch order. A zone without an entry uses its branch position. |

All inputs except **Mesh** are optional.

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Terrain | `T` | Terrain | Item | MoleHill Terrain data. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Revision 64 must be a signed 64-bit integer. | Error | The text in **Revision 64** is not a whole number. Leave it at `0`, or feed the **Revision 64** output of a Deconstruct Terrain. |
| Terrain mesh is empty or invalid. | Error | The mesh has fewer than three vertices, no faces, or is not a valid Rhino mesh. |

## Tips

- Construct Terrain does not check that the mesh is a 2.5D terrain. Downstream grading expects a
  triangle mesh with a single height at every point in plan.
- To round-trip a terrain with its zone settings intact, wire every output of Deconstruct Terrain
  into the input of the same name here.

## See also

- [Deconstruct Terrain](deconstruct-terrain.md)
- [Partition Terrain](partition-terrain.md)
- [Grasshopper overview](index.md)
