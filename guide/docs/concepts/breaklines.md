# Breaklines

A **breakline** is a curve whose edges the mesh keeps. Where a plain set of points lets the surface cut
across a ridge, kerb or road edge, a breakline forces triangle edges to follow the curve, so the feature
stays crisp. Breaklines carry height: a curve at 102.4 m holds the mesh at 102.4 m along its length.

The word means the same on every card that takes such a curve: [Triangulate](../modifiers/triangulate.md),
[Add Geometry](../modifiers/add-geometry.md), Remesh, Retopo and Retaining Wall.

Related words, kept apart on purpose:

- A **boundary** is a closed plan curve that *scopes a region*, such as a pad outline. It does not add
  mesh edges by itself.
- The **border** is the outer edge of the mesh.
- A **crease** is a fold detected from the mesh, not a curve you drew.
- **Protect** curves shield terrain from an edit (Sculpt, Smooth) and add no mesh edge.

Two breaklines at different heights over the same plan position are both kept, so parallel retaining
walls at different elevations stay separate. Grading will not cut through a breakline unless the card
has an option to grade through breaklines.
<!-- verify: exact option name for "Grade Through Breaklines" on grading cards -->

See the [Glossary](glossary.md).
