using System.Diagnostics;
using System.Globalization;
using Eto.Forms;
using MoleHill.Core.Engine;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.UI;
using Rhino;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

// Build orchestration: scheduling, debounce, background build lifecycle, apply-result, long-build warnings.
internal sealed partial class TerrainController
{
    /// <summary>
    /// How often to give the message loop something to process while a build is in flight. 15 ms is
    /// roughly the resolution a Windows timer offers anyway, and it bounds the completion wake at about
    /// one frame instead of the measured 320 ms median.
    /// </summary>
    private const double BuildWakeIntervalSeconds = 0.015;

    /// <param name="statusOnly">The definition did not change, only that a rebuild is coming: tell listeners
    /// through <see cref="StatusChanged"/>, so the panel does not relay its cards out for it.</param>
    private void ScheduleRebuild(RhinoDoc doc, Guid terrainId, bool notify = true, bool statusOnly = false)
    {
        if (!ModelUnitGuard.TryGet(doc, out _, report: false))
            return;

        long requestedVersion = RequestRebuild(doc.RuntimeSerialNumber, terrainId, isImmediate: false);
        int debounceMs = ResolveFinalDebounceMs(doc.RuntimeSerialNumber, terrainId);
        // Mark the edit before queueing: a zero-delay request can be dispatched before this method
        // returns, and an edit stamped afterwards would sort after its own dispatch.
        TerrainLatencyTrace.Record(
            doc.RuntimeSerialNumber,
            terrainId,
            requestedVersion,
            GetRebuildState(doc.RuntimeSerialNumber, terrainId).BuildGeneration,
            TerrainBuildMode.Final,
            TerrainLatencyPhase.Edit,
            $"debounce {debounceMs} ms");
        QueuePendingBuild(doc.RuntimeSerialNumber, terrainId, TerrainBuildMode.Final, requestedVersion, debounceMs);
        if (debounceMs == 0)
            RequestImmediateDispatch();
        var terrain = GetState(doc).Terrains.FirstOrDefault(item => item.TerrainId == terrainId);
        if (terrain != null)
            terrain.LastBuildMessage = GetRebuildState(doc.RuntimeSerialNumber, terrainId).IsBuilding
                ? $"Queued rebuild #{requestedVersion:N0}; current build will stop at the next safe checkpoint."
                : $"Scheduled rebuild #{requestedVersion:N0}.";
        if (notify && statusOnly)
            RaiseStatusChanged();
        else if (notify)
            RaiseStateChanged();
    }

    /// <summary>
    /// Runs a short timer while a build is in flight or a debounced request is waiting, and counts its
    /// ticks - see <see cref="_buildWakeTicks"/>.
    ///
    /// Its job is dispatch: Rhino raises Idle once when its queue empties and not again until a new
    /// message arrives, so without a tick a request that falls due after the queue has gone quiet waits
    /// for the next mouse move. It stops itself as soon as nothing is running or pending.
    ///
    /// It was first added to cure a ~320 ms wait between a build finishing and its completion running,
    /// on the theory that the host's queue was starved. It did not move that number, and neither did
    /// posting through Eto's queue. The tick count settled it: zero ticks during the wait, so the UI
    /// thread was occupied, and the occupant was MoleHill's own panel refreshes. See architecture.md,
    /// "The UI thread is a shared queue".
    /// </summary>
    private void EnsureBuildWakeTimer()
    {
        if (_buildWakeTimer == null)
        {
            _buildWakeTimer = new UITimer { Interval = BuildWakeIntervalSeconds };
            _buildWakeTimer.Elapsed += (_, _) =>
            {
                if (_isWakeTicking)
                    return;

                _isWakeTicking = true;
                try
                {
                    Interlocked.Increment(ref _buildWakeTicks);
                    PumpFinishedBuilds();
                    // A debounced request that falls due while nothing else is happening has no other way
                    // to start: Rhino raises Idle once when its queue empties and not again until a new
                    // message arrives, so it waited for the next mouse move. Found in a headless slot,
                    // where nothing ever moves the mouse and a due Final build sat undispatched for 30 s+.
                    if (!HasRunningBuild())
                        TryDispatchPendingBuild();
                    if (!HasRunningBuild() && _pendingRebuilds.Count == 0)
                        _buildWakeTimer?.Stop();
                }
                finally
                {
                    _isWakeTicking = false;
                }
            };
        }

        if (!_buildWakeTimer.Started)
            _buildWakeTimer.Start();
    }

    /// <summary>
    /// Ticks of <see cref="_buildWakeTimer"/>, reported by the latency trace as how many times the UI
    /// thread ran a queued timer message while a finished build waited for it. Many ticks mean the
    /// thread was free and the completion was deprioritized; none mean the thread was busy. This is the
    /// measurement that showed the wait was our own panel work rather than the host.
    /// </summary>
    private int _buildWakeTicks;

    /// <summary>Guards the wake tick: dispatch can open the slow-build dialog, whose modal loop keeps
    /// delivering timer messages.</summary>
    private bool _isWakeTicking;

    private bool HasRunningBuild()
    {
        foreach (TerrainRebuildState rebuildState in _rebuildStates.Values)
        {
            if (rebuildState.WorkerTask != null)
                return true;
        }

        return false;
    }

    /// <summary>
    /// Asks the dispatcher to run as soon as the current Rhino event finishes, instead of waiting for
    /// the next Idle. Coalesced: many edits in one gesture post at most one pending dispatch.
    /// </summary>
    private void RequestImmediateDispatch()
    {
        if (_immediateDispatchPosted)
            return;

        _immediateDispatchPosted = true;
        // Eto's AsyncInvoke, not RhinoApp.InvokeOnUiThread: the latter runs *inline* when already on
        // the UI thread, which would start a build in the middle of the Rhino document event that
        // produced the edit - during OnBeforeTransformObjects, before the transform has been applied.
        // This has to queue behind the current event.
        Application.Instance.AsyncInvoke(() =>
        {
            _immediateDispatchPosted = false;
            TryDispatchPendingBuild();
        });
    }

    /// <summary>
    /// The delay before this edit is dispatched. Zero unless the terrain dispatched recently, so an
    /// isolated edit is immediate and only a gesture is rate-limited - see <see cref="TerrainDebouncePolicy"/>.
    /// </summary>
    private int ResolveFinalDebounceMs(uint docSerial, Guid terrainId)
    {
        DateTime? lastDispatch = GetRebuildState(docSerial, terrainId).LastDispatchUtc;
        return TerrainDebouncePolicy.ResolveDelayMs(
            GetRuntimeCache(docSerial, terrainId).LastFinalDuration,
            lastDispatch.HasValue ? DateTime.UtcNow - lastDispatch.Value : null);
    }

    /// <summary>What the terrain's build is doing now, or null when it is idle. See <see cref="TerrainBuildActivity"/>.</summary>
    internal TerrainBuildActivity? GetBuildActivity(RhinoDoc doc, Guid terrainId)
    {
        uint docSerial = doc.RuntimeSerialNumber;
        if (_rebuildStates.TryGetValue((docSerial, terrainId), out TerrainRebuildState? rebuildState) && rebuildState.IsBuilding)
        {
            TerrainBuildProgress? step = rebuildState.LatestStep;
            TimeSpan elapsed = rebuildState.BuildStartedUtc is { } started ? DateTime.UtcNow - started : TimeSpan.Zero;
            return new TerrainBuildActivity(true, rebuildState.RunningMode, step?.Stage, step?.Step, step?.StepCount, elapsed);
        }

        // Only a dispatch actually waiting on its debounce: a version gap alone also survives a failed
        // build, and would leave the header saying "queued" for good.
        return _pendingRebuilds.ContainsKey((docSerial, terrainId, TerrainBuildMode.Final))
            ? new TerrainBuildActivity(false, TerrainBuildMode.Final, null, null, null, TimeSpan.Zero)
            : null;
    }

    private bool HasPendingFinalBuild(uint docSerial, Guid terrainId)
    {
        if (_pendingRebuilds.ContainsKey((docSerial, terrainId, TerrainBuildMode.Final)))
            return true;

        return _rebuildStates.TryGetValue((docSerial, terrainId), out TerrainRebuildState? rebuildState) &&
               (rebuildState.IsBuilding || rebuildState.RequestedVersion > rebuildState.AppliedVersion);
    }

    private void QueuePendingBuild(uint docSerial, Guid terrainId, TerrainBuildMode mode, long version, int delayMs)
    {
        _pendingRebuilds[(docSerial, terrainId, mode)] = new PendingBuildRequest(DateTime.UtcNow.AddMilliseconds(delayMs), version);
        // A delayed request needs something to wake the UI thread when it falls due; see the wake tick.
        if (delayMs > 0)
            EnsureBuildWakeTimer();
    }

    /// <summary>
    /// Saves the document's terrain JSON on a later idle. <paramref name="raiseStateChanged"/> asks for the
    /// panel refresh a direct save would raise; a queued request that wants one keeps it when a later request
    /// does not.
    /// </summary>
    private void QueuePendingDocumentSave(uint docSerial, int delayMs, bool raiseStateChanged = true)
    {
        bool raise = raiseStateChanged ||
                     (_pendingDocumentSaves.TryGetValue(docSerial, out PendingDocumentSave queued) && queued.RaiseStateChanged);
        _pendingDocumentSaves[docSerial] = new PendingDocumentSave(DateTime.UtcNow.AddMilliseconds(delayMs), raise);
    }

    private readonly record struct PendingDocumentSave(DateTime Due, bool RaiseStateChanged);

    private void RemovePendingBuild(uint docSerial, Guid terrainId, TerrainBuildMode mode)
    {
        _pendingRebuilds.Remove((docSerial, terrainId, mode));
    }

    private void RemovePendingDocumentSave(uint docSerial)
    {
        _pendingDocumentSaves.Remove(docSerial);
    }

    private bool ConfirmLongRunningBuild(
        RhinoDoc doc,
        TerrainDefinition terrain,
        TerrainRuntimeCache runtimeCache,
        TerrainRebuildState rebuildState,
        TerrainBuildMode mode,
        long buildVersion)
    {
        if (!ShouldWarnAboutLongBuild(terrain, runtimeCache, mode, out string? warning))
            return true;

        long skippedVersion = mode == TerrainBuildMode.Preview
            ? rebuildState.SkippedPreviewVersion
            : rebuildState.SkippedFinalVersion;
        if (skippedVersion >= buildVersion)
        {
            terrain.LastBuildMessage = mode == TerrainBuildMode.Preview
                ? $"Skipped preview #{buildVersion:N0}; waiting for a smaller change or manual rebuild."
                : $"Skipped final rebuild #{buildVersion:N0}; manual rebuild required.";
            RaiseStateChanged();
            return false;
        }

        SlowBuildWarningDialogResult result = SlowBuildWarningDialog.Show(
            doc,
            warning ?? "This rebuild is likely to take a while.",
            mode == TerrainBuildMode.Preview ? "Slow Preview Warning" : "Slow Build Warning");

        if (result.DisableFutureWarnings && terrain.ShowSlowBuildWarning)
        {
            terrain.ShowSlowBuildWarning = false;
            Save(doc, GetState(doc));
        }

        if (result.ContinueBuild)
            return true;

        if (mode == TerrainBuildMode.Preview)
            rebuildState.SkippedPreviewVersion = buildVersion;
        else
            rebuildState.SkippedFinalVersion = buildVersion;

        terrain.LastBuildMessage = mode == TerrainBuildMode.Preview
            ? $"Skipped preview #{buildVersion:N0} after long-run warning."
            : $"Skipped final rebuild #{buildVersion:N0} after long-run warning.";
        RaiseStateChanged();
        return false;
    }

    private static bool ShouldWarnAboutLongBuild(
        TerrainDefinition terrain,
        TerrainRuntimeCache runtimeCache,
        TerrainBuildMode mode,
        out string? warning)
    {
        Mesh? mesh = runtimeCache.DisplayState?.TerrainMesh;
        bool hasExpensiveModifier = terrain.Modifiers.Any(static modifier =>
            modifier.IsEnabled &&
            modifier is RemeshModifierDefinition or GradePadModifierDefinition or GradePathModifierDefinition or RetainingWallModifierDefinition or InSituStairModifierDefinition);
        return TerrainSlowBuildWarningPolicy.ShouldWarn(
            terrain.ShowSlowBuildWarning,
            mode,
            mode == TerrainBuildMode.Preview ? runtimeCache.LastPreviewDuration : runtimeCache.LastFinalDuration,
            mesh?.Faces.Count,
            mesh?.Vertices.Count ?? 0,
            hasExpensiveModifier,
            out warning);
    }

    private void StartBackgroundBuild(
        RhinoDoc doc,
        DocumentState state,
        TerrainDefinition terrain,
        TerrainBuildMode mode,
        long? requestedBuildVersion = null)
    {
        var rebuildState = GetRebuildState(doc.RuntimeSerialNumber, terrain.TerrainId);
        long buildVersion = requestedBuildVersion ?? Math.Max(rebuildState.RequestedVersion, rebuildState.AppliedVersion + 1);
        rebuildState.RequestedVersion = Math.Max(rebuildState.RequestedVersion, buildVersion);

        if (rebuildState.WorkerTask != null)
            RetireRunningWorker(rebuildState, invalidateGeneration: true);

        if (!ConfirmLongRunningBuild(doc, terrain, GetRuntimeCache(doc.RuntimeSerialNumber, terrain.TerrainId), rebuildState, mode, buildVersion))
        {
            DropDragFrame(doc.RuntimeSerialNumber, terrain.TerrainId);
            return;
        }

        if (mode == TerrainBuildMode.Final)
            ClearUnbuiltEdits(doc.RuntimeSerialNumber, terrain.TerrainId);

        while (rebuildState.ProgressUpdates.TryDequeue(out _))
        {
        }
        terrain.LastBuildMessage = $"{(mode == TerrainBuildMode.Preview ? "Preview" : "Build")} #{buildVersion:N0}: snapshot starting...";
        WriteBuildStarted(terrain, mode, buildVersion);
        RaiseStatusChanged();
        var latency = new TerrainLatencyScope(
            doc.RuntimeSerialNumber,
            terrain.TerrainId,
            buildVersion,
            rebuildState.BuildGeneration + 1,
            mode);
        latency.Mark(TerrainLatencyPhase.SnapshotStart, $"{terrain.Modifiers.Count:N0} modifiers");
        var snapshotTimer = Stopwatch.StartNew();
        TerrainBuildSnapshot snapshot = CreateBuildSnapshot(
            doc,
            terrain,
            includeSectionTerrains: mode == TerrainBuildMode.Final);
        snapshotTimer.Stop();
        ForgetWarmUp();
        rebuildState.LastSnapshot = mode == TerrainBuildMode.Final ? (buildVersion, snapshot) : null;
        latency.Mark(TerrainLatencyPhase.SnapshotEnd);

        var workerCacheTimer = Stopwatch.StartNew();
        TerrainRuntimeCache workerCache = GetRuntimeCache(doc.RuntimeSerialNumber, terrain.TerrainId).CreateWorkerCopy();
        workerCacheTimer.Stop();
        latency.Mark(TerrainLatencyPhase.CloneEnd);
        var cancellation = new CancellationTokenSource();
        long buildGeneration = ++rebuildState.BuildGeneration;

        rebuildState.RunningVersion = buildVersion;
        rebuildState.RunningMode = mode;
        rebuildState.CancelRequested = false;
        rebuildState.IsBuilding = true;
        rebuildState.BuildStartedUtc = DateTime.UtcNow;
        rebuildState.LatestStep = null;
        rebuildState.WorkerCancellation = cancellation;
        Action<TerrainBuildProgress> reportProgress = progress =>
            rebuildState.ProgressUpdates.Enqueue(new QueuedBuildProgress(buildVersion, buildGeneration, mode, progress));
        // Show the finished mesh ahead of its dependent outputs when the last build proved those
        // outputs cost real time. The copy happens here on the worker, not on the UI thread.
        TerrainRuntimeCache uiCache = GetRuntimeCache(doc.RuntimeSerialNumber, terrain.TerrainId);
        uint docSerial = doc.RuntimeSerialNumber;
        Guid interimTerrainId = terrain.TerrainId;
        Action<Mesh, Mesh?, IReadOnlyList<ConstraintPolyline>, TerrainColoring>? publishInterimGeometry = null;
        if (TerrainInterimPublishPolicy.ShouldPublishGeometryEarly(
                mode,
                uiCache.PeakDependentOutputsDuration,
                uiCache.DisplayState != null))
        {
            publishInterimGeometry = (primary, baseMesh, designLines, coloring) =>
            {
                Mesh primaryCopy = primary.DuplicateMesh();
                Mesh? baseCopy = ReferenceEquals(baseMesh, primary) ? primaryCopy : baseMesh?.DuplicateMesh();
                if (coloring.PreviewMesh == null)
                    TerrainColoring.ReadyForDrawing(primaryCopy, designLines, snapshot.ModelAbsoluteTolerance);
                latency.Mark(TerrainLatencyPhase.InterimPublished);
                RhinoApp.InvokeOnUiThread((Action)(() => PublishInterimGeometry(
                    docSerial,
                    interimTerrainId,
                    buildVersion,
                    buildGeneration,
                    primaryCopy,
                    baseCopy,
                    coloring)));
            };
        }

        latency.Mark(TerrainLatencyPhase.WorkerQueued);
        rebuildState.WorkerTask = Task.Run(() => ExecuteBackgroundBuild(
            snapshot,
            workerCache,
            mode,
            buildVersion,
            buildGeneration,
            snapshotTimer.Elapsed,
            workerCacheTimer.Elapsed,
            cancellation.Token,
            reportProgress,
            latency,
            publishInterimGeometry));

        // Wake the UI thread when the worker finishes. Completion is otherwise discovered only by
        // TryCompleteFinishedBuild polling inside OnIdle, and Rhino does not raise Idle merely because
        // a background thread completed: measured 2026-09-19 on the trailer-ramp terrain, a build whose
        // real work was under 5 ms sat finished-but-unpublished for 451 ms across zero Idle ticks,
        // while 22 callbacks posted with InvokeOnUiThread ran in that same window. So the UI thread was
        // available throughout - nothing had asked it to look.
        _ = rebuildState.WorkerTask.ContinueWith(
            (_, state) =>
            {
                int ticksAtPost = Volatile.Read(ref _buildWakeTicks);
                long panelTicksAtPost = TerrainUiThreadProbe.PanelRefreshTicks;
                int panelCountAtPost = TerrainUiThreadProbe.PanelRefreshCount;
                long tabTicksAtPost = TerrainUiThreadProbe.TabLayoutTicks;
                latency.Mark(TerrainLatencyPhase.WakePosted);

                // InvokeOnUiThread here, deliberately, even though the dispatch path uses Eto's
                // AsyncInvoke. Swapping this one to AsyncInvoke was tried on 2026-09-19 because the
                // wake marshal is the dominant cost of an edit, and it measured **three times worse**:
                // median wake 320 -> 1,079 ms and edit-to-visible 454 -> 1,140 ms over a 60-sample
                // gesture. The two call sites want different things - dispatch needs a queue that will
                // not run it inline, this needs whichever queue the host drains soonest - and on this
                // evidence that is Rhino's. Do not "unify" them.
                RhinoApp.InvokeOnUiThread((Action)(() =>
                {
                    var controller = (TerrainController)state!;
                    int ticksWhileWaiting = Volatile.Read(ref controller._buildWakeTicks) - ticksAtPost;
                    double panelMs = TerrainUiThreadProbe.TicksToMilliseconds(
                        TerrainUiThreadProbe.PanelRefreshTicks - panelTicksAtPost);
                    int panelRefreshes = TerrainUiThreadProbe.PanelRefreshCount - panelCountAtPost;
                    latency.Mark(
                        TerrainLatencyPhase.WakeRan,
                        $"{ticksWhileWaiting} wake ticks, timer {(controller._buildWakeTimer?.Started == true ? "running" : "stopped")}; " +
                        $"panel refresh {panelMs:N0} ms over {panelRefreshes} runs " +
                        $"(tab layout {TerrainUiThreadProbe.TicksToMilliseconds(TerrainUiThreadProbe.TabLayoutTicks - tabTicksAtPost):N0} ms)");
                    controller.PumpFinishedBuilds();
                }));
            },
            this,
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);

        // The post above is free but does not make the host look at its queue; this does.
        EnsureBuildWakeTimer();

        terrain.LastBuildMessage = mode == TerrainBuildMode.Preview
            ? $"Previewing terrain #{buildVersion:N0}..."
            : $"Building terrain #{buildVersion:N0}...";
        RaiseStatusChanged();
    }

    private bool BuildTerrainSynchronously(
        RhinoDoc doc,
        DocumentState state,
        TerrainDefinition terrain,
        TerrainBuildMode mode,
        long? requestedBuildVersion = null)
    {
        var rebuildState = GetRebuildState(doc.RuntimeSerialNumber, terrain.TerrainId);
        long buildVersion = requestedBuildVersion ?? Math.Max(rebuildState.RequestedVersion, rebuildState.AppliedVersion + 1);
        rebuildState.RequestedVersion = Math.Max(rebuildState.RequestedVersion, buildVersion);
        rebuildState.RunningVersion = buildVersion;
        rebuildState.RunningMode = mode;
        rebuildState.CancelRequested = false;
        rebuildState.IsBuilding = true;
        rebuildState.BuildStartedUtc = DateTime.UtcNow;
        rebuildState.LatestStep = null;

        if (!ConfirmLongRunningBuild(doc, terrain, GetRuntimeCache(doc.RuntimeSerialNumber, terrain.TerrainId), rebuildState, mode, buildVersion))
        {
            rebuildState.IsBuilding = false;
            rebuildState.RunningVersion = 0;
            return false;
        }

        if (mode == TerrainBuildMode.Final)
            ClearUnbuiltEdits(doc.RuntimeSerialNumber, terrain.TerrainId);

        terrain.LastBuildMessage = mode == TerrainBuildMode.Preview
            ? $"Previewing terrain #{buildVersion:N0}..."
            : $"Building terrain #{buildVersion:N0}...";
        WriteBuildStarted(terrain, mode, buildVersion);
        RaiseStateChanged();

        TerrainRuntimeCache? workerCache = null;
        try
        {
            var latency = new TerrainLatencyScope(
                doc.RuntimeSerialNumber,
                terrain.TerrainId,
                buildVersion,
                rebuildState.BuildGeneration,
                mode);
            latency.Mark(TerrainLatencyPhase.Dispatch, "synchronous");
            latency.Mark(TerrainLatencyPhase.SnapshotStart, $"{terrain.Modifiers.Count:N0} modifiers");
            var snapshotTimer = Stopwatch.StartNew();
            TerrainBuildSnapshot snapshot = CreateBuildSnapshot(
                doc,
                terrain,
                includeSectionTerrains: mode == TerrainBuildMode.Final);
            snapshotTimer.Stop();
            latency.Mark(TerrainLatencyPhase.SnapshotEnd);

            var workerCacheTimer = Stopwatch.StartNew();
            workerCache = GetRuntimeCache(doc.RuntimeSerialNumber, terrain.TerrainId).CreateWorkerCopy();
            workerCacheTimer.Stop();
            latency.Mark(TerrainLatencyPhase.CloneEnd);
            latency.Mark(TerrainLatencyPhase.WorkerQueued);

            BackgroundBuildResult result = ExecuteBackgroundBuild(
                snapshot,
                workerCache,
                mode,
                buildVersion,
                rebuildState.BuildGeneration,
                snapshotTimer.Elapsed,
                workerCacheTimer.Elapsed,
                CancellationToken.None,
                reportProgress: null,
                latency);
            latency.Mark(TerrainLatencyPhase.CompletionDispatch, "synchronous");
            if (result.WasCanceled || rebuildState.RequestedVersion > buildVersion)
            {
                terrain.LastBuildMessage = rebuildState.RequestedVersion > buildVersion
                    ? $"{mode} #{buildVersion:N0} cancelled; newer request queued."
                    : $"{mode} #{buildVersion:N0} cancelled.";
                terrain.LastStructuredDiagnostics.Clear();
                WriteBuildCancelled(terrain, mode, buildVersion);
                RaiseStateChanged();
                return false;
            }

            if (result.Error != null || result.Build == null)
            {
                if (mode == TerrainBuildMode.Final)
                    terrain.LastBuildUtc = DateTimeOffset.UtcNow;

                terrain.LastBuildMessage = FormatBuildFailureStatus(mode, buildVersion, result.Error);
                terrain.LastStructuredDiagnostics.Clear();
                WriteBuildFailed(terrain, mode, buildVersion);
                if (mode == TerrainBuildMode.Final)
                    Save(doc, state);
                return false;
            }

            ApplySuccessfulBuild(doc, state, terrain, GetRuntimeCache(doc.RuntimeSerialNumber, terrain.TerrainId), rebuildState, result);
            return true;
        }
        finally
        {
            // A no-op after a merge; otherwise disposes the stage meshes this build made.
            workerCache?.DiscardOwnedMeshOutputs();
            rebuildState.IsBuilding = false;
            rebuildState.RunningVersion = 0;
            rebuildState.CancelRequested = false;
        }
    }

    private BackgroundBuildResult ExecuteBackgroundBuild(
        TerrainBuildSnapshot snapshot,
        TerrainRuntimeCache workerCache,
        TerrainBuildMode mode,
        long buildVersion,
        long buildGeneration,
        TimeSpan snapshotElapsed,
        TimeSpan workerCacheCloneElapsed,
        CancellationToken cancellationToken,
        Action<TerrainBuildProgress>? reportProgress = null,
        TerrainLatencyScope? latency = null,
        Action<Mesh, Mesh?, IReadOnlyList<ConstraintPolyline>, TerrainColoring>? publishInterimGeometry = null)
    {
        var timer = Stopwatch.StartNew();
        latency?.Mark(TerrainLatencyPhase.WorkerStart);
        Task<TerrainColoring>? coloring = null;
        ulong primaryFingerprint = 0;
        void ColorGeometry(Mesh primary, Mesh? baseMesh, IReadOnlyList<ConstraintPolyline> designLines)
        {
            // Reads the arrays once here, so the colouring and the output stages share them.
            primaryFingerprint = TerrainBuildService.ComputeMeshFingerprint(primary);
            if (TerrainColoring.ReadsOtherGeometry(snapshot.Terrain))
                coloring = Task.FromResult(TerrainColoring.Prepare(snapshot, primary, baseMesh ?? primary, designLines));
            else
                coloring = Task.Run(() => TerrainColoring.Prepare(snapshot, primary, baseMesh ?? primary, designLines));
            publishInterimGeometry?.Invoke(primary, baseMesh, designLines, coloring.GetAwaiter().GetResult());
        }

        try
        {
            TerrainBuildResult build = _buildService.Build(
                snapshot,
                workerCache,
                mode,
                () => cancellationToken.IsCancellationRequested,
                reportProgress,
                latency,
                mode == TerrainBuildMode.Final ? ColorGeometry : null);
            build.PrimaryMeshFingerprint = primaryFingerprint;
            build.Coloring = coloring?.GetAwaiter().GetResult();
            build.ReferencedTerrainFingerprints = new Dictionary<Guid, ulong>(snapshot.ReferencedTerrainFingerprints);
            timer.Stop();
            latency?.Mark(TerrainLatencyPhase.WorkerEnd, "ok");
            return new BackgroundBuildResult(
                buildVersion,
                buildGeneration,
                mode,
                snapshot.Terrain,
                build,
                workerCache,
                snapshotElapsed,
                workerCacheCloneElapsed,
                timer.Elapsed,
                WasCanceled: false,
                Error: null);
        }
        catch (OperationCanceledException)
        {
            timer.Stop();
            latency?.Mark(TerrainLatencyPhase.WorkerEnd, "cancelled");
            return new BackgroundBuildResult(
                buildVersion,
                buildGeneration,
                mode,
                snapshot.Terrain,
                Build: null,
                WorkerCache: workerCache,
                SnapshotElapsed: snapshotElapsed,
                WorkerCacheCloneElapsed: workerCacheCloneElapsed,
                BuildElapsed: timer.Elapsed,
                WasCanceled: true,
                Error: null);
        }
        catch (Exception ex)
        {
            timer.Stop();
            latency?.Mark(TerrainLatencyPhase.WorkerEnd, $"failed: {ex.GetType().Name}");
            return new BackgroundBuildResult(
                buildVersion,
                buildGeneration,
                mode,
                snapshot.Terrain,
                Build: null,
                WorkerCache: workerCache,
                SnapshotElapsed: snapshotElapsed,
                WorkerCacheCloneElapsed: workerCacheCloneElapsed,
                BuildElapsed: timer.Elapsed,
                WasCanceled: false,
                Error: ex);
        }
        finally
        {
            // A build that was cancelled or failed must still let go of the mesh before its cache is freed.
            _ = coloring == null ? null : Task.WhenAny(coloring).GetAwaiter().GetResult().Exception;
            snapshot.DisposeSectionTerrainMeshes();
        }
    }

    private void CompleteBackgroundBuild(
        RhinoDoc doc,
        DocumentState state,
        TerrainDefinition terrain,
        TerrainRebuildState rebuildState,
        BackgroundBuildResult result)
    {
        try
        {
            CompleteBackgroundBuildCore(doc, state, terrain, rebuildState, result);
        }
        finally
        {
            // Every exit but a merge leaves stage meshes this build made that nothing will read. After a
            // merge the worker cache is empty, so this is a no-op there.
            result.WorkerCache.DiscardOwnedMeshOutputs();
        }
    }

    private void CompleteBackgroundBuildCore(
        RhinoDoc doc,
        DocumentState state,
        TerrainDefinition terrain,
        TerrainRebuildState rebuildState,
        BackgroundBuildResult result)
    {
        rebuildState.IsBuilding = false;
        rebuildState.RunningVersion = 0;
        rebuildState.CancelRequested = false;
        TerrainLatencyScope latency = LatencyScopeFor(doc, terrain, result);

        TerrainCompletionOutcome outcome = TerrainBuildSchedulingPolicy.DecideCompletion(
                    result.Generation,
                    rebuildState.BuildGeneration,
                    result.Version,
                    rebuildState.RequestedVersion,
                    result.WasCanceled,
                    result.Error != null,
                    result.Build != null);
        switch (outcome)
        {
            case TerrainCompletionOutcome.DiscardStaleGeneration:
                latency.Mark(TerrainLatencyPhase.Closed, "discarded (stale generation)");
                terrain.LastBuildMessage = $"{result.Mode} #{result.Version:N0} discarded after reset.";
                terrain.LastStructuredDiagnostics.Clear();
                WriteBuildCancelled(terrain, result.Mode, result.Version);
                RaiseStateChanged();
                return;

            case TerrainCompletionOutcome.SupersededMayPublish:
            case TerrainCompletionOutcome.SupersededDiscard:
                // A build that a newer edit overtook but that still ran to completion is the frame a
                // gesture is made of, so show it rather than discarding the work. Only a result that was
                // cancelled, failed, or is too old to be useful falls through to the old behaviour.
                if (outcome == TerrainCompletionOutcome.SupersededMayPublish &&
                    PublishSupersededGeometry(
                        doc, terrain, GetRuntimeCache(doc.RuntimeSerialNumber, terrain.TerrainId), result))
                {
                    latency.Mark(TerrainLatencyPhase.Closed, "superseded, published as preview");
                    return;
                }

                latency.Mark(TerrainLatencyPhase.Closed, "superseded");
                terrain.LastBuildMessage = $"{result.Mode} #{result.Version:N0} cancelled; newer request queued.";
                terrain.LastStructuredDiagnostics.Clear();
                WriteBuildCancelled(terrain, result.Mode, result.Version);
                RaiseStateChanged();
                return;

            case TerrainCompletionOutcome.Cancelled:
                DropDragFrame(doc.RuntimeSerialNumber, terrain.TerrainId);
                if (result.Mode == TerrainBuildMode.Final)
                    terrain.LastBuildUtc = DateTimeOffset.UtcNow;

                latency.Mark(TerrainLatencyPhase.Closed, "cancelled");
                terrain.LastBuildMessage = $"{result.Mode} #{result.Version:N0} cancelled.";
                terrain.LastStructuredDiagnostics.Clear();
                WriteBuildCancelled(terrain, result.Mode, result.Version);
                RaiseStateChanged();
                return;

            case TerrainCompletionOutcome.Failed:
                DropDragFrame(doc.RuntimeSerialNumber, terrain.TerrainId);
                if (result.Mode == TerrainBuildMode.Final)
                    terrain.LastBuildUtc = DateTimeOffset.UtcNow;

                latency.Mark(TerrainLatencyPhase.Closed, "failed");
                terrain.LastBuildMessage = FormatBuildFailureStatus(result.Mode, result.Version, result.Error);
                terrain.LastStructuredDiagnostics.Clear();
                WriteBuildFailed(terrain, result.Mode, result.Version);
                if (result.Mode == TerrainBuildMode.Final)
                    Save(doc, state);
                return;
        }

        ApplySuccessfulBuild(doc, state, terrain, GetRuntimeCache(doc.RuntimeSerialNumber, terrain.TerrainId), rebuildState, result);
    }

    private static TerrainLatencyScope LatencyScopeFor(RhinoDoc doc, TerrainDefinition terrain, BackgroundBuildResult result) =>
        new(doc.RuntimeSerialNumber, terrain.TerrainId, result.Version, result.Generation, result.Mode);

    private void ApplySuccessfulBuild(
        RhinoDoc doc,
        DocumentState state,
        TerrainDefinition terrain,
        TerrainRuntimeCache runtimeCache,
        TerrainRebuildState rebuildState,
        BackgroundBuildResult result)
    {
        TerrainBuildResult build = result.Build!;
        TerrainLatencyScope latency = LatencyScopeFor(doc, terrain, result);
        // The first final mesh enables cards elsewhere that compare against this terrain.
        bool firstFinal = result.Mode == TerrainBuildMode.Final && rebuildState.AppliedVersion == 0;
        build.RecordTiming("Snapshot build", result.SnapshotElapsed, $"{result.SnapshotTerrain.Modifiers.Count:N0} modifiers", MinorTimingDiagnosticThresholdMs);
        build.RecordTiming("Worker cache clone", result.WorkerCacheCloneElapsed, null, MinorTimingDiagnosticThresholdMs);

        var cacheMergeTimer = Stopwatch.StartNew();
        List<Mesh> displacedMeshes = runtimeCache.ReplaceBuildCachesFrom(result.WorkerCache);
        DisposeDisplacedCacheMeshesWhenSafe(displacedMeshes, rebuildState);
        cacheMergeTimer.Stop();
        latency.Mark(TerrainLatencyPhase.MergeEnd);
        build.RecordTiming("Worker cache merge", cacheMergeTimer.Elapsed, null, MinorTimingDiagnosticThresholdMs);

        SyncComputedModifierState(terrain, result.SnapshotTerrain);

        TimeSpan buildElapsed = result.BuildElapsed;
        if (result.Mode == TerrainBuildMode.Final)
        {
            terrain.LastBuildUtc = DateTimeOffset.UtcNow;
            terrain.LastAnalysisResults = TerrainRuntimeCacheCloner.CloneAnalyses(build.AnalysisResults);
            ClearLegacyOutputState(doc, terrain);
            // Remove managed live outputs left behind by older preview/output paths or a failed
            // replacement. Current preview geometry is conduit-only and must never accumulate in doc.
            PurgeOrphanedOwnedObjects(doc, terrain);
            runtimeCache.LastFinalDuration = buildElapsed;
            runtimeCache.ObserveDependentOutputsDuration(build.DependentOutputsElapsed);
            rebuildState.AppliedVersion = result.Version;
        }
        else
        {
            runtimeCache.LastPreviewDuration = buildElapsed;
            rebuildState.AppliedPreviewVersion = result.Version;
        }

        var displayTimer = Stopwatch.StartNew();
        UpdateDisplayState(doc, terrain, runtimeCache, build, result.Version);
        bool sectionReferenceMeshChanged = false;
        if (result.Mode == TerrainBuildMode.Final)
        {
            ulong finalMeshFingerprint = build.PrimaryMeshFingerprint;
            sectionReferenceMeshChanged = finalMeshFingerprint != runtimeCache.LastFinalMeshFingerprint;
            runtimeCache.LastFinalMeshFingerprint = finalMeshFingerprint;
            runtimeCache.ReferencedTerrainFingerprints = build.ReferencedTerrainFingerprints;
        }
        displayTimer.Stop();
        latency.Mark(TerrainLatencyPhase.DisplayEnd);
        TerrainDisplayState displayState = runtimeCache.DisplayState
            ?? throw new InvalidOperationException("Terrain display state was not produced by the build.");
        build.RecordTiming("Display refresh", displayTimer.Elapsed, DescribeDisplayState(displayState), StageTimingDiagnosticThresholdMs);
        TimeSpan commandElapsed = result.SnapshotElapsed + result.WorkerCacheCloneElapsed + buildElapsed +
                                  cacheMergeTimer.Elapsed + displayTimer.Elapsed;

        if (result.Mode == TerrainBuildMode.Final)
        {
            SyncTerrainObjects(doc, terrain, build);
            latency.Mark(TerrainLatencyPhase.SyncEnd);
            terrain.LastStructuredDiagnostics = build.StructuredDiagnostics.ToList();
            terrain.LastBuildMessage = build.Diagnostics.Count == 0
                ? "Build succeeded."
                : string.Join(System.Environment.NewLine, build.Diagnostics.Take(8));

            // The document's string table only mirrors the in-memory state (WriteDocument serializes that
            // state when the file is saved, and undo snapshots it), so the write waits for the next idle,
            // after the redraw. Writing it here cost 1 s per edit in a live 44k-object document, where
            // something else reacts to document-string changes; the same write is free in a clean Rhino.
            var saveTimer = Stopwatch.StartNew();
            QueuePendingDocumentSave(doc.RuntimeSerialNumber, delayMs: 0, raiseStateChanged: false);
            saveTimer.Stop();
            latency.Mark(TerrainLatencyPhase.SaveEnd);
            build.RecordTiming("Document save", saveTimer.Elapsed, $"{state.Terrains.Count:N0} terrains; queued for idle", MinorTimingDiagnosticThresholdMs);

            var redrawTimer = Stopwatch.StartNew();
            doc.Views.Redraw();
            redrawTimer.Stop();
            latency.Mark(TerrainLatencyPhase.RedrawEnd);
            build.RecordTiming("Viewport redraw", redrawTimer.Elapsed, null, MinorTimingDiagnosticThresholdMs);

            var totalTimingDetail = $"snapshot {FormatElapsed(result.SnapshotElapsed)}, clone {FormatElapsed(result.WorkerCacheCloneElapsed)}, build {FormatElapsed(buildElapsed)}, merge {FormatElapsed(cacheMergeTimer.Elapsed)}, display {FormatElapsed(displayTimer.Elapsed)}, save {FormatElapsed(saveTimer.Elapsed)}, redraw {FormatElapsed(redrawTimer.Elapsed)}; {DescribeDisplayState(displayState)}";
            build.RecordTiming(
                "Rebuild total",
                result.SnapshotElapsed + result.WorkerCacheCloneElapsed + buildElapsed + cacheMergeTimer.Elapsed + displayTimer.Elapsed + saveTimer.Elapsed + redrawTimer.Elapsed,
                totalTimingDetail,
                TotalTimingDiagnosticThresholdMs);
            terrain.LastBuildMessage = FormatBuildMessage(
                build.Diagnostics,
                result.SnapshotElapsed,
                result.WorkerCacheCloneElapsed,
                buildElapsed,
                cacheMergeTimer.Elapsed,
                displayTimer.Elapsed,
                saveTimer.Elapsed,
                redrawTimer.Elapsed,
                displayState,
                build.Timings,
                "Rebuild total");
            commandElapsed += saveTimer.Elapsed + redrawTimer.Elapsed;
            if (sectionReferenceMeshChanged)
                ScheduleTerrainDependents(doc, state, terrain.TerrainId);
            RebuildTerrainsWaitingOn(doc, terrain.TerrainId);
        }
        else
        {
            terrain.LastStructuredDiagnostics = build.StructuredDiagnostics.ToList();
            build.RecordTiming(
                "Preview total",
                result.SnapshotElapsed + result.WorkerCacheCloneElapsed + buildElapsed + cacheMergeTimer.Elapsed + displayTimer.Elapsed,
                $"snapshot {FormatElapsed(result.SnapshotElapsed)}, clone {FormatElapsed(result.WorkerCacheCloneElapsed)}, build {FormatElapsed(buildElapsed)}, merge {FormatElapsed(cacheMergeTimer.Elapsed)}, display {FormatElapsed(displayTimer.Elapsed)}; {DescribeDisplayState(displayState)}",
                TotalTimingDiagnosticThresholdMs);

            terrain.LastBuildMessage = FormatBuildMessage(
                new[] { "Final rebuild queued." }.Concat(build.Diagnostics),
                result.SnapshotElapsed,
                result.WorkerCacheCloneElapsed,
                buildElapsed,
                cacheMergeTimer.Elapsed,
                displayTimer.Elapsed,
                null,
                null,
                displayState,
                build.Timings,
                "Preview total");

            var redrawTimer = Stopwatch.StartNew();
            doc.Views.Redraw();
            redrawTimer.Stop();
            latency.Mark(TerrainLatencyPhase.RedrawEnd);
            build.RecordTiming("Viewport redraw", redrawTimer.Elapsed, null, MinorTimingDiagnosticThresholdMs);
            commandElapsed += redrawTimer.Elapsed;
        }

        latency.Mark(TerrainLatencyPhase.Closed, "applied");
        WriteBuildFinished(terrain, result.Mode, result.Version, commandElapsed);
        string? cardResults = TryComputeCardResultSignature(doc, terrain);
        // A terrain other terrains compare against changes what *their* cards say (see
        // GetReferenceTerrainStatus), and the visible card may be one of those, so it always refreshes.
        // A card that drew a placeholder while this build ran ("count pending") is stale whatever the
        // results are: they may match the previous build's exactly (seen live after a Scatter reorder).
        bool cardsUnchanged = !firstFinal && cardResults != null && cardResults == runtimeCache.LastCardResultSignature
            && !runtimeCache.CardsShowPendingResults
            && !IsComparedAgainst(GetState(doc), terrain.TerrainId);
        runtimeCache.LastCardResultSignature = cardResults;
        runtimeCache.CardsShowPendingResults = false;
        if (cardsUnchanged)
            RaiseStatusChanged();
        else
            RaiseStateChanged();
    }

    /// <summary>
    /// What the cards show of this terrain's build results (see <see cref="TerrainCardResultSignature"/>);
    /// null when it cannot be computed, which callers treat as changed.
    /// </summary>
    private string? TryComputeCardResultSignature(RhinoDoc doc, TerrainDefinition terrain)
    {
        try
        {
            TerrainDisplayState? displayState = GetRuntimeCache(doc.RuntimeSerialNumber, terrain.TerrainId).DisplayState;
            var diagnostics = displayState?.RuntimeOverlays
                .Where(item => item.Channel == RuntimeOverlayChannel.Diagnostic)
                .Select(item => (item.Owner, item.Severity))
                ?? Enumerable.Empty<(RuntimeOverlayOwner, RuntimeOverlaySeverity)>();
            var warnings = terrain.Modifiers
                .Where(modifier => modifier is SmoothModifierDefinition or SculptModifierDefinition)
                .Select(modifier => (modifier.Id, GetModifierMeshQualityWarning(doc, terrain.TerrainId, modifier.Id)));
            return TerrainCardResultSignature.Compute(
                terrain,
                GetZoneAnalysisResults(doc, terrain.TerrainId),
                diagnostics,
                warnings,
                terrain.Modifiers.Select(modifier => (modifier.Id, GetModifierStageReport(doc, terrain.TerrainId, modifier.Id))),
                displayState?.ScatterSummaries);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private static string FormatBuildMessage(
        IEnumerable<string> diagnosticLines,
        TimeSpan snapshotElapsed,
        TimeSpan cloneElapsed,
        TimeSpan buildElapsed,
        TimeSpan mergeElapsed,
        TimeSpan displayElapsed,
        TimeSpan? saveElapsed,
        TimeSpan? redrawElapsed,
        TerrainDisplayState displayState,
        IEnumerable<TerrainBuildTiming> timings,
        string totalStageName)
    {
        // The first line is the collapsed Status row (design review UI-R6): the outcome and how long it took.
        var timingList = timings as IReadOnlyCollection<TerrainBuildTiming> ?? timings.ToList();
        TimeSpan total = timingList.FirstOrDefault(t => t.Stage == totalStageName)?.Elapsed ?? buildElapsed;
        bool preview = totalStageName.StartsWith("Preview", StringComparison.Ordinal);
        var lines = new List<string> { $"{(preview ? "Preview updated" : "Built")} in {FormatElapsed(total)}" };
        lines.AddRange(diagnosticLines.Where(static line => !string.IsNullOrWhiteSpace(line)));

        lines.Add("summary:");
        lines.Add($"snapshot: {FormatElapsed(snapshotElapsed)}");
        lines.Add($"clone: {FormatElapsed(cloneElapsed)}");
        lines.Add($"build: {FormatElapsed(buildElapsed)}");
        lines.Add($"merge: {FormatElapsed(mergeElapsed)}");
        lines.Add($"display: {FormatElapsed(displayElapsed)}");
        if (saveElapsed.HasValue)
            lines.Add($"save: {FormatElapsed(saveElapsed.Value)}");
        if (redrawElapsed.HasValue)
            lines.Add($"redraw: {FormatElapsed(redrawElapsed.Value)}");
        lines.Add($"outputs: {DescribeDisplayState(displayState)}");

        lines.Add("stages:");
        foreach (TerrainBuildTiming timing in timingList.Where(t => t.Stage != totalStageName))
        {
            string detail = timing.Detail ?? string.Empty;
            if (timing.IsCacheHit && !detail.Contains("cache hit", StringComparison.OrdinalIgnoreCase))
                detail = string.IsNullOrWhiteSpace(detail) ? "cache hit" : $"{detail}; cache hit";

            lines.Add(string.IsNullOrWhiteSpace(detail)
                ? $"  {timing.Stage}: {FormatElapsed(timing.Elapsed)}"
                : $"  {timing.Stage}: {FormatElapsed(timing.Elapsed)} ({detail})");
        }

        return string.Join(System.Environment.NewLine, lines);
    }

    private static void SyncComputedModifierState(TerrainDefinition targetTerrain, TerrainDefinition sourceTerrain)
    {
        foreach (var sourceModifier in sourceTerrain.Modifiers.OfType<InSituStairModifierDefinition>())
        {
            if (targetTerrain.Modifiers.FirstOrDefault(modifier => modifier.Id == sourceModifier.Id) is not InSituStairModifierDefinition targetModifier)
                continue;

            targetModifier.ComputedSurfaceCount = sourceModifier.ComputedSurfaceCount;
            targetModifier.ComputedTreadDepthSummary = sourceModifier.ComputedTreadDepthSummary;
            targetModifier.ComputedStepCountSummary = sourceModifier.ComputedStepCountSummary;
        }
    }

    private static string FormatBuildFailureStatus(TerrainBuildMode mode, long version, Exception? error)
    {
        string header = $"{BuildCommandLabel(mode)} #{version:N0} failed.";
        return error == null
            ? $"{header}{System.Environment.NewLine}Unknown build error."
            : $"{header}{System.Environment.NewLine}{error}";
    }

    private static void WriteBuildStarted(TerrainDefinition terrain, TerrainBuildMode mode, long version) =>
        RhinoApp.WriteLine($"[MoleHill] {terrain.Name}: {BuildCommandLabel(mode)} #{version:N0} started.");

    private static void WriteBuildFinished(
        TerrainDefinition terrain,
        TerrainBuildMode mode,
        long version,
        TimeSpan elapsed) =>
        RhinoApp.WriteLine(
            $"[MoleHill] {terrain.Name}: {BuildCommandLabel(mode)} #{version.ToString("N0", CultureInfo.InvariantCulture)} " +
            $"finished in {FormatElapsed(elapsed)}.");

    private static void WriteBuildCancelled(TerrainDefinition terrain, TerrainBuildMode mode, long version) =>
        RhinoApp.WriteLine($"[MoleHill] {terrain.Name}: {BuildCommandLabel(mode)} #{version:N0} cancelled.");

    private static void WriteBuildFailed(TerrainDefinition terrain, TerrainBuildMode mode, long version) =>
        RhinoApp.WriteLine(
            $"[MoleHill] {terrain.Name}: {BuildCommandLabel(mode)} #{version:N0} failed. See MoleHill Status for details.");

    private static string BuildCommandLabel(TerrainBuildMode mode) =>
        mode == TerrainBuildMode.Preview ? "Preview" : "Build";

    private readonly record struct PendingBuildRequest(DateTime DueAtUtc, long Version);

    private readonly record struct BackgroundBuildResult(
        long Version,
        long Generation,
        TerrainBuildMode Mode,
        TerrainDefinition SnapshotTerrain,
        TerrainBuildResult? Build,
        TerrainRuntimeCache WorkerCache,
        TimeSpan SnapshotElapsed,
        TimeSpan WorkerCacheCloneElapsed,
        TimeSpan BuildElapsed,
        bool WasCanceled,
        Exception? Error);

    private sealed record QueuedBuildProgress(
        long Version,
        long Generation,
        TerrainBuildMode Mode,
        TerrainBuildProgress Progress);

    private static string FormatElapsed(TimeSpan elapsed)
    {
        return elapsed.TotalSeconds.ToString("0.##", CultureInfo.InvariantCulture) + " s";
    }
}
