namespace MoleHill.Core.Interop;

/// <summary>
/// One closed border of a surface; the first vertex is repeated last. <paramref name="Depth"/> counts the other
/// loops enclosing it: an outline is an outer loop at depth 0, a hole in it is at depth 1, and an island of surface
/// inside that hole is an outer loop at depth 2.
/// </summary>
public sealed record TinSurfaceBorderLoop(IReadOnlyList<TinSurfaceVertex> Vertices, bool IsHole, int Depth);
