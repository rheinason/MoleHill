using System.Drawing;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

/// <summary>
/// The terrain as it looks for one position of a dragged object. It hangs on the published
/// <see cref="TerrainDisplayState"/> and is drawn instead of it; the state underneath stays the last real
/// build, so bake, analyses, the renderer and Grasshopper never see a frame, and dropping it restores the
/// terrain at once.
/// </summary>
internal sealed class LiveDragFrame : IDisposable
{
    public required Mesh TerrainMesh { get; init; }

    /// <summary>What the viewport shades: <see cref="TerrainMesh"/>, or its copy with wall seams split.</summary>
    public required Mesh ShadedMesh { get; init; }

    /// <summary>Wall and stair solids from the cards, in place of the published ones.</summary>
    public required IReadOnlyList<GeneratedRhinoObject> CardObjects { get; init; }

    /// <summary>Published zone meshes to the copies that follow this frame's ground.</summary>
    public required IReadOnlyDictionary<Mesh, Mesh> ZoneMeshes { get; init; }

    /// <summary>Contour annotations whose built curves <see cref="ContourLines"/> replaces.</summary>
    public required IReadOnlySet<Guid> ContourAnnotationIds { get; init; }

    public required IReadOnlyList<(Color Color, int Width, List<Line> Lines)> ContourLines { get; init; }

    public required BoundingBox Bounds { get; init; }

    public TimeSpan BuildElapsed { get; init; }

    /// <summary>
    /// Frees the meshes now rather than at the next collection: a drag makes dozens a second, and the
    /// collector cannot see their native size. Only on the UI thread, which is the one that draws them.
    /// </summary>
    public void Dispose()
    {
        TerrainPresentationMesh.Invalidate(TerrainMesh);
        if (!ReferenceEquals(ShadedMesh, TerrainMesh))
            ShadedMesh.Dispose();
        TerrainMesh.Dispose();
        foreach (Mesh mesh in ZoneMeshes.Values)
            mesh.Dispose();
    }
}
