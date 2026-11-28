# Partition Terrain

Cuts one terrain along closed zone outlines into separate terrain pieces whose neighbouring edges share exactly the same vertices.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Terrain ‣ Partition Terrain

    Nickname
    :   `Partition`

    Panel
    :   Zones tab. In the panel, zones can split a terrain into separate meshes. This component is the explicit Grasshopper version.

<!-- shot: grasshopper/partition-terrain-canvas | Partition Terrain with a Terrain Snapshot on Terrain, Zones left empty so the embedded zones are used, Terrains output into a Deconstruct Terrain and Meshes output into a Mesh preview with each piece in a different colour -->

## Usage

1. Wire a **Terrain** (or an ordinary mesh).
2. Either wire **Zones**, a tree of closed curves with one zone per branch, or leave it empty to use
   the zones the Terrain already carries.
3. Read the pieces from **Terrains** (typed, with breaklines) or **Meshes** (plain meshes). Both come
   out on the same tree paths as the zones went in.

The outlines are inserted into the terrain once, and every piece is taken from that one result. Two
neighbouring pieces therefore have exactly the same vertices along their seam, with no gaps and no
slivers. This is what you want before sending each piece on to its own Revit Toposolid.

Where zones overlap, the later branch wins. If a zone's **Zone Elevation Priority** is on (as it is
for any zone you wire in yourself), a curve's height also helps order overlapping zones. A zone made
of several outlines is classified by odd and even containment, so a curve inside another is a hole.

**Remainder** is everything outside all zones and inside zone holes.

Breaklines on the input are clipped to each piece, so a piece keeps only the breaklines that lie on it.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Terrain | `T` | Terrain | Item | | MoleHill Terrain, or an ordinary TIN mesh. Required. |
| Zones | `Z` | Curve | Tree | | Closed partition outlines, one output terrain per tree branch. When omitted, the Terrain's embedded zones are used. |
| Names | `N` | Text | List | | Optional names for the pieces, in branch order. Unnamed pieces are `Zone 1`, `Zone 2` and so on. |
| Remainder | `R` | Boolean | Item | true | Output the terrain outside all zones. |
| Tolerance | `Tol` | Number | Item | 0 | Boundary insertion tolerance. 0 uses the Rhino document tolerance. |
| Keys | `K` | Text | List | | Optional stable zone keys in branch order. When omitted, tree paths are used. |

Zones, Names, Remainder, Tolerance and Keys are optional.

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Terrains | `T` | Terrain | Tree | Partitioned MoleHill Terrains on the same paths as the zone input. |
| Meshes | `M` | Mesh | Tree | The same pieces as ordinary meshes. |
| Remainder | `R` | Terrain | Item | The terrain outside all zones, when requested and not empty. Named `<terrain name> Remainder`. |
| Report | `I` | Text | List | A summary line and a note for each zone that was skipped or covered nothing. |

Each piece takes its name from **Names** (or `Zone n`), and its key is the parent terrain's key joined
to the zone key, for example `Site/Garden`. The pieces keep the parent's units, revision and Project Base.

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Input is not a MoleHill Terrain or mesh. | Error | Wire a Terrain or mesh into **Terrain**. |
| Provide closed zone curves or a MoleHill Terrain containing zones. | Error | **Zones** is empty and the Terrain carries no zones. |
| Zone keys must be unique. Duplicates: *keys* | Error | Two zones share a key. Fix **Keys**, or leave it empty. |
| No valid closed zone boundaries were found. | Error | Every outline was open or invalid. |
| *Name*: skipped the entire region because one boundary is invalid (open or invalid boundary). | Warning | One curve of that zone is not a closed curve. The whole zone is skipped. Close the curve. |
| *Name*: disabled zone skipped for partitioning. | Report line | A carried zone has its enabled flag off. |
| *Name*: boundary does not cover any terrain faces. | Report line | The outline lies outside the terrain, or is smaller than a face. |
| Terrain partition failed. | Error | The cut could not be completed. The component adds the reason when it has one. Check that the outlines are clean closed curves that do not cross each other unintentionally. |

The first line of **Report** reads *Inserted n boundaries once; created n terrain pieces from n shared-topology faces.*

## Tips

- An empty tree on **Zones** is not the same as an unwired input. With nothing wired the terrain's own zones are used.
- Partition before [Prepare Toposolid](prepare-toposolid.md) when each region should become its own Revit Toposolid.
- The pieces follow the line you drew rather than snapping to the terrain's existing edges.

## See also

- [Construct Terrain](construct-terrain.md), which carries zones
- [Prepare Toposolid](prepare-toposolid.md)
- [Zones](../zones/index.md)
