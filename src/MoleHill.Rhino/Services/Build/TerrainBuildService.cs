using System.Diagnostics;
using MoleHill.Core.Engine;
using MoleHill.Core.Grading;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using MoleHill.Shared;
using Rhino;
using RhinoMesh = Rhino.Geometry.Mesh;

namespace MoleHill.Rhino.Services;

internal sealed partial class TerrainBuildService
{
    internal const int StageTimingDiagnosticThresholdMs = 250;

    /// <summary>Analyses, zones, markers, objects, scatter and reports: the steps after the modifiers.</summary>
    private const int OutputFamilyStepCount = 6;

    /// <summary>
    /// How much of the upstream vertex count a Retaining Wall constrained rebuild must retain to be
    /// accepted. Breakline insertion adds vertices, so any real loss means the rebuild reseeded from
    /// the boundary and discarded the interior. Generous, because legitimate tiny-face cleanup trims
    /// a handful: this is a floor against wholesale detail loss, not a quality measure.
    /// </summary>
    internal const double RetainingWallRebuildMinimumVertexRatio = 0.90;
    internal const int InSituStairTreadDepthWarningColorArgb = unchecked((int)0xFFFF0000);

    public TerrainBuildResult Build(
        RhinoDoc doc,
        TerrainDefinition terrain,
        TerrainRuntimeCache runtimeCache,
        TerrainBuildMode mode = TerrainBuildMode.Final,
        Func<bool>? shouldCancel = null,
        Action<TerrainBuildProgress>? reportProgress = null,
        TerrainLatencyScope? latency = null,
        Action<RhinoMesh, RhinoMesh?, IReadOnlyList<ConstraintPolyline>>? onGeometryReady = null)
    {
        TerrainBuildSnapshot snapshot = TerrainBuildSnapshotBuilder.Create(doc, terrain);
        return Build(snapshot, runtimeCache, mode, shouldCancel, reportProgress, latency, onGeometryReady);
    }

    public TerrainBuildResult Build(
        TerrainBuildSnapshot snapshot,
        TerrainRuntimeCache runtimeCache,
        TerrainBuildMode mode = TerrainBuildMode.Final,
        Func<bool>? shouldCancel = null,
        Action<TerrainBuildProgress>? reportProgress = null,
        TerrainLatencyScope? latency = null,
        Action<RhinoMesh, RhinoMesh?, IReadOnlyList<ConstraintPolyline>>? onGeometryReady = null) =>
        // Everything a build writes - drawn labels, results, Status messages - uses point decimals, as Rhino
        // does, whatever the Windows locale; formatting sites need not each remember to say so.
        MoleHill.Rhino.Registry.SummaryText.Invariant(() =>
            BuildCore(snapshot, runtimeCache, mode, shouldCancel, reportProgress, latency, onGeometryReady));

    private TerrainBuildResult BuildCore(
        TerrainBuildSnapshot snapshot,
        TerrainRuntimeCache runtimeCache,
        TerrainBuildMode mode,
        Func<bool>? shouldCancel,
        Action<TerrainBuildProgress>? reportProgress,
        TerrainLatencyScope? latency,
        Action<RhinoMesh, RhinoMesh?, IReadOnlyList<ConstraintPolyline>>? onGeometryReady)
    {
        var totalTimer = Stopwatch.StartNew();
        TerrainDefinition terrain = snapshot.Terrain;
        var build = new TerrainBuildResult
        {
            Mode = mode,
            HasDeferredOutputs = mode != TerrainBuildMode.Final
        };
        var usedStageKeys = new HashSet<string>(StringComparer.Ordinal);
        RhinoMesh? currentMesh = null;
        RhinoMesh? baseMesh = null;
        ulong currentMeshFingerprint = 0;
        ulong baseMeshFingerprint = 0;
        AddToleranceDiagnostics(build, GetToleranceProfile(snapshot, terrain));

        // Stage boundaries for the Status header's "Remesh (3 of 9)": each enabled modifier, then the six
        // output families a final build runs. A step the build skips (an inert card, no mesh to analyse)
        // is simply passed over, so the count is an upper bound and never runs past it.
        int stepCount = terrain.Modifiers.Count(modifier => modifier.IsEnabled)
            + (mode == TerrainBuildMode.Final ? OutputFamilyStepCount : 0);
        int step = 0;
        void ReportStep(string stage)
        {
            step++;
            reportProgress?.Invoke(TerrainBuildProgress.ForStep(stage, step, stepCount, totalTimer.Elapsed));
        }

        // Drag frames only: what the last final build handed to the stage about to run.
        StageCacheEntry? settledIncoming = null;
        bool carriedPastStack = false;

        foreach (var indexedModifier in terrain.Modifiers.Select((modifier, index) => (modifier, index)).Where(item => item.modifier.IsEnabled))
        {
            ThrowIfCancellationRequested(shouldCancel);
            ModifierDefinition modifier = indexedModifier.modifier;
            ReportStep(string.IsNullOrWhiteSpace(modifier.Label) ? modifier.GetType().Name : modifier.Label);

            // Registry dispatch (Blender-style): the type's descriptor owns its build step. A null
            // descriptor means an unregistered modifier type — skip it, exactly as the old switch's
            // missing case did.
            ModifierTypeDescriptor? descriptor = TerrainTypeRegistry.ForModifierType(modifier.GetType());
            if (descriptor == null)
            {
                continue;
            }

            // A card that cannot change the terrain yet passes it through untouched, fingerprint and all,
            // so every stage below still hits its cache.
            if (descriptor.InertReason(modifier, snapshot) is { } inertReason)
            {
                ReportInertModifier(build, modifier, inertReason);
                continue;
            }

            string stageKey = TerrainStageKey.ForMode(mode, TerrainStageKey.CreateModifier(modifier));
            usedStageKeys.Add(stageKey);

            StageCacheEntry? settledOutput = null;
            if (mode == TerrainBuildMode.Drag)
            {
                runtimeCache.StageEntries.TryGetValue(stageKey, out settledOutput);
                if (descriptor.CarriesDrag && currentMesh != null &&
                    TryCarryDragChange(snapshot, terrain, runtimeCache, settledIncoming, settledOutput,
                        currentMesh, currentMeshFingerprint) is { } carried)
                {
                    currentMesh = carried;
                    carriedPastStack = true;
                    AddSettledCardObjects(build, runtimeCache, terrain.Modifiers.Skip(indexedModifier.index));
                    break;
                }
            }

            var context = new ModifierBuildContext
            {
                Snapshot = snapshot,
                Terrain = terrain,
                Modifier = modifier,
                Index = indexedModifier.index,
                StageKey = stageKey,
                Mode = mode,
                Build = build,
                RuntimeCache = runtimeCache,
                UsedStageKeys = usedStageKeys,
                ShouldCancel = shouldCancel,
                ReportProgress = reportProgress,
                CurrentMesh = currentMesh,
                CurrentMeshFingerprint = currentMeshFingerprint,
                BaseMesh = baseMesh,
                BaseMeshFingerprint = baseMeshFingerprint,
            };

            descriptor.RunBuildStage(context);

            currentMesh = context.CurrentMesh;
            currentMeshFingerprint = context.CurrentMeshFingerprint;
            baseMesh = context.BaseMesh;
            baseMeshFingerprint = context.BaseMeshFingerprint;
            settledIncoming = settledOutput;
        }

        TriangulateModifierDefinition? boundaryOwner = GetBoundaryOwner(terrain);
        bool hasShapeBoundaries = boundaryOwner != null &&
            (boundaryOwner.OuterBoundaries.HasReferences || boundaryOwner.HideBoundaries.HasReferences || boundaryOwner.ShowBoundaries.HasReferences);
        if (currentMesh != null && hasShapeBoundaries && !carriedPastStack)
        {
            ThrowIfCancellationRequested(shouldCancel);
            string trimCurrentKey = TerrainStageKey.ForMode(mode, BoundaryRolesStageKey);
            usedStageKeys.Add(trimCurrentKey);
            RhinoMesh currentInput = currentMesh;
            currentMesh = ExecuteCachedMeshStage(
                build,
                runtimeCache,
                trimCurrentKey,
                "Boundary Roles",
                ComputeBoundaryRoleStageFingerprint(snapshot, terrain, currentMeshFingerprint),
                () => ApplyTerrainBoundaryRoles(snapshot, terrain, currentInput, build, shouldCancel),
                result => DescribeModifierMeshResult("Boundary Roles", result),
                out currentMeshFingerprint,
                shouldCancel);
            if (baseMesh != null && !(mode == TerrainBuildMode.Drag && runtimeCache.DragSkipsBaseSurface))
            {
                string trimBaseKey = TerrainStageKey.ForMode(mode, "boundary-roles:base");
                usedStageKeys.Add(trimBaseKey);
                RhinoMesh baseInput = baseMesh;
                baseMesh = ExecuteCachedMeshStage(
                    build,
                    runtimeCache,
                    trimBaseKey,
                    "Boundary Roles Baseline",
                    ComputeBoundaryRoleStageFingerprint(snapshot, terrain, baseMeshFingerprint),
                    () => ApplyTerrainBoundaryRoles(snapshot, terrain, baseInput, build, shouldCancel),
                    result => DescribeModifierMeshResult("Boundary Roles Baseline", result),
                    out baseMeshFingerprint,
                    shouldCancel);
            }
        }

        build.PrimaryMesh = currentMesh;
        if (mode != TerrainBuildMode.Drag || !runtimeCache.DragSkipsBaseSurface)
        {
            build.BaseMesh = baseMesh ?? currentMesh;
            build.BaseMeshFingerprint = baseMesh == null ? currentMeshFingerprint : baseMeshFingerprint;
        }

        latency?.Mark(
            TerrainLatencyPhase.GeometryReady,
            currentMesh == null ? "no mesh" : $"{currentMesh.Vertices.Count:N0} verts, {currentMesh.Faces.Count:N0} faces");

        // The mesh the user is waiting to see is finished here, but the final-only output stages below have
        // yet to run - measured at 5.1 s of a 7.5 s wait on a 244k-face terrain with drainage analyses. Handed
        // over now, it can be coloured meanwhile and even shown early. The stages below keep reading it, so
        // a caller that shows it copies it first.
        var dependentOutputsTimer = new Stopwatch();
        if (onGeometryReady != null && mode == TerrainBuildMode.Final && currentMesh != null)
        {
            ThrowIfCancellationRequested(shouldCancel);
            onGeometryReady(currentMesh, baseMesh, build.PersistentHardConstraints.ToArray());
        }

        dependentOutputsTimer.Start();
        if (currentMesh != null && mode == TerrainBuildMode.Final)
        {
            ThrowIfCancellationRequested(shouldCancel);
            RhinoMesh analysisMesh = currentMesh;
            RhinoMesh baselineMesh = baseMesh ?? analysisMesh;

            // One reference projector per reference, for the whole build. A projection context depends
            // only on the reference geometry, so terrain-level analyses and zone outputs that compare
            // against the same reference share it instead of indexing that mesh twice. Statistics stay
            // on their own stricter key, which includes the current geometry, so different meshes still
            // produce independent results.
            var referenceProjectionCache = new Dictionary<ReferenceProjectionCacheKey, ReferenceProjectionContext>();

            ReportStep("Zones");
            string zonesStageKey = TerrainStageKey.ForMode(mode, "zones");
            usedStageKeys.Add(zonesStageKey);
            // Zones run before analyses and annotations: sections draw the zones' build-ups, so they need the
            // zone meshes. Nothing in the zone stage reads an analysis's output; the Earthworks figure it
            // re-measures at formation level is applied to the analysis summary once that exists.
            build.ZoneStageFingerprint = ComputeZonesFingerprint(
                snapshot,
                terrain,
                analysisMesh,
                baselineMesh,
                build.PersistentHardConstraints,
                currentMeshFingerprint,
                baseMeshFingerprint);
            ExecuteCachedZonesStage(
                build,
                runtimeCache,
                zonesStageKey,
                build.ZoneStageFingerprint,
                () => BuildTerrainZones(snapshot, analysisMesh, terrain, build, referenceProjectionCache, shouldCancel),
                () => $"{build.ZoneObjects.Count:N0} zone outputs",
                shouldCancel);
            latency?.Mark($"{TerrainLatencyPhase.OutputFamilyPrefix}zones", $"{build.ZoneObjects.Count:N0} zone outputs");

            ReportStep("Analyses");
            build.AnalysisResults.AddRange(BuildAnalyses(
                snapshot,
                terrain,
                baselineMesh,
                analysisMesh,
                baseMeshFingerprint,
                currentMeshFingerprint,
                build,
                runtimeCache,
                usedStageKeys,
                referenceProjectionCache,
                shouldCancel));
            latency?.Mark($"{TerrainLatencyPhase.OutputFamilyPrefix}analyses", $"{build.AnalysisResults.Count:N0} analyses");
            ApplyFormationEarthworks(build);

            ReportStep("Markers");
            string markersStageKey = TerrainStageKey.ForMode(mode, "markers");
            usedStageKeys.Add(markersStageKey);
            ExecuteCachedMarkersStage(
                build,
                runtimeCache,
                markersStageKey,
                ComputeMarkersFingerprint(snapshot, terrain, analysisMesh, currentMeshFingerprint),
                () => BuildMarkers(snapshot, terrain, analysisMesh, build, shouldCancel),
                () => $"{build.MarkerObjects.Count:N0} marker outputs",
                shouldCancel);
            latency?.Mark($"{TerrainLatencyPhase.OutputFamilyPrefix}markers", $"{build.MarkerObjects.Count:N0} marker outputs");

            ReportStep("Objects");
            string objectsStageKey = TerrainStageKey.ForMode(mode, "objects");
            usedStageKeys.Add(objectsStageKey);
            ExecuteCachedObjectsStage(
                build,
                runtimeCache,
                objectsStageKey,
                ComputeObjectsFingerprint(snapshot, terrain, analysisMesh, currentMeshFingerprint),
                () => BuildObjectPlacements(snapshot, terrain, analysisMesh, build, shouldCancel),
                () => $"{build.ObjectPlacements.Sum(static group => group.Placements.Count):N0} object placements",
                shouldCancel);
            latency?.Mark($"{TerrainLatencyPhase.OutputFamilyPrefix}objects", $"{build.ObjectPlacements.Sum(static group => group.Placements.Count):N0} placements");

            ReportStep("Scatter");
            string scatterStageKey = TerrainStageKey.ForMode(mode, "scatter");
            usedStageKeys.Add(scatterStageKey);
            ExecuteCachedScatterStage(
                build,
                runtimeCache,
                scatterStageKey,
                ComputeScatterFingerprint(snapshot, terrain, analysisMesh, currentMeshFingerprint),
                () => BuildScatterPlacements(snapshot, terrain, analysisMesh, build, shouldCancel),
                () => $"{build.ScatterObjects.Count:N0} scatter outputs",
                shouldCancel);

            // Report tables run last, and uncached, because their input is every other stage's output —
            // the zone schedule is not measured until the zones stage has run, so a report built with the
            // analyses would draw the previous build's zone figures, or none at all on a first build. A
            // cache key would have to fingerprint every stage's results to be correct, which costs more
            // than laying out a few hundred text entities.
            latency?.Mark($"{TerrainLatencyPhase.OutputFamilyPrefix}scatter", $"{build.ScatterObjects.Count:N0} scatter outputs");
            ReportStep("Reports");
            BuildReportTables(snapshot, terrain, analysisMesh, build, shouldCancel);
            latency?.Mark($"{TerrainLatencyPhase.OutputFamilyPrefix}reports");
        }

        latency?.Mark(TerrainLatencyPhase.OutputsEnd);

        ThrowIfCancellationRequested(shouldCancel);
        dependentOutputsTimer.Stop();
        build.DependentOutputsElapsed = dependentOutputsTimer.Elapsed;
        runtimeCache.PruneUnused(usedStageKeys, mode);
        AddFarFromOriginWarning(snapshot, build);
        totalTimer.Stop();
        build.RecordTiming("Build pipeline", totalTimer.Elapsed, DescribeBuildOutputs(build));
        return build;
    }

    /// <summary>
    /// Warns when the terrain lies so far from the world origin that single-precision rounding - every stage
    /// hands its mesh on as a Rhino mesh - approaches the tolerance the build itself works at. Raised per build
    /// from the finished terrain's extent, outside every stage cache, so a cache hit can neither drop nor
    /// repeat it.
    /// </summary>
    /// <remarks>
    /// Measured against the tightest working tolerance of the cards present, not the document's model
    /// tolerance: the build snaps and merges at its own tolerances (derived from the terrain detail size), and
    /// a model tolerance of a fraction of a millimetre warned on an ordinary site 156 m from the origin.
    /// </remarks>
    private static void AddFarFromOriginWarning(TerrainBuildSnapshot snapshot, TerrainBuildResult build)
    {
        RhinoMesh? mesh = build.PrimaryMesh ?? build.BaseMesh;
        if (mesh == null || mesh.Vertices.Count == 0)
            return;

        global::Rhino.Geometry.BoundingBox box = mesh.GetBoundingBox(accurate: false);
        double magnitude = Math.Max(
            Math.Max(Math.Abs(box.Min.X), Math.Abs(box.Max.X)),
            Math.Max(Math.Abs(box.Min.Y), Math.Abs(box.Max.Y)));
        (double tolerance, string limitedBy) = WorkingTolerance(snapshot);
        if (!CoordinatePrecision.IsTooFarFromOrigin(magnitude, tolerance))
            return;

        ModelUnitContext units = snapshot.ResolvedUnitContext;
        string problem =
            $"The terrain is {units.FormatLength(magnitude, "N0")} from the world origin, where Rhino's display and " +
            $"some of its mesh tools round coordinates to about {units.FormatLength(CoordinatePrecision.RoundingStep(magnitude), "G2")} " +
            $"({limitedBy} works at {units.FormatLength(tolerance, "G3")}). Expect slivers, merged points and failed " +
            "wall or grading insertions. ";

        // Moving the project only helps when the site would fit once centred. A site wider than that is too
        // wide wherever it sits, and then the honest advice is that this tolerance cannot hold it.
        double centred = CoordinatePrecision.CentredMagnitude(box.Min.X, box.Max.X, box.Min.Y, box.Max.Y);
        string advice = CoordinatePrecision.IsTooFarFromOrigin(centred, tolerance)
            ? $"The site itself is too wide for that tolerance: even centred on the origin it reaches " +
              $"{units.FormatLength(centred, "N0")}, where the rounding needs a tolerance of " +
              $"{units.FormatLength(CoordinatePrecision.ToleranceFor(centred), "G2")} or coarser."
            : "Run mhOrientToOrigin to move the project to the origin; the saved georeference restores " +
              "real-world coordinates on export.";
        string message = problem + advice;
        build.Diagnostics.Add("[Warning] " + message);
        build.StructuredDiagnostics.Add(GradingDiagnostic.Warning("terrain.far_from_origin", message, "Build"));
    }

    /// <summary>The tightest tolerance any enabled card of this terrain snaps or merges at, and which card.</summary>
    private static (double Tolerance, string LimitedBy) WorkingTolerance(TerrainBuildSnapshot snapshot)
    {
        TerrainTolerancePolicy.Profile profile = GetToleranceProfile(snapshot, snapshot.Terrain);
        (double Tolerance, string LimitedBy) tightest = (
            Math.Min(profile.InputMergeTolerance, profile.RemeshConstraintTolerance), "the terrain");
        foreach (ModifierDefinition modifier in snapshot.Terrain.Modifiers)
        {
            if (!modifier.IsEnabled)
                continue;

            (double Tolerance, string LimitedBy)? card = modifier switch
            {
                GradePathModifierDefinition or GradeLineModifierDefinition => (profile.GradePathTolerance, "Grade Path"),
                GradePadModifierDefinition => (profile.GradePadTolerance, "Grade Pad"),
                RetainingWallModifierDefinition wall => (profile.RetainingWallTolerance(wall.MaxWallWidth), "Retaining Wall"),
                _ => null
            };
            if (card is { } value && value.Tolerance < tightest.Tolerance)
                tightest = value;
        }

        return tightest;
    }

    private static void ReportInertModifier(TerrainBuildResult build, ModifierDefinition modifier, string reason)
    {
        build.RecordTiming(modifier.Label, TimeSpan.Zero, reason);
        build.RuntimeOverlays.Add(new RuntimeOverlayItem
        {
            StableId = $"modifier-inert:{modifier.Id:N}",
            Owner = new RuntimeOverlayOwner(RuntimeOverlayOwnerKind.Modifier, modifier.Id),
            Severity = RuntimeOverlaySeverity.Information,
            Code = "modifier.inert",
            Message = reason,
            ShortLabel = "Not applied"
        });
    }

    internal static RhinoMesh? ExecuteCachedMeshStage(
        TerrainBuildResult build,
        TerrainRuntimeCache runtimeCache,
        string stageKey,
        string stageName,
        ulong stageFingerprint,
        Func<RhinoMesh?> action,
        Func<RhinoMesh?, string?> detailFactory,
        out ulong outputFingerprint,
        Func<bool>? shouldCancel)
    {
        var timer = Stopwatch.StartNew();
        ThrowIfCancellationRequested(shouldCancel);
        if (runtimeCache.StageEntries.TryGetValue(stageKey, out var cachedEntry) &&
            cachedEntry.PreResolutionFingerprint == stageFingerprint)
        {
            RhinoMesh? cachedMesh = RestoreCachedMeshStage(build, cachedEntry, out outputFingerprint);
            timer.Stop();
            build.RecordTiming(stageName, timer.Elapsed, AppendCacheHitDetail(detailFactory(cachedMesh)));
            return cachedMesh;
        }

        int diagnosticsStart = build.Diagnostics.Count;
        int structuredDiagnosticsStart = build.StructuredDiagnostics.Count;
        int auxiliaryStart = build.AuxiliaryObjects.Count;
        int runtimeOverlayStart = build.RuntimeOverlays.Count;
        RhinoMesh? result = action();
        ThrowIfCancellationRequested(shouldCancel);

        return StoreMeshStageCache(
            build,
            runtimeCache,
            stageKey,
            stageName,
            stageFingerprint,
            stageFingerprint,
            result,
            build.PersistentHardConstraints,
            build.AuxiliaryObjects.Skip(auxiliaryStart),
            build.Diagnostics.Skip(diagnosticsStart),
            detailFactory(result),
            timer,
            out outputFingerprint,
            shouldCancel,
            structuredDiagnostics: build.StructuredDiagnostics.Skip(structuredDiagnosticsStart),
            runtimeOverlays: build.RuntimeOverlays.Skip(runtimeOverlayStart));
    }

    /// <summary>
    /// Replaces each Earthworks summary the zone stage re-measured at formation level with a patched copy.
    /// A copy, because the summary may be the analysis stage's cached object, which has to keep its own
    /// finished-surface figure for the next build.
    /// </summary>
    private static void ApplyFormationEarthworks(TerrainBuildResult build)
    {
        foreach (FormationEarthwork formation in build.FormationEarthworks)
        {
            int index = build.AnalysisResults.FindIndex(summary => summary.AnalysisId == formation.AnalysisId);
            if (index < 0 || TerrainRuntimeCacheCloner.CloneAnalysis(build.AnalysisResults[index]) is not { } patched)
                continue;

            patched.CutVolume = formation.CutVolume;
            patched.FillVolume = formation.FillVolume;
            patched.NetVolume = formation.CutVolume - formation.FillVolume;
            patched.EarthworkIsEstimated = formation.IsEstimated;
            patched.EarthworkMeasuredToFormation = true;
            build.AnalysisResults[index] = patched;
        }
    }

    private static void ExecuteCachedZonesStage(
        TerrainBuildResult build,
        TerrainRuntimeCache runtimeCache,
        string stageKey,
        ulong stageFingerprint,
        Action action,
        Func<string?> detailFactory,
        Func<bool>? shouldCancel)
    {
        const string stageName = "Zones";
        var timer = Stopwatch.StartNew();
        ThrowIfCancellationRequested(shouldCancel);
        if (runtimeCache.StageEntries.TryGetValue(stageKey, out var cachedEntry) &&
            cachedEntry.PreResolutionFingerprint == stageFingerprint)
        {
            RestoreCachedDiagnostics(build, cachedEntry);
            build.ZoneObjects.AddRange(TerrainRuntimeCacheCloner.CloneGeneratedObjects(cachedEntry.ZoneObjects));
            build.TerrainRegions.AddRange(cachedEntry.TerrainRegions.Select(region => region.Duplicate()));
            build.ZoneAnalysisResults.AddRange(TerrainRuntimeCacheCloner.CloneZoneAnalyses(cachedEntry.ZoneAnalysisOutput));
            build.FormationEarthworks.AddRange(cachedEntry.FormationEarthworks);
            timer.Stop();
            build.RecordTiming(stageName, timer.Elapsed, AppendCacheHitDetail(detailFactory()));
            return;
        }

        int diagnosticsStart = build.Diagnostics.Count;
        int structuredDiagnosticsStart = build.StructuredDiagnostics.Count;
        int zoneStart = build.ZoneObjects.Count;
        int terrainRegionStart = build.TerrainRegions.Count;
        int zoneAnalysisStart = build.ZoneAnalysisResults.Count;
        int formationStart = build.FormationEarthworks.Count;
        int zoneOverlayStart = build.RuntimeOverlays.Count;
        action();
        ThrowIfCancellationRequested(shouldCancel);
        timer.Stop();

        runtimeCache.StageEntries[stageKey] = new StageCacheEntry
        {
            StageName = stageName,
            PreResolutionFingerprint = stageFingerprint,
            ResolvedInputFingerprint = stageFingerprint,
            OutputFingerprint = stageFingerprint,
            ZoneObjects = TerrainRuntimeCacheCloner.CloneGeneratedObjects(build.ZoneObjects.Skip(zoneStart)),
            TerrainRegions = build.TerrainRegions.Skip(terrainRegionStart).Select(region => region.Duplicate()).ToList(),
            ZoneAnalysisOutput = TerrainRuntimeCacheCloner.CloneZoneAnalyses(build.ZoneAnalysisResults.Skip(zoneAnalysisStart)),
            FormationEarthworks = build.FormationEarthworks.Skip(formationStart).ToList(),
            Diagnostics = build.Diagnostics.Skip(diagnosticsStart).ToList(),
            StructuredDiagnostics = build.StructuredDiagnostics.Skip(structuredDiagnosticsStart).ToList(),
            RuntimeOverlays = TerrainRuntimeCacheCloner.CloneRuntimeOverlays(build.RuntimeOverlays.Skip(zoneOverlayStart))
        };

        build.RecordTiming(stageName, timer.Elapsed, detailFactory());
    }

    private static void ExecuteCachedMarkersStage(
        TerrainBuildResult build,
        TerrainRuntimeCache runtimeCache,
        string stageKey,
        ulong stageFingerprint,
        Action action,
        Func<string?> detailFactory,
        Func<bool>? shouldCancel)
    {
        const string stageName = "Markers";
        var timer = Stopwatch.StartNew();
        ThrowIfCancellationRequested(shouldCancel);
        if (runtimeCache.StageEntries.TryGetValue(stageKey, out var cachedEntry) &&
            cachedEntry.PreResolutionFingerprint == stageFingerprint)
        {
            RestoreCachedDiagnostics(build, cachedEntry);
            build.MarkerObjects.AddRange(TerrainRuntimeCacheCloner.CloneGeneratedObjects(cachedEntry.MarkerObjects));
            timer.Stop();
            build.RecordTiming(stageName, timer.Elapsed, AppendCacheHitDetail(detailFactory()));
            return;
        }

        int diagnosticsStart = build.Diagnostics.Count;
        int structuredDiagnosticsStart = build.StructuredDiagnostics.Count;
        int markerStart = build.MarkerObjects.Count;
        int markerOverlayStart = build.RuntimeOverlays.Count;
        action();
        ThrowIfCancellationRequested(shouldCancel);
        timer.Stop();

        runtimeCache.StageEntries[stageKey] = new StageCacheEntry
        {
            StageName = stageName,
            PreResolutionFingerprint = stageFingerprint,
            ResolvedInputFingerprint = stageFingerprint,
            OutputFingerprint = stageFingerprint,
            MarkerObjects = TerrainRuntimeCacheCloner.CloneGeneratedObjects(build.MarkerObjects.Skip(markerStart)),
            Diagnostics = build.Diagnostics.Skip(diagnosticsStart).ToList(),
            StructuredDiagnostics = build.StructuredDiagnostics.Skip(structuredDiagnosticsStart).ToList(),
            RuntimeOverlays = TerrainRuntimeCacheCloner.CloneRuntimeOverlays(build.RuntimeOverlays.Skip(markerOverlayStart))
        };

        build.RecordTiming(stageName, timer.Elapsed, detailFactory());
    }

    private static void ExecuteCachedObjectsStage(
        TerrainBuildResult build,
        TerrainRuntimeCache runtimeCache,
        string stageKey,
        ulong stageFingerprint,
        Action action,
        Func<string?> detailFactory,
        Func<bool>? shouldCancel)
    {
        const string stageName = "Objects";
        var timer = Stopwatch.StartNew();
        ThrowIfCancellationRequested(shouldCancel);
        if (runtimeCache.StageEntries.TryGetValue(stageKey, out var cachedEntry) &&
            cachedEntry.PreResolutionFingerprint == stageFingerprint)
        {
            RestoreCachedDiagnostics(build, cachedEntry);
            build.ObjectPlacements.AddRange(TerrainRuntimeCacheCloner.CloneObjectPlacementGroups(cachedEntry.ObjectPlacements));
            timer.Stop();
            build.RecordTiming(stageName, timer.Elapsed, AppendCacheHitDetail(detailFactory()));
            return;
        }

        int diagnosticsStart = build.Diagnostics.Count;
        int structuredDiagnosticsStart = build.StructuredDiagnostics.Count;
        int objectStart = build.ObjectPlacements.Count;
        int objectOverlayStart = build.RuntimeOverlays.Count;
        action();
        ThrowIfCancellationRequested(shouldCancel);
        timer.Stop();

        runtimeCache.StageEntries[stageKey] = new StageCacheEntry
        {
            StageName = stageName,
            PreResolutionFingerprint = stageFingerprint,
            ResolvedInputFingerprint = stageFingerprint,
            OutputFingerprint = stageFingerprint,
            ObjectPlacements = TerrainRuntimeCacheCloner.CloneObjectPlacementGroups(build.ObjectPlacements.Skip(objectStart)),
            Diagnostics = build.Diagnostics.Skip(diagnosticsStart).ToList(),
            StructuredDiagnostics = build.StructuredDiagnostics.Skip(structuredDiagnosticsStart).ToList(),
            RuntimeOverlays = TerrainRuntimeCacheCloner.CloneRuntimeOverlays(build.RuntimeOverlays.Skip(objectOverlayStart))
        };

        build.RecordTiming(stageName, timer.Elapsed, detailFactory());
    }

    private static void ExecuteCachedScatterStage(
        TerrainBuildResult build,
        TerrainRuntimeCache runtimeCache,
        string stageKey,
        ulong stageFingerprint,
        Action action,
        Func<string?> detailFactory,
        Func<bool>? shouldCancel)
    {
        const string stageName = "Scatter";
        var timer = Stopwatch.StartNew();
        ThrowIfCancellationRequested(shouldCancel);
        if (runtimeCache.StageEntries.TryGetValue(stageKey, out var cachedEntry) &&
            cachedEntry.PreResolutionFingerprint == stageFingerprint)
        {
            RestoreCachedDiagnostics(build, cachedEntry);
            build.ScatterObjects.AddRange(TerrainRuntimeCacheCloner.CloneGeneratedObjects(cachedEntry.ScatterObjects));
            build.ScatterSummaries.AddRange(cachedEntry.ScatterSummaries);
            timer.Stop();
            build.RecordTiming(stageName, timer.Elapsed, AppendCacheHitDetail(detailFactory()));
            return;
        }

        int diagnosticsStart = build.Diagnostics.Count;
        int structuredDiagnosticsStart = build.StructuredDiagnostics.Count;
        int scatterStart = build.ScatterObjects.Count;
        int scatterOverlayStart = build.RuntimeOverlays.Count;
        action();
        ThrowIfCancellationRequested(shouldCancel);
        timer.Stop();

        runtimeCache.StageEntries[stageKey] = new StageCacheEntry
        {
            StageName = stageName,
            PreResolutionFingerprint = stageFingerprint,
            ResolvedInputFingerprint = stageFingerprint,
            OutputFingerprint = stageFingerprint,
            ScatterObjects = TerrainRuntimeCacheCloner.CloneGeneratedObjects(build.ScatterObjects.Skip(scatterStart)),
            ScatterSummaries = build.ScatterSummaries.ToList(),
            Diagnostics = build.Diagnostics.Skip(diagnosticsStart).ToList(),
            StructuredDiagnostics = build.StructuredDiagnostics.Skip(structuredDiagnosticsStart).ToList(),
            RuntimeOverlays = TerrainRuntimeCacheCloner.CloneRuntimeOverlays(build.RuntimeOverlays.Skip(scatterOverlayStart))
        };

        build.RecordTiming(stageName, timer.Elapsed, detailFactory());
    }

    internal static RhinoMesh? WarnMissingMesh(TerrainBuildResult build, string modifierLabel)
    {
        build.Diagnostics.Add($"{modifierLabel} requires a terrain mesh generated earlier in the stack.");
        return null;
    }

    internal static TerrainTolerancePolicy.Profile GetToleranceProfile(TerrainBuildSnapshot snapshot, TerrainDefinition terrain)
    {
        return TerrainTolerancePolicy.Create(
            terrain.GlobalTolerance,
            snapshot.ModelAbsoluteTolerance,
            snapshot.ResolvedUnitContext);
    }

    private static void AddToleranceDiagnostics(TerrainBuildResult build, TerrainTolerancePolicy.Profile profile)
    {
        build.Diagnostics.Add(
            $"Terrain detail size: {profile.DetailSize:G4}; input merge tolerance: {profile.InputMergeTolerance:G4}; curve tolerance: {profile.CurveChordTolerance:G4}; Grade Path tolerance: {profile.GradePathTolerance:G4}; Grade Pad tolerance: {profile.GradePadTolerance:G4}.");
    }

    private static string AppendBuildMessage(string? current, string next)
    {
        return string.IsNullOrWhiteSpace(current)
            ? next
            : $"{current} {next}";
    }

    internal static string? AppendCacheHitDetail(string? detail)
    {
        return string.IsNullOrWhiteSpace(detail)
            ? "cache hit"
            : $"{detail}; cache hit";
    }

    internal static ulong ComputeModifierStageFingerprint(
        TerrainBuildSnapshot snapshot,
        TerrainDefinition terrain,
        ModifierDefinition modifier,
        ulong upstreamFingerprint)
    {
        var builder = new FingerprintBuilder();
        builder.Add(upstreamFingerprint);
        builder.Add(modifier.GetType().FullName);
        builder.Add(snapshot.ModelAbsoluteTolerance);
        builder.Add(terrain.GlobalTolerance);
        AddSerializedFingerprint(ref builder, modifier, modifier.GetType());

        int sourceIndex = 0;
        foreach (var sourceSet in modifier.EnumerateSourceSets())
        {
            builder.Add(sourceIndex++);
            builder.Add(ComputeSourceSetFingerprint(snapshot, sourceSet));
        }

        if (modifier is AddGeometryModifierDefinition && GetBoundaryOwner(terrain) is { } boundaryOwner)
            builder.Add(ComputeSourceSetFingerprint(snapshot, boundaryOwner.DataClipBoundaries));

        if (modifier is ProjectToModifierDefinition { TargetTerrainId: { } targetTerrainId })
        {
            builder.Add(targetTerrainId);
            if (snapshot.SectionTerrains.TryGetValue(targetTerrainId, out TerrainSectionReferenceSnapshot? targetTerrain))
                builder.Add(targetTerrain.MeshFingerprint);
        }

        return builder.ToUInt64();
    }

    private static ulong ComputeBoundaryRoleStageFingerprint(
        TerrainBuildSnapshot snapshot,
        TerrainDefinition terrain,
        ulong upstreamFingerprint)
    {
        var builder = new FingerprintBuilder();
        builder.Add("BoundaryRolesV1");
        builder.Add(upstreamFingerprint);
        builder.Add(snapshot.ModelAbsoluteTolerance);
        builder.Add(terrain.GlobalTolerance);
        if (GetBoundaryOwner(terrain) is { } owner)
        {
            builder.Add(ComputeSourceSetFingerprint(snapshot, owner.OuterBoundaries));
            builder.Add(ComputeSourceSetFingerprint(snapshot, owner.HideBoundaries));
            builder.Add(ComputeSourceSetFingerprint(snapshot, owner.ShowBoundaries));
        }
        return builder.ToUInt64();
    }

    private static string DescribeBuildOutputs(TerrainBuildResult build)
    {
        return $"{DescribeMesh(build.PrimaryMesh) ?? "no mesh"}; " +
               $"{build.ZoneObjects.Count:N0} zone outputs, {build.AuxiliaryObjects.Count:N0} auxiliary outputs, " +
               $"{build.MarkerObjects.Count:N0} marker outputs, {CountObjectPlacements(build):N0} object placements, " +
               $"{build.ScatterObjects.Count:N0} scatter outputs";
    }

    private static int CountObjectPlacements(TerrainBuildResult build)
    {
        return build.ObjectPlacements.Sum(group => group.Placements.Count);
    }

    internal static string DescribeModifierMeshResult(string label, RhinoMesh? mesh)
    {
        string meshDetail = DescribeMesh(mesh) ?? "no mesh";
        return string.IsNullOrWhiteSpace(label)
            ? meshDetail
            : $"modifier '{label}', {meshDetail}";
    }

    private static string? DescribeMesh(RhinoMesh? mesh)
    {
        return mesh == null
            ? null
            : $"{mesh.Vertices.Count:N0} verts, {mesh.Faces.Count:N0} faces";
    }

}
