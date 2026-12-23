using Eto.Forms;
using MoleHill.Rhino.Model;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

// Terrain that follows an object while Rhino drags it. Rhino raises no document event until the mouse is
// released, and no Idle either, but the dragged objects report their pose (RhinoObject.GetDynamicTransform,
// GripObject.CurrentLocation) and Rhino redraws for every move of the mouse. So the pose is read at the start
// of each redraw, and by a timer in between for as long as a moving command runs. The timer alone is not
// enough: Windows delivers it last, so once a redraw takes longer than the gap between two mouse moves it
// never fires (measured on a 221k-face terrain: not once in a drag). Frames bypass the rebuild versions, the queue and the merged caches entirely: the commit at
// the end schedules the real build exactly as it always did.
internal sealed partial class TerrainController
{
    private const double LiveDragPollSeconds = 0.015;

    /// <summary>Selected objects looked at per tick while waiting for a drag to begin.</summary>
    private const int LiveDragProbeCount = 4;

    private UITimer? _liveDragTimer;
    private LiveDrag? _liveDrag;
    private bool _isLiveDragTicking;

    private sealed class LiveDrag
    {
        public required uint DocSerial { get; init; }
        public required string Command { get; init; }

        /// <summary>False until Rhino reports the first moved object.</summary>
        public bool HasBegun { get; set; }

        public List<RhinoObject> Objects { get; } = new();
        public List<GripObject> Grips { get; } = new();
        public HashSet<Guid> ObjectIds { get; } = new();
        public List<DraggedGrip> GripMap { get; } = new();
        public List<LiveDragSession> Sessions { get; } = new();

        /// <summary>Where the last copy was put down, when the command makes copies.</summary>
        public LiveDragPose? CopiedAt { get; set; }
    }

    private void OnBeginLiveDragCommand(object? sender, CommandEventArgs e)
    {
        if (_liveDrag != null || e.Document == null || !LiveDragCommands.Follows(e.CommandEnglishName))
            return;

        if (!GetState(e.Document).Terrains.Any(terrain => CanFollowDrag(e.Document, terrain)))
            return;

        _liveDrag = new LiveDrag { DocSerial = e.Document.RuntimeSerialNumber, Command = e.CommandEnglishName };
        if (_liveDragTimer == null)
        {
            _liveDragTimer = new UITimer { Interval = LiveDragPollSeconds };
            _liveDragTimer.Elapsed += (_, _) => TickLiveDrag();
        }

        _liveDragTimer.Start();
    }

    private void OnEndLiveDragCommand(object? sender, CommandEventArgs e)
    {
        // A transparent command (Zoom, an object snap) can run inside the drag; only its own end counts.
        if (_liveDrag != null && string.Equals(_liveDrag.Command, e.CommandEnglishName, StringComparison.Ordinal))
            EndLiveDrag();
    }

    private bool CanFollowDrag(RhinoDoc doc, TerrainDefinition terrain) =>
        terrain.LiveUpdateEnabled && terrain.IsVisible && terrain.ShowTerrainMesh &&
        _sculptSessionTerrainId != terrain.TerrainId &&
        _runtimeCaches.TryGetValue((doc.RuntimeSerialNumber, terrain.TerrainId), out TerrainRuntimeCache? cache) &&
        cache.DisplayState?.TerrainMesh != null;

    /// <summary>True while a drag is shown on this terrain: a build dispatched now would only be out of date.</summary>
    private bool ShouldDeferBuildForLiveDrag(Guid terrainId) =>
        _liveDrag != null && _liveDrag.Sessions.Any(session => session.TerrainId == terrainId);

    /// <summary>
    /// One step of following the drag: shows the frame that is ready and starts one for where the objects are
    /// now. The display conduit calls it before it draws, so <paramref name="isDrawing"/> asks for no redraw.
    /// </summary>
    internal void TickLiveDrag(bool isDrawing = false)
    {
        if (_isLiveDragTicking || _liveDrag is not { } drag)
            return;

        _isLiveDragTicking = true;
        try
        {
            RhinoDoc? doc = RhinoDoc.FromRuntimeSerialNumber(drag.DocSerial);
            if (doc == null)
            {
                EndLiveDrag();
                return;
            }

            bool shown = false;
            if (!drag.HasBegun && !TryBeginLiveDrag(doc, drag))
                return;

            foreach (LiveDragSession session in drag.Sessions)
                shown |= ShowFinishedDragFrame(doc, session);
            if (shown && !isDrawing)
                doc.Views.Redraw();

            if (ReadLiveDragPose(drag) is { } pose)
            {
                if (pose.LeavesOriginals)
                    TakeInFinishedCopies(doc, drag, pose);
                foreach (LiveDragSession session in drag.Sessions)
                    StartDragFrame(doc, session, pose);
            }
        }
        catch (Exception ex)
        {
            // Following a drag is a courtesy; the edit itself must go through whatever happens here.
            RhinoApp.WriteLine($"[MoleHill] The terrain stopped following the drag: {ex.Message}");
            EndLiveDrag(redraw: !isDrawing);
        }
        finally
        {
            _isLiveDragTicking = false;
        }
    }

    private bool TryBeginLiveDrag(RhinoDoc doc, LiveDrag drag)
    {
        static bool IsMoving(RhinoObject obj) => obj is GripObject grip ? grip.Moved : obj.HasDynamicTransform;

        // Rhino's enumerator runs once, so the full pass below asks for the selection again.
        if (!doc.Objects.GetSelectedObjects(false, true).Take(LiveDragProbeCount).Any(IsMoving))
            return false;

        drag.HasBegun = true;
        foreach (RhinoObject obj in doc.Objects.GetSelectedObjects(false, true))
        {
            if (obj is GripObject grip)
            {
                if (LiveDragPose.IsControlPoint(
                        doc.Objects.FindId(grip.OwnerId)?.Geometry, grip.Index, grip.OriginalLocation, doc.ModelAbsoluteTolerance))
                {
                    drag.Grips.Add(grip);
                    drag.GripMap.Add(new DraggedGrip(grip.OwnerId, grip.Index));
                }
            }
            else if (obj.HasDynamicTransform)
            {
                drag.Objects.Add(obj);
                drag.ObjectIds.Add(obj.Id);
            }
        }

        _warmUp?.Session.Dispose();
        var dragged = new HashSet<Guid>(drag.ObjectIds);
        dragged.UnionWith(drag.GripMap.Select(grip => grip.OwnerId));
        foreach (TerrainDefinition terrain in TerrainsStandingOn(doc, dragged))
            drag.Sessions.Add(CreateLiveDragSession(doc, terrain));
        return true;
    }

    /// <summary>The live terrains whose ground is made from any of these objects. Only sources of modifiers move
    /// the ground: a dragged marker, zone or planted object changes outputs, which are built on release.</summary>
    private List<TerrainDefinition> TerrainsStandingOn(RhinoDoc doc, IReadOnlySet<Guid> objectIds)
    {
        var layers = objectIds
            .Select(id => doc.Objects.FindId(id))
            .Where(obj => obj != null)
            .Select(obj => obj!.Attributes.LayerIndex)
            .Distinct()
            .Select(index => RhinoDocumentHelpers.GetLayerPath(doc, index))
            .Where(path => !string.IsNullOrWhiteSpace(path))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return GetState(doc).Terrains
            .Where(terrain => CanFollowDrag(doc, terrain) && terrain.Modifiers
                .Where(modifier => modifier.IsEnabled)
                .SelectMany(modifier => modifier.EnumerateSourceSets())
                .Any(set => set.ObjectIds.Any(objectIds.Contains) || set.LayerPaths.Any(layers.Contains)))
            .ToList();
    }

    private bool _hasWarmedUp;

    /// <summary>Selected objects looked at when deciding whether to warm up.</summary>
    private const int LiveDragWarmUpObjects = 64;

    private (uint DocSerial, Guid TerrainId, long Version, LiveDragSession Session, LiveDragBaselines Baselines)? _warmUp;

    /// <summary>
    /// Makes a frame nobody sees when a source object is selected, so the first frame of the drag that may
    /// follow does not also pay for reading the settled terrain and compiling the code. It runs on a worker,
    /// once per build of the terrain, and is stopped if the drag begins first.
    /// </summary>
    private void WarmUpLiveDrag(RhinoDoc doc, IEnumerable<RhinoObject> selected)
    {
        if (_liveDrag != null)
            return;

        HashSet<Guid> ids = selected.Take(LiveDragWarmUpObjects).Where(obj => obj != null).Select(obj => obj.Id).ToHashSet();
        uint docSerial = doc.RuntimeSerialNumber;
        foreach (TerrainDefinition terrain in TerrainsStandingOn(doc, ids))
        {
            TerrainRebuildState rebuild = GetRebuildState(docSerial, terrain.TerrainId);
            if (ReusableSnapshot(doc, terrain) == null)
                continue;
            if (_warmUp is { } done && done.TerrainId == terrain.TerrainId && done.DocSerial == docSerial && done.Version == rebuild.AppliedVersion)
                return;

            ForgetWarmUp();
            var baselines = new LiveDragBaselines();
            LiveDragSession session = CreateLiveDragSession(doc, terrain, baselines: baselines);
            _warmUp = (docSerial, terrain.TerrainId, rebuild.AppliedVersion, session, baselines);
            // The first time in a Rhino session the code itself is cold, which takes more than one frame to cure.
            TerrainRuntimeCache cache = GetRuntimeCache(docSerial, terrain.TerrainId);
            TerrainRuntimeCache[] copies = Enumerable.Range(0, _hasWarmedUp ? 1 : 3).Select(_ => cache.CreateWorkerCopy()).ToArray();
            _hasWarmedUp = true;
            rebuild.RetiredWorkers.Add(session.WarmUp(ids, copies));
            return;
        }
    }

    /// <summary>Lets go of what the last warm-up read, tens of megabytes on a large terrain.</summary>
    private void ForgetWarmUp()
    {
        _warmUp?.Session.Dispose();
        _warmUp = null;
    }

    /// <summary>
    /// A command that makes copies keeps running after each one. The copy just put down is in the document now,
    /// so the session starts over from there and shows it along with the next.
    /// </summary>
    private void TakeInFinishedCopies(RhinoDoc doc, LiveDrag drag, LiveDragPose pose)
    {
        for (int i = 0; i < drag.Sessions.Count; i++)
        {
            LiveDragSession session = drag.Sessions[i];
            if (session.Running != null ||
                GetRebuildState(drag.DocSerial, session.TerrainId).RequestedVersion <= session.RequestedVersionAtStart ||
                GetState(doc).Terrains.FirstOrDefault(item => item.TerrainId == session.TerrainId) is not { } terrain)
                continue;

            drag.CopiedAt = pose;
            drag.Sessions[i] = CreateLiveDragSession(doc, terrain, pose);
            session.Dispose();
        }
    }

    private LiveDragSession CreateLiveDragSession(RhinoDoc doc, TerrainDefinition terrain, LiveDragPose? settledPose = null, LiveDragBaselines? baselines = null)
    {
        TerrainDisplayState published = GetRuntimeCache(doc.RuntimeSerialNumber, terrain.TerrainId).DisplayState!;
        return new LiveDragSession(
            terrain.TerrainId,
            GetRebuildState(doc.RuntimeSerialNumber, terrain.TerrainId).RequestedVersion,
            _buildService,
            SnapshotForDrag(doc, terrain),
            published,
            new LiveDragDressing(doc, terrain, published, referenceId => GetFinalTerrainMesh(doc, referenceId)),
            doc.GetMeshingParameters(doc.MeshingParameterStyle),
            settledPose,
            baselines ?? (_warmUp is { } warm && warm.TerrainId == terrain.TerrainId ? warm.Baselines : null));
    }

    /// <summary>
    /// What the last build read, when nothing has changed since: reading 23,000 source objects again took a
    /// tenth of a second just as the drag began. Only from a finished build, whose worker has let go of it.
    /// </summary>
    private TerrainBuildSnapshot SnapshotForDrag(RhinoDoc doc, TerrainDefinition terrain) =>
        ReusableSnapshot(doc, terrain) ?? CreateBuildSnapshot(doc, terrain, includeSectionTerrains: false);

    private TerrainBuildSnapshot? ReusableSnapshot(RhinoDoc doc, TerrainDefinition terrain)
    {
        TerrainRebuildState rebuild = GetRebuildState(doc.RuntimeSerialNumber, terrain.TerrainId);
        return rebuild.LastSnapshot is { } last && !IsBuildingOrQueued(doc.RuntimeSerialNumber, terrain.TerrainId) &&
            last.Version == rebuild.AppliedVersion && last.Version == rebuild.RequestedVersion &&
            !last.Snapshot.LostReferenceTerrains && !_unbuiltEdits.Contains((doc.RuntimeSerialNumber, terrain.TerrainId))
                ? last.Snapshot
                : null;
    }

    private static LiveDragPose? ReadLiveDragPose(LiveDrag drag)
    {
        // One drag moves everything selected by one transform, so the first object speaks for all.
        Transform transform = Transform.Identity;
        if (drag.Objects.Count > 0 && !drag.Objects[0].GetDynamicTransform(out transform))
            return null;

        return new LiveDragPose
        {
            ObjectIds = drag.ObjectIds,
            Transform = transform,
            LeavesOriginals = LiveDragCommands.LeavesOriginals(drag.Command, RhinoApp.CommandPrompt),
            Grips = drag.GripMap,
            GripLocations = drag.Grips.Select(grip => grip.CurrentLocation).ToArray()
        };
    }

    private void StartDragFrame(RhinoDoc doc, LiveDragSession session, LiveDragPose pose)
    {
        if (session.Running != null || pose.SamePlaceAs(session.LastPose))
            return;

        Task frame = session.Start(
            pose, GetRuntimeCache(doc.RuntimeSerialNumber, session.TerrainId).CreateWorkerCopy());
        // The frame reads the main cache's stage meshes. Listed here, a build that replaces them meanwhile
        // waits for the frame before disposing them.
        GetRebuildState(doc.RuntimeSerialNumber, session.TerrainId).RetiredWorkers.Add(frame);
        _ = frame.ContinueWith(
            _ => RhinoApp.InvokeOnUiThread((Action)(() => TickLiveDrag())),
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    /// <summary>Puts a finished frame on the terrain's display state. False when there is none yet.</summary>
    private bool ShowFinishedDragFrame(RhinoDoc doc, LiveDragSession session)
    {
        if (session.Running is not { IsCompleted: true } finished)
            return false;

        session.Finish();
        LiveDragFrame? frame = finished.GetAwaiter().GetResult();
        TerrainDisplayState? displayState = GetRuntimeCache(doc.RuntimeSerialNumber, session.TerrainId).DisplayState;
        if (frame == null || displayState == null)
        {
            // Nothing this terrain can show, as for a copy of an object it takes by name: back to the ground.
            frame?.Dispose();
            return displayState?.ShowDragFrame(null) == true;
        }

        session.FrameMilliseconds.Add(frame.BuildElapsed.TotalMilliseconds);
        displayState.ShowDragFrame(frame);
        return true;
    }

    private void EndLiveDrag(bool redraw = true)
    {
        _liveDragTimer?.Stop();
        if (_liveDrag is not { } drag)
            return;

        _liveDrag = null;
        RhinoDoc? doc = RhinoDoc.FromRuntimeSerialNumber(drag.DocSerial);
        bool restored = false;
        foreach (LiveDragSession session in drag.Sessions)
        {
            // Late frames are never shown, so free the mesh of one still being made.
            _ = session.Running?.ContinueWith(
                static task => task.Result?.Dispose(),
                CancellationToken.None,
                TaskContinuationOptions.OnlyOnRanToCompletion,
                TaskScheduler.Default);
            session.Dispose();
            LastLiveDragFrames = session.FrameMilliseconds;
            if (doc == null)
                continue;

            // A drag that changed the document leaves its last frame up until the real build replaces the
            // display state. One that was cancelled goes back to the published terrain now, and so does a copy
            // that was still hanging on the cursor when the command ended.
            bool endedOnACopy = session.LastPose is { LeavesOriginals: true } last && drag.CopiedAt != null && last.SamePlaceAs(drag.CopiedAt);
            bool changed = GetRebuildState(drag.DocSerial, session.TerrainId).RequestedVersion > session.RequestedVersionAtStart;
            if (!changed && !endedOnACopy)
                restored |= DropDragFrame(drag.DocSerial, session.TerrainId);
        }

        if (restored && redraw)
            doc!.Views.Redraw();
        if (_pendingRebuilds.Count > 0)
            RequestImmediateDispatch();
    }

    /// <summary>Worker milliseconds of each frame shown in the last drag; read by live tests.</summary>
    internal IReadOnlyList<double> LastLiveDragFrames { get; private set; } = Array.Empty<double>();

    /// <summary>Takes down a drag frame no build is going to replace.</summary>
    private bool DropDragFrame(uint docSerial, Guid terrainId) =>
        _runtimeCaches.TryGetValue((docSerial, terrainId), out TerrainRuntimeCache? cache) &&
        cache.DisplayState?.ShowDragFrame(null) == true;
}
