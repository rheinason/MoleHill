# Comparing terrains

[Earthworks](earthworks.md), [Cut / Fill](cut-fill.md) and the section cards can measure against a surface other than the terrain's own starting mesh.

Cut and fill need two surfaces. Pick which with **Compare To**.

## The modes

![The Cut / Fill card with Compare To set to Terrain and a second terrain, Existing Ground, chosen.](../images/analysis/compare-to-modes.webp){ .screenshot }

Original
:   This terrain's own surface before its modifiers moved it. No second model is needed. The card
    notes "Comparing this terrain's initial triangulation against the finished modifier stack." This is
    the default.

Terrain
:   Another MoleHill terrain in the document, as it is built, with no need to bake it. Pick it in
    **Terrain**.

Geometry
:   Rhino geometry: a survey mesh, surface or extrusion. Pick it in **Geometry**.

Switching mode clears the references the other modes use, so the build cannot fall back on one the
card no longer shows. They are remembered for the session, and switching back brings them back. A mode
chosen without its reference falls back to the original surface and says so on the card.

On the section cards the same choice is in the **Comparison** section, with the labels **Off** (draw no
reference and no shading), **Original Terrain**, **Another Terrain** and **Rhino Geometry**, plus
**Shade Cut / Fill**. See [Annotation](../annotation/index.md).

## Status of the other terrain

When **Compare To** is **Terrain**, a warning tells you if the comparison is not current:

| State | Message and action |
|---|---|
| Terrain gone | "The terrain chosen to compare against no longer exists. Choose another." |
| Building | "“Name” is building. This card updates when it finishes." |
| Never built | "“Name” hasn't been built yet, so there is nothing to compare against." With **Rebuild Name**. |
| Empty | "“Name” was built but has no surface — check that its sources are set." With **Rebuild Name**. |
| Unbuilt edits | "“Name” has edits that haven't been built (its Live Update is off), so this compares against its previous surface." With **Rebuild Name**. |
| This one is stale | "“Name” has changed since this terrain was last built, so these results compare against its older surface." With **Rebuild this terrain**. |

**Rebuild Name** rebuilds the other terrain without switching to it, then this one.

## Tips

- Compare an as-built terrain against a design terrain by choosing the design as **Terrain**.
- Survey ground that is not a MoleHill terrain goes in **Geometry**.

## See also

- [Cut / Fill](cut-fill.md)
- [Earthworks](earthworks.md)
