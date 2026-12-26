using System.Collections.Concurrent;
using MoleHill.Core.Analysis;
using MoleHill.Shared;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

/// <summary>
/// The settled terrain's meshes read and indexed once for a whole drag, instead of again for every frame.
/// Lives as long as the drag, because on a large terrain it is tens of megabytes.
/// </summary>
internal sealed class LiveDragBaselines
{
    private readonly ConcurrentDictionary<Mesh, Lazy<SurfaceHeightBaseline>> _byMesh =
        new(ReferenceEqualityComparer<Mesh>.Instance);

    /// <summary>Stored positions, not the stages' rounded arrays: a site in survey coordinates would shake.</summary>
    public SurfaceHeightBaseline Of(Mesh settled) => _byMesh.GetOrAdd(
        settled,
        mesh => new Lazy<SurfaceHeightBaseline>(() => new SurfaceHeightBaseline(RhinoGeometryConversions.ReadStoredMesh(mesh)))).Value;
}
