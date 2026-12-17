# Triangulate

Builds the base terrain mesh from your points, contours, breaklines, an exact TIN mesh or a DEM, and trims it with boundaries.

!!! reference "Reference"
    Panel
    :   Modifiers tab, the pinned card at the bottom of the stack (it cannot be added from the Add Modifier list)

    Command
    :   `mhCreateTerrain` creates a terrain with this card, `mhImportGeoTiffTerrain` builds one from a GeoTIFF

    Grasshopper
    :   TIN Surface (pure constrained Delaunay, no quality refinement; quality lives in Remesh)

![Triangulate card on a new terrain with Points, Contours and Breaklines layers, an outer boundary, Additional Sources and Boundaries sections open and Contour Mode Auto.](../images/modifiers/triangulate-card.webp){ .screenshot }

## Usage

1. Create a terrain (`mhCreateTerrain`). Its **Triangulate** card is pinned at the bottom of the stack and is labelled **Pinned**.
2. Assign **Points**, **Contours** and **Breaklines** with the **Objects** and **Layers** pills. Any one of them is enough to build a mesh.
3. Optionally draw closed curves and assign them under **Boundaries** to trim the result.
4. Rebuild, or leave **Live** on.

A TIN mesh or a DEM can be used instead of loose points: see **Additional Sources**.

## Properties

The first three rows are always visible; the other groups are closed sections whose summary names what is set.

### Sources

Points
:   Points that become terrain vertices at their own height.

Contours
:   Contour curves. Their vertices set terrain height. **Contour Mode** controls whether the edges between them are kept.

Breaklines
:   Curves whose edges the mesh keeps. Each vertex sets the height along the edge.

### Additional Sources

Exact TIN Mesh
:   Optional exact triangle mesh source. When set, its topology is preserved and the point and curve inputs are ignored.

DEM Surface
:   Planar surface carrying a numeric GeoTIFF bitmap texture. Move the surface to control the DEM's project placement. The **GeoTIFF...** button creates a georeferenced Rhino surface textured with a numeric single-band GeoTIFF and assigns it as the DEM source; move the surface to align geographic and project coordinates.

### Boundaries

Closed curves that trim or clip. Each row has its own **Objects** and **Layers** pills.

Outer
:   Closed curves that trim the finished terrain to the regions they enclose in plan. Several separate curves keep every region (two carriageways, islands).

Hide
:   Closed curves whose interiors are removed from the finished terrain.

Show
:   Closed curves that restore regions removed by **Hide**, without extending beyond **Outer**.

Data Clip
:   Closed curves that clip the points, contours and breaklines before triangulation, so only data inside them is used. The **Rectangle** button draws a closed rectangle and uses it as the Data Clip boundary.

### Settings

Contour Mode
:   How contours are triangulated. Breaklines are kept in every mode. Default **Auto**.

    - **Auto**: keeps contour edges on smaller sets and samples only the vertices of dense ones. The edges are kept below 250,000 source vertices; above that, dense contour stations are treated as ordinary samples for speed. Fast for large sets.
    - **Exact**: keeps every contour segment as an edge. Exact, slower on large sets.
    - **Vertices**: samples contour vertices without inserting their edges. Fastest.

Minimize Flat Areas
:   Removes the flat triangles a contour triangulation leaves where a contour bends tightly (a spur or a valley head), at summits and in pits: there every corner of a triangle can sit on the same contour, so the triangle is level and slope analysis shows it as flat ground. Turned on, MoleHill adds points along the middle of each bend and gives them heights between the bend's contour and the next one, rising along the bend from its tip to where it opens onto the next contour. A closed contour with nothing inside rises (or falls) toward its middle by less than one contour interval. Contours stay exact; no contour edge is moved or split. A flat area open to the mesh border is left flat, because nothing says which way it should slope. Needs contour edges, so it has no effect when **Contour Mode** samples vertices only. Default off.

### Peel Border

Removes unwanted sliver triangles from the mesh border, where triangulating a point cloud tends to produce long, thin triangles across concave edges. Interior faces are never removed. The section summary shows **On** or **Off**.

Enabled
:   Remove unwanted triangles from the mesh border only. Interior faces are never candidates. Default on.

Max Edge
:   Edge length above which a border triangle may be peeled. Model units. `0` (default) chooses an automatic threshold from the mesh edge lengths.

Max Angle
:   Border triangles with an edge longer than **Max Edge** and an interior angle at or above this value are peeled. A true interior angle in degrees, up to 180. Default 170.

Slope Limit
:   Border triangles at or above this slope are peeled. `0` (default) disables slope-based peeling. Shown in your slope unit.

## Results

The collapsed card shows a summary such as `1 DEM · 40 points · 3 breaklines · 12 contours`. The card reports no result rows of its own.

## Tips and limitations

- Use **Exact** when every contour segment must survive as an edge; leave **Auto** for survey-sized sets.
- Choosing **Exact TIN Mesh** switches off every other source on this card.
- Peel Border only trims the outside edge. To trim by a shape, use **Outer**.
- Breaklines are kept in every **Contour Mode**.

## See also

- [Add Geometry](add-geometry.md) to add more points and curves later in the stack
- [Remesh](remesh.md) to even out the triangles
- [Breaklines](../concepts/breaklines.md)
- [The build stack](../concepts/build-stack.md)
