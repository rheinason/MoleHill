using MoleHill.Rhino.Model;
using Rhino;

namespace MoleHill.Rhino.Services;

// Per-document terrain state: loading it, saving it through TerrainDocumentStore, and recovering
// from terrain data that could not be read.
internal sealed partial class TerrainController
{
    /// <summary>
    /// True when this document's stored terrain JSON could not be read. The panel should surface a
    /// "Reset terrain data" action while this is set, since <see cref="GetTerrains"/> will otherwise
    /// silently look like "no terrains" and any save is refused (see <see cref="ResetTerrainDataAfterFailedLoad"/>).
    /// </summary>
    public bool IsTerrainDataUnreadable(RhinoDoc doc) => GetState(doc).LoadFailed;

    /// <summary>The terrain JSON for a full document save (see <see cref="TerrainDocumentStore.PreparePayload"/>).</summary>
    internal string PrepareDocumentPayload(RhinoDoc doc)
    {
        DocumentState state = GetState(doc);
        return _documentStore.PreparePayload(doc, state.Terrains, state.LoadFailed);
    }

    /// <summary>
    /// False, with a message, while the document's terrain data is unreadable. A terrain added then could
    /// never be saved, so commands check this before they create or import anything.
    /// </summary>
    internal bool EnsureTerrainDataWritable(RhinoDoc doc)
    {
        if (!GetState(doc).LoadFailed)
            return true;

        RhinoApp.WriteLine("[MoleHill] This document's terrain data could not be read, so no terrain can be added. " +
            "If a newer MoleHill saved it, update MoleHill. The stored data is kept as it is.");
        return false;
    }

    public void ReloadDocumentState(RhinoDoc doc)
    {
        ClearDocumentState(doc.RuntimeSerialNumber);
        NotifyRenderMeshesChanged(doc);
        doc.Views.Redraw();
        RaiseStateChanged();
    }

    private DocumentState GetState(RhinoDoc doc)
    {
        if (_states.TryGetValue(doc.RuntimeSerialNumber, out var state))
            return state;

        List<TerrainDefinition>? terrains = _documentStore.Load(doc, out string? failureMessage);
        List<BuildUpDefinition>? buildUps = _documentStore.LoadBuildUps(doc, out string? buildUpFailure);
        state = new DocumentState
        {
            Terrains = terrains ?? new List<TerrainDefinition>(),
            LoadFailed = terrains == null,
            BuildUps = buildUps ?? new List<BuildUpDefinition>(),
            BuildUpsLoadFailed = buildUps == null
        };
        if (buildUps == null)
        {
            RhinoApp.WriteLine(
                $"[MoleHill] Could not read this document's build-up library: {buildUpFailure}. " +
                "Zones that use build-ups build without them, and the library is left untouched.");
        }
        if (terrains == null)
        {
            RhinoApp.WriteLine(
                $"[MoleHill] Could not read terrain data in this document: {failureMessage}. " +
                "Terrain state is read-only until resolved (use \"Reset terrain data\" in the terrain picker to discard it).");
        }
        state.SelectedTerrainId = state.Terrains.FirstOrDefault()?.TerrainId;
        _states[doc.RuntimeSerialNumber] = state;
        return state;
    }

    private void Save(RhinoDoc doc, DocumentState state, bool raiseStateChanged = true)
    {
        if (state.LoadFailed)
        {
            RhinoApp.WriteLine("[MoleHill] Not saving terrain data: the stored data could not be read " +
                "and would be overwritten with an empty list. Use \"Reset terrain data\" in the terrain picker to discard it.");
            return;
        }

        RemovePendingDocumentSave(doc.RuntimeSerialNumber);
        // Writing the document strings raises DocumentPropertiesChanged, which would echo back as a full
        // panel refresh (twice: the backup entry and the terrain entry). The caller already decides that.
        using (new EventSuppression(this))
        {
            _documentStore.Save(doc, state.Terrains);
            if (!state.BuildUpsLoadFailed)
                _documentStore.SaveBuildUps(doc, state.BuildUps);
        }
        if (raiseStateChanged)
            RaiseStateChanged();
    }

    /// <summary>
    /// Explicit user action to discard unreadable terrain JSON (from the terrain picker's
    /// "Reset terrain data" item) so the document can be saved to again. Not reachable from any
    /// automatic path.
    /// </summary>
    public void ResetTerrainDataAfterFailedLoad(RhinoDoc doc)
    {
        var state = GetState(doc);
        if (!state.LoadFailed)
            return;

        state.LoadFailed = false;
        Save(doc, state);
    }

    private void ClearDocumentState(uint docSerial)
    {
        ForgetWarmUp();
        _states.Remove(docSerial);
        _pendingTerrainEdits.Remove(docSerial);
        _terrainUndoRecords.RemoveWhere(item => item.docSerial == docSerial);
        _placementUndoChains.Remove(docSerial);
        _pendingUndoCascades.Remove(docSerial);
        _pendingSourceReferencePrunes.Remove(docSerial);
        _pendingObjectReplacements.Remove(docSerial);
        foreach (var key in _blockTextHeights.Keys.Where(key => key.docSerial == docSerial).ToList())
            _blockTextHeights.Remove(key);
        _unbuiltEdits.RemoveWhere(item => item.DocSerial == docSerial);
        foreach (var key in _rebuildWhenReady.Keys.Where(key => key.DocSerial == docSerial).ToList())
            _rebuildWhenReady.Remove(key);
        ClearRuntimeCaches(docSerial);
        ClearRebuildStates(docSerial);
        RemovePendingDocumentSave(docSerial);
    }

    private sealed class DocumentState
    {
        public List<TerrainDefinition> Terrains { get; set; } = new();
        public Guid? SelectedTerrainId { get; set; }

        /// <summary>
        /// Set when the stored terrain JSON could not be read (truncated, or an unrecognized
        /// `$type`). While set, <see cref="Save"/> refuses to persist so the unreadable original is
        /// never overwritten with an empty list. Cleared only by an explicit user reset.
        /// </summary>
        public bool LoadFailed { get; set; }

        /// <summary>The document's build-up library, shared by every terrain (<see cref="BuildUpDefinition"/>).</summary>
        public List<BuildUpDefinition> BuildUps { get; set; } = new();

        /// <summary>Set when the stored library could not be read; it is then never saved over.</summary>
        public bool BuildUpsLoadFailed { get; set; }
    }
}
