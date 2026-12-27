using MoleHill.Core.Engine;
using MoleHill.Rhino.Model;
using Rhino;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

// Colour edits that need no rebuild. The terrain is coloured on a worker while its earlier colours stay on
// screen: on Rhino's thread every step of a dragged ramp stop held Rhino up for 50-170 ms at 128k faces.
internal sealed partial class TerrainController
{
    /// <summary>One terrain's colouring in progress. Later edits wait for it, so a dragged ramp colours as
    /// often as the machine manages and always ends on the newest setting.</summary>
    private sealed class ColoringWork
    {
        public required TerrainDisplayState State { get; init; }

        public required string Key { get; init; }

        public required Task<TerrainColoring> Task { get; init; }
    }

    private readonly Dictionary<(uint Doc, Guid Terrain), ColoringWork> _coloringWork = new();

    /// <summary>Terrains whose card should be redrawn when the colours arrive. Not while a control is being
    /// dragged: redrawing the card destroys it.</summary>
    private readonly HashSet<(uint Doc, Guid Terrain)> _coloringUpdatesCard = new();

    /// <summary>Starts colouring the terrain by its current settings, unless that is already being done.</summary>
    private void RequestColoring(RhinoDoc doc, TerrainDefinition terrain, TerrainDisplayState state)
    {
        var id = (doc.RuntimeSerialNumber, terrain.TerrainId);
        if (_coloringWork.ContainsKey(id) || state.TerrainMesh is not { } terrainMesh)
            return;

        string key = TerrainColoring.KeyOf(terrain, DocumentNorth.AzimuthDegrees(doc), doc.ModelAbsoluteTolerance);
        // The card keeps changing under a dragged control, so the worker gets its own copy; and it may not read
        // the document, so what the card compares with is read here.
        TerrainDefinition card = TerrainColoring.CardOf(terrain);
        Dictionary<Guid, Mesh> references = TerrainColoring.ReadsOtherGeometry(terrain)
            ? FinalMeshesOfOtherTerrains(doc, terrain.TerrainId)
            : new Dictionary<Guid, Mesh>();
        TerrainColoringInputs inputs = TerrainColoringInputs.ReadNow(doc, card, references);
        Mesh? baseMesh = state.BaseTerrainMesh;
        DrainagePreviewCache drainage = state.DrainagePreview;
        ConstraintPolyline[] designLines = state.HardConstraints.ToArray();

        Task<TerrainColoring> task = Task.Run(() =>
        {
            TerrainColoring coloring = TerrainAnalysisPreviewBuilder.Color(card, terrainMesh, baseMesh, drainage, inputs);
            TerrainColoring.ReadyForDrawing(coloring.PreviewMesh ?? terrainMesh, designLines, inputs.Tolerance);
            return coloring;
        });
        _coloringWork[id] = new ColoringWork { State = state, Key = key, Task = task };

        // Listed as workers, so a build that replaces these meshes meanwhile waits before disposing them.
        foreach (Guid terrainId in references.Keys.Append(terrain.TerrainId))
            GetRebuildState(doc.RuntimeSerialNumber, terrainId).RetiredWorkers.Add(task);

        _ = task.ContinueWith(
            finished => RhinoApp.InvokeOnUiThread((Action)(() => ShowFinishedColoring(id, finished))),
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
    }

    private Dictionary<Guid, Mesh> FinalMeshesOfOtherTerrains(RhinoDoc doc, Guid terrainId)
    {
        var meshes = new Dictionary<Guid, Mesh>();
        foreach (TerrainDefinition other in GetState(doc).Terrains)
        {
            if (other.TerrainId != terrainId && GetFinalTerrainMesh(doc, other.TerrainId) is { } mesh)
                meshes[other.TerrainId] = mesh;
        }

        return meshes;
    }

    private void ShowFinishedColoring((uint Doc, Guid Terrain) id, Task<TerrainColoring> finished)
    {
        // Overtaken by FinishColoring, which has shown newer colours already.
        if (!_coloringWork.TryGetValue(id, out ColoringWork? work) || work.Task != finished)
            return;

        _coloringWork.Remove(id);
        if (!_initialized || RhinoDoc.FromRuntimeSerialNumber(id.Doc) is not { } doc ||
            FindTerrain(doc, id.Terrain) is not { } terrain ||
            GetRuntimeCache(id.Doc, id.Terrain).DisplayState is not { } state)
        {
            _coloringUpdatesCard.Remove(id);
            return;
        }

        string key = TerrainColoring.KeyOf(terrain, DocumentNorth.AzimuthDegrees(doc), doc.ModelAbsoluteTolerance);
        if (finished.IsFaulted)
        {
            RhinoApp.WriteLine($"[MoleHill] {terrain.Name}: the analysis colours could not be made: {finished.Exception!.GetBaseException().Message}");
            // The same settings would fail again; an edit made since may not.
            if (work.Key == key)
            {
                _coloringUpdatesCard.Remove(id);
                doc.Views.Redraw();
                return;
            }
        }

        // A build or a sculpt session has put another surface on screen, which brings its own colours or has
        // been asked for them.
        bool sameSurface = ReferenceEquals(work.State, state) && !state.IsPreview && !state.OutputsAreStale &&
                           _sculptSessionTerrainId != id.Terrain;
        if (sameSurface && !finished.IsFaulted)
        {
            TerrainColoring coloring = finished.Result;
            // While a stop is dragged each finished step is shown, though the next is already due. Colours of a
            // card that no longer colours the terrain are not.
            if (work.Key == key || coloring.AnalysisId == TerrainAnalysisPreviewBuilder.FindColoringAnalysis(terrain)?.Id)
                ShowColoring(doc, terrain, state, coloring);
        }

        if (work.Key == key && sameSurface)
        {
            if (_coloringUpdatesCard.Remove(id))
                RaiseStateChanged();
            return;
        }

        UpdateRuntimePreview(doc, terrain, GetRuntimeCache(id.Doc, id.Terrain));
        if (!_coloringWork.ContainsKey(id))
            doc.Views.Redraw();
    }

    /// <summary>Puts finished colours on screen, with the legend and the card's range that describe them.</summary>
    private void ShowColoring(RhinoDoc doc, TerrainDefinition terrain, TerrainDisplayState state, TerrainColoring coloring)
    {
        state.ShowColoring(coloring);
        DescribeColoring(doc, terrain, state);
        InvalidateTerrainRenderMeshes(doc, terrain.TerrainId);
        doc.Views.Redraw();
    }

    private static void DescribeColoring(RhinoDoc doc, TerrainDefinition terrain, TerrainDisplayState state)
    {
        terrain.LastAnalysisResults = TerrainRuntimeCacheCloner.CloneAnalyses(state.AnalysisResults);
        StampActiveAnalysisRange(terrain, state);
        RefreshLegends(doc, terrain, state);
    }

    /// <summary>
    /// Waits for the colours of the current settings. For what reads the coloured mesh at once: a bake must
    /// not write the colours of the setting before.
    /// </summary>
    private void FinishColoring(RhinoDoc doc, TerrainDefinition terrain, TerrainDisplayState state)
    {
        var id = (doc.RuntimeSerialNumber, terrain.TerrainId);
        if (!_coloringWork.Remove(id, out ColoringWork? work))
            return;

        // It uses the same drainage slot, so it ends before the terrain is coloured here.
        Task.WaitAny(work.Task);
        if (state.TerrainMesh is not { } terrainMesh || state.IsPreview || state.OutputsAreStale)
            return;

        string key = TerrainColoring.KeyOf(terrain, DocumentNorth.AzimuthDegrees(doc), doc.ModelAbsoluteTolerance);
        TerrainColoring coloring = work.Task.IsCompletedSuccessfully && work.Key == key && ReferenceEquals(work.State, state)
            ? work.Task.Result
            : TerrainAnalysisPreviewBuilder.Color(terrain, terrainMesh, state.BaseTerrainMesh, state.DrainagePreview,
                TerrainColoringInputs.FromDocument(doc, other => GetFinalTerrainMesh(doc, other)));
        ShowColoring(doc, terrain, state, coloring);
        if (_coloringUpdatesCard.Remove(id))
            RaiseStateChanged();
    }
}
