using MoleHill.Core.Analysis;
using MoleHill.Rhino.Model;
using Rhino;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

// Sculpt-session support: the display lock that lets SculptSessionController own the drawn preview
// mesh while a session runs, plus the narrow internal accessors the session needs. The session
// mutates the working mesh in place per dab — a deliberate, gated exception to the swap-only
// DisplayState convention, made safe by re-asserting the working mesh whenever a background build
// (triggered by per-stroke commits) swaps in a fresh state, and by deferring build dispatch while a
// stroke is actively being painted.
internal sealed partial class TerrainController
{
    private Guid? _sculptSessionTerrainId;
    private Mesh? _sculptSessionPreviewMesh;
    private SculptDisplayTiles? _sculptDisplayTiles;
    private SculptColoring _sculptColoring;
    private string _sculptColoringSignature = string.Empty;
    private Func<TerrainDefinition, SculptColoring>? _recolorSculptMesh;
    private bool _sculptStrokeInProgress;
    private SculptZoneFollower? _sculptZoneFollower;
    private SculptLiveContours? _sculptLiveContours;

    internal bool IsSculptSessionActive => _sculptSessionTerrainId.HasValue;

    /// <summary>Takes display authority for a sculpt session: the working mesh replaces the terrain's
    /// preview mesh until <see cref="EndSculptDisplayLock"/>, surviving background build applies.</summary>
    internal void BeginSculptDisplayLock(
        RhinoDoc doc,
        Guid terrainId,
        Mesh workingMesh,
        SculptDisplayTiles? displayTiles = null,
        SculptZoneFollower? zoneFollower = null,
        SculptLiveContours? liveContours = null,
        Func<TerrainDefinition, SculptColoring>? recolor = null)
    {
        // The session continues from the colours and range on screen.
        if (FindTerrain(doc, terrainId) is { } colored &&
            GetRuntimeCache(doc.RuntimeSerialNumber, terrainId).DisplayState is { } shown)
        {
            FinishColoring(doc, colored, shown);
        }

        _sculptSessionTerrainId = terrainId;
        _sculptSessionPreviewMesh = workingMesh;
        _sculptDisplayTiles = displayTiles;
        _sculptZoneFollower = zoneFollower;
        _sculptLiveContours = liveContours;
        _recolorSculptMesh = recolor;
        _sculptColoring = default;
        _sculptColoringSignature = FindTerrain(doc, terrainId) is { } terrain ? SculptColoring.Signature(terrain) : string.Empty;
        _sculptStrokeInProgress = false;
        TerrainPresentationMesh.SetLiveEditedMesh(workingMesh);
        RemovePendingBuild(doc.RuntimeSerialNumber, terrainId, TerrainBuildMode.Preview);
        RemovePendingBuild(doc.RuntimeSerialNumber, terrainId, TerrainBuildMode.Final);

        TerrainDisplayState? displayState = GetRuntimeCache(doc.RuntimeSerialNumber, terrainId).DisplayState;
        if (displayState == null)
            return;

        _sculptColoring = new SculptColoring(displayState.ActiveAnalysisId, displayState.ActiveAnalysisLabel,
            displayState.ActiveAnalysisRange, displayState.ActiveAnalysisDistribution);
        displayState.PreviewTerrainMesh = workingMesh;
        displayState.InvalidatePreviewBounds();
        NotifyRenderMeshesChanged(doc);
    }

    /// <summary>While true, pending builds for the sculpted terrain stay queued (dispatched only
    /// between strokes) so a background apply can't race the in-place vertex edits.</summary>
    internal void SetSculptStrokeInProgress(bool inProgress) => _sculptStrokeInProgress = inProgress;

    internal void EndSculptDisplayLock(RhinoDoc doc, Guid terrainId)
    {
        Mesh? releasedMesh = _sculptSessionTerrainId == terrainId
            ? _sculptSessionPreviewMesh
            : null;

        _sculptSessionTerrainId = null;
        _sculptSessionPreviewMesh = null;
        _sculptDisplayTiles = null;
        _sculptStrokeInProgress = false;
        _sculptZoneFollower = null;
        _sculptLiveContours = null;
        _recolorSculptMesh = null;
        TerrainPresentationMesh.SetLiveEditedMesh(null);

        if (releasedMesh == null)
            return;

        var displayState = GetRuntimeCache(doc.RuntimeSerialNumber, terrainId).DisplayState;
        if (displayState == null || !ReferenceEquals(displayState.PreviewTerrainMesh, releasedMesh))
            return;

        // Keep showing the just-sculpted result — not the stale pre-session mesh — until the
        // caller's imminent rebuild swaps in the canonical Final mesh. A stale swap-back here is
        // what causes the sculpt-end "blink" (unsculpted terrain flashing before the real result
        // reappears). Duplicate rather than keep the session's own mesh reference: the caller
        // disposes its working mesh right after this call returns.
        displayState.PreviewTerrainMesh = releasedMesh.DuplicateMesh();
        displayState.InvalidatePreviewBounds();
        NotifyRenderMeshesChanged(doc);
    }

    /// <summary>The tiles to draw in place of the sculpt session's working mesh, or null for any other mesh.</summary>
    internal IReadOnlyList<Mesh>? ResolveSculptTiles(Mesh mesh) =>
        ReferenceEquals(mesh, _sculptSessionPreviewMesh) ? _sculptDisplayTiles?.Meshes : null;

    /// <summary>The mesh to draw for a generated mesh: a sculpt session's or a drag frame's live copy of a
    /// zone, or itself.</summary>
    internal Mesh ResolveLiveZoneMesh(Mesh mesh)
    {
        if (_sculptZoneFollower != null && _sculptZoneFollower.TryResolve(mesh, out Mesh working))
            return working;

        foreach (TerrainRuntimeCache cache in _runtimeCaches.Values)
        {
            if (cache.DisplayState?.DragFrame is { } frame && frame.ZoneMeshes.TryGetValue(mesh, out Mesh? followed))
                return followed;
        }

        return mesh;
    }

    /// <summary>True for a built contour curve that a sculpt session's live contours are drawing over.</summary>
    internal bool IsReplacedBySculptLiveContours(Guid terrainId, Guid? analysisId) =>
        _sculptSessionTerrainId == terrainId && _sculptLiveContours != null && _sculptLiveContours.Replaces(analysisId);

    internal void DrawSculptLiveContours(global::Rhino.Display.DisplayPipeline display, Guid terrainId)
    {
        if (_sculptSessionTerrainId == terrainId)
            _sculptLiveContours?.Draw(display);
    }

    private bool ShouldDeferBuildForSculpt(Guid terrainId)
    {
        return _sculptStrokeInProgress && _sculptSessionTerrainId == terrainId;
    }

    /// <summary>
    /// While a session runs on this terrain its working mesh stays on screen, already coloured by the session,
    /// so the built mesh is not coloured at all: that pass cost 415-460 ms of UI thread per stroke on 295k faces
    /// and was thrown away. The session recolours its own mesh only when an edit changed what the terrain is
    /// coloured by; between such edits the range stays pinned, so the legend keeps describing the colours
    /// shown. Called for every display state swapped in, early and superseded publications included; without
    /// it the built mesh would cover the one being painted.
    /// </summary>
    private bool TryKeepSculptPreview(RhinoDoc doc, TerrainDefinition terrain, TerrainDisplayState displayState)
    {
        if (_sculptSessionTerrainId != terrain.TerrainId || _sculptSessionPreviewMesh == null)
            return false;

        string signature = SculptColoring.Signature(terrain);
        if (_recolorSculptMesh != null && signature != _sculptColoringSignature)
        {
            _sculptColoring = _recolorSculptMesh(terrain);
            _sculptColoringSignature = signature;
        }

        displayState.PreviewTerrainMesh = _sculptSessionPreviewMesh;
        (displayState.ActiveAnalysisId, displayState.ActiveAnalysisLabel,
            displayState.ActiveAnalysisRange, displayState.ActiveAnalysisDistribution) = _sculptColoring;
        displayState.InvalidatePreviewBounds();
        terrain.LastAnalysisResults = TerrainRuntimeCacheCloner.CloneAnalyses(displayState.AnalysisResults);
        StampActiveAnalysisRange(terrain, displayState);
        RefreshLegends(doc, terrain, displayState);
        return true;
    }

    internal void NotifySculptPreviewChanged(RhinoDoc doc, Guid terrainId)
    {
        TerrainDisplayState? displayState = GetRuntimeCache(doc.RuntimeSerialNumber, terrainId).DisplayState;
        if (displayState == null)
            return;

        displayState.InvalidatePreviewBounds();
        NotifyRenderMeshesChanged(doc);
    }

    internal TerrainDefinition? FindTerrain(RhinoDoc doc, Guid terrainId)
    {
        return GetState(doc).Terrains.FirstOrDefault(item => item.TerrainId == terrainId);
    }

    internal TerrainRuntimeCache GetSculptRuntimeCache(RhinoDoc doc, Guid terrainId)
    {
        return GetRuntimeCache(doc.RuntimeSerialNumber, terrainId);
    }

    /// <summary>Runs a synchronous Final build when the runtime cache has no up-to-date sculpt-stage
    /// output to bind a session to. Returns false when the build failed or was declined.</summary>
    internal bool EnsureFinalBuildForSculpt(RhinoDoc doc, Guid terrainId)
    {
        var state = GetState(doc);
        var terrain = state.Terrains.FirstOrDefault(item => item.TerrainId == terrainId);
        if (terrain == null)
            return false;

        return BuildTerrainSynchronously(doc, state, terrain, TerrainBuildMode.Final);
    }

    /// <summary>Opens a document undo record that restores the whole terrain state.
    /// Caller ends it with <c>doc.EndUndoRecord</c>.</summary>
    internal uint BeginTerrainStateUndoRecord(RhinoDoc doc, string description)
    {
        uint undoRecord = doc.BeginUndoRecord(description);
        if (undoRecord > 0)
            JoinActiveTerrainUndoRecord(doc, description);
        return undoRecord;
    }

    internal void NotifySculptSessionEnded(RhinoDoc doc, Guid terrainId)
    {
        EndSculptDisplayLock(doc, terrainId);
        RebuildTerrain(doc, terrainId);
    }
}
