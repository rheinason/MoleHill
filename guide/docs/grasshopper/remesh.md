# Remesh

Re-triangulates a terrain mesh to a target edge length or triangle quality, keeping the curves you give it as edges.

!!! reference "Reference"
    Tab
    :   MoleHill ‣ Surface ‣ Remesh

    Nickname
    :   `Remesh`

    Panel
    :   Modifiers ‣ Add ‣ Remesh. See [Remesh](../modifiers/remesh.md).

<!-- shot: grasshopper/remesh-canvas | Remesh with a TIN Surface mesh, a Number Slider on Edge Length at 2, Mode panel reading isotropic and Crease Angle 10; viewport comparing before and after wireframe -->

## Usage

1. Wire the **Mesh** to refine, or a **Terrain**.
2. Wire any **Constraints**: curves that must stay as mesh edges. If you wire a Terrain and leave this
   empty, the Terrain's breaklines are used.
3. Choose a **Mode** and set the sizes below.

### Mode

`rebuild` is the default, so graphs saved before the second mode existed give the same result.

rebuild
:   A fresh constrained re-triangulation. It is controlled by **Edge Length** or **Max Area**, and **Min Angle**.
    **Max Area** wins if both sizes are set. An **Edge Length** alone is turned into the area of an
    equilateral triangle with that side.

isotropic
:   The panel's default Remesh engine. It aims for even edge lengths at the **Edge Length** you set
    (0 keeps the density the mesh already has). Folds sharper than **Crease Angle** and steep walls are kept
    as edges, and your **Constraints** are kept.

If both **Max Area** and **Min Angle** are 0 in `rebuild` mode, there is nothing to do and the mesh passes
through unchanged. A remark says so.

## Inputs

| Name | Nickname | Type | Access | Default | Description |
|------|----------|------|--------|---------|-------------|
| Mesh | `M` | Mesh | Item | | Triangle mesh to refine. Optional when a Terrain is supplied. |
| Constraints | `C` | Curve | List | | Curves to preserve as mesh edges (breaklines, boundaries). Optional. |
| Edge Length | `E` | Number | Item | 0 | Maximum edge length (`rebuild`) or target edge length (`isotropic`). 0 = no constraint. |
| Max Area | `A` | Number | Item | 0 | Maximum triangle area. 0 = no constraint. Overrides **Edge Length** if both are set. `rebuild` mode. |
| Min Angle | `N` | Number | Item | 20 | Minimum triangle angle in degrees. 0 = no constraint. `rebuild` mode. |
| Terrain | `T` | Terrain | Item | | Optional typed Terrain input; its metadata is carried to the **Terrain** output. |
| Mode | `Md` | Text | Item | `rebuild` | `rebuild` or `isotropic`. Optional; appended after Terrain so saved graphs keep their port order. |
| Crease Angle | `Ca` | Number | Item | 10 | `isotropic` mode: folds at or above this angle, in degrees, are kept as edges. 10 catches batter toes down to 1:3. 0 turns it off. |

!!! note
    The input is named **Constraints** here. The panel and the rest of this manual call these curves
    **breaklines**. They are the same thing.

## Outputs

| Name | Nickname | Type | Access | Description |
|------|----------|------|--------|-------------|
| Mesh | `M` | Mesh | Item | Refined mesh. |
| Face Count | `F` | Integer | Item | Number of faces. |
| Vertex Count | `V` | Integer | Item | Number of vertices. |
| Terrain | `T` | Terrain | Item | Terrain-aware refined output when a Terrain was supplied. |

## Messages

| Message | Level | What it means and what to do |
|---------|-------|------------------------------|
| Unknown Mode "*text*". Use "rebuild" or "isotropic". | Error | **Mode** is neither. Any capitalisation is accepted. |
| Input mesh has no faces. | Warning | The mesh is empty. |
| No quality constraints set. Output equals input. | Remark | `rebuild` mode with **Max Area** and **Min Angle** both 0. |
| Remesh could not preserve the mesh boundary or supplied constraints. Output equals input mesh. | Warning | `rebuild` mode failed. The mesh passes through unchanged. Simplify the constraints. |
| *reason* Output equals input mesh. | Warning | `isotropic` mode failed, for example *Breaklines could not be inserted: …* or *Could not derive a target edge length.* |
| Isotropic remesh at target edge *n*. | Remark | Reports the edge length the engine used. |

## Tips

- In `isotropic` mode, **Edge Length** 0 keeps the density you have, which is good for tidying a mesh
  without changing its resolution.
- The panel's Remesh card also has a **Rebuild** variant. This component's `rebuild` mode is its
  equivalent, and its `isotropic` mode is the card's default.
- Remesh is the right place for triangle quality. [TIN Surface](tin-surface.md) does none.

## See also

- [Remesh card](../modifiers/remesh.md)
- [TIN Surface](tin-surface.md)
- [Retopo](retopo.md)
