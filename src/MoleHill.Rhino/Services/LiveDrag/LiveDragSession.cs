using System.Diagnostics;
using System.Drawing;
using MoleHill.Core.Engine;
using MoleHill.Rhino.Model;
using MoleHill.Shared;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

/// <summary>
/// One terrain following one drag. Holds the build snapshot taken when the drag began and makes a
/// <see cref="LiveDragFrame"/> from it for any pose, so a frame reads nothing from the document. One frame is
/// built at a time, always for the newest pose; poses in between are skipped, never queued.
/// </summary>
internal sealed class LiveDragSession : IDisposable
{
    private readonly TerrainBuildService _buildService;
    private readonly TerrainBuildSnapshot _snapshot;
    private readonly LiveDragDressing _dressing;
    private readonly MeshingParameters _meshingParameters;
    private readonly Dictionary<uint, GeneratedRhinoObject> _publishedCardObjects = new();
    private readonly CancellationTokenSource _cancellation = new();
    private bool _isDisposed;
    private readonly LiveDragBaselines _baselines;

    public LiveDragSession(
        Guid terrainId,
        long requestedVersion,
        TerrainBuildService buildService,
        TerrainBuildSnapshot snapshot,
        TerrainDisplayState published,
        LiveDragDressing dressing,
        MeshingParameters meshingParameters,
        LiveDragPose? settledPose = null,
        LiveDragBaselines? baselines = null)
    {
        _baselines = baselines ?? new LiveDragBaselines();
        TerrainId = terrainId;
        LastPose = settledPose;
        RequestedVersionAtStart = requestedVersion;
        _buildService = buildService;
        _snapshot = snapshot;
        _dressing = dressing;
        _meshingParameters = meshingParameters;
        foreach (GeneratedRhinoObject item in published.AuxiliaryObjects)
        {
            if (IsCardObject(item) && item.Geometry != null)
                _publishedCardObjects[item.Geometry.DataCRC(0u)] = item;
        }
    }

    public Guid TerrainId { get; }

    /// <summary>The terrain's requested build version when the drag began. A higher one at the end means the
    /// drag changed the document and a real build is on its way.</summary>
    public long RequestedVersionAtStart { get; }

    public Task<LiveDragFrame?>? Running { get; private set; }

    public LiveDragPose? LastPose { get; private set; }

    /// <summary>Frames shown and the time they took, for the latency trace.</summary>
    public List<double> FrameMilliseconds { get; } = new();

    /// <summary>An object a modifier card made (a wall or stair solid). Analyses and annotations sign theirs.</summary>
    public static bool IsCardObject(GeneratedRhinoObject item) => item.AnalysisId == null;

    /// <summary>Starts a frame for <paramref name="pose"/>. Takes ownership of <paramref name="workerCache"/>.</summary>
    public Task<LiveDragFrame?> Start(LiveDragPose pose, TerrainRuntimeCache workerCache)
    {
        LastPose = pose;
        Running = Task.Run(() =>
        {
            try
            {
                return BuildFrame(pose, workerCache);
            }
            catch (OperationCanceledException)
            {
                return null;
            }
            finally
            {
                workerCache.DiscardOwnedMeshOutputs();
            }
        });
        return Running;
    }

    public void Finish() => Running = null;

    /// <summary>Makes frames nobody sees, one per cache, moving the objects a tenth of their size further each
    /// time: a nudge would leave most of a real frame's work untouched. Takes ownership of the caches.</summary>
    public Task WarmUp(IReadOnlySet<Guid> objectIds, IReadOnlyList<TerrainRuntimeCache> workerCaches)
    {
        var bounds = BoundingBox.Empty;
        foreach (ResolvedSourceObject source in _snapshot.SourceObjects.Values.SelectMany(set => set))
        {
            if (objectIds.Contains(source.ObjectId))
                bounds.Union(source.WorldBoundingBox);
        }

        double step = bounds.IsValid ? Math.Max(bounds.Diagonal.Length * 0.1, _snapshot.ModelAbsoluteTolerance * 10) : 1.0;
        Running = Task.Run(() =>
        {
            LiveDragFrame? last = null;
            try
            {
                for (int i = 0; i < workerCaches.Count; i++)
                {
                    var pose = new LiveDragPose
                    {
                        ObjectIds = objectIds,
                        Transform = Transform.Translation(step * (i + 1), step * 0.5, 0),
                        Grips = Array.Empty<DraggedGrip>(),
                        GripLocations = Array.Empty<Point3d>()
                    };
                    last?.Dispose();
                    last = BuildFrame(pose, workerCaches[i]);
                }
            }
            catch (Exception)
            {
                // Only a rehearsal: a drag that fails the same way reports it.
            }
            finally
            {
                last?.Dispose();
                foreach (TerrainRuntimeCache cache in workerCaches)
                    cache.DiscardOwnedMeshOutputs();
            }

            return (LiveDragFrame?)null;
        });
        return Running;
    }

    internal LiveDragFrame? BuildFrame(LiveDragPose pose, TerrainRuntimeCache workerCache)
    {
        var timer = Stopwatch.StartNew();
        TerrainBuildSnapshot? posed = _snapshot.WithMovedSources(pose);
        if (posed == null)
            return null;

        workerCache.DragBaselines = _baselines;
        workerCache.DragSkipsBaseSurface = !_dressing.NeedsBaseSurface;
        TerrainBuildResult build = _buildService.Build(
            posed, workerCache, TerrainBuildMode.Drag, () => _cancellation.IsCancellationRequested);
        if (build.PrimaryMesh is not { Faces.Count: > 0 } mesh)
            return null;

        _cancellation.Token.ThrowIfCancellationRequested();
        _dressing.Color(mesh, build.BaseMesh, build.BaseMeshFingerprint);

        // Independent of each other, and together about half of a frame on a 128k-face terrain when run in turn.
        // Only the shading touches the mesh itself; the others share one read of it.
        IndexedTriMesh arrays = RhinoGeometryConversions.ReadStoredMesh(mesh);
        Mesh shaded = mesh;
        var contours = new List<(Color, int, List<Line>)>();
        var zones = new Dictionary<Mesh, Mesh>();
        Parallel.Invoke(
            () => shaded = TerrainPresentationMesh.CreateForDisplay(
                mesh, build.PersistentHardConstraints, _snapshot.ModelAbsoluteTolerance) ?? mesh,
            () => contours = _dressing.TraceContours(arrays),
            () => zones = _dressing.FollowZones(arrays, _baselines));
        BoundingBox bounds = mesh.GetBoundingBox(accurate: true);

        var cardObjects = new List<GeneratedRhinoObject>();
        foreach (GeneratedRhinoObject item in build.AuxiliaryObjects.Where(IsCardObject))
        {
            // An untouched wall is drawn from the published object, which already carries its render meshes.
            GeneratedRhinoObject drawn = item.Geometry != null &&
                _publishedCardObjects.TryGetValue(item.Geometry.DataCRC(0u), out GeneratedRhinoObject? published) &&
                published.ColorArgb == item.ColorArgb
                    ? published
                    : item;
            if (ReferenceEquals(drawn, item) && item.Geometry is Brep brep)
                item.GetPreviewBrepMeshes(brep, _meshingParameters);
            if (drawn.Geometry != null)
                bounds.Union(drawn.Geometry.GetBoundingBox(accurate: false));
            cardObjects.Add(drawn);
        }

        return new LiveDragFrame
        {
            TerrainMesh = mesh,
            ShadedMesh = shaded,
            CardObjects = cardObjects,
            ZoneMeshes = zones,
            ContourAnnotationIds = _dressing.ContourAnnotationIds,
            ContourLines = contours,
            Bounds = bounds,
            BuildElapsed = timer.Elapsed
        };
    }

    /// <summary>Stops the running frame and frees what the session captured once that frame has let go of it.</summary>
    public void Dispose()
    {
        if (_isDisposed)
            return;

        _isDisposed = true;
        _cancellation.Cancel();
        Task pending = Running ?? Task.CompletedTask;
        _ = pending.ContinueWith(
            _ =>
            {
                _snapshot.DisposeSectionTerrainMeshes();
                _cancellation.Dispose();
            },
            TaskScheduler.Default);
    }
}
