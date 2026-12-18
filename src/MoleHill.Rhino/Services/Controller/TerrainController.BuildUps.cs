using MoleHill.Rhino.Model;
using Rhino;

namespace MoleHill.Rhino.Services;

// The document's build-up library: shared by every terrain, edited through one path with undo, and
// rebuilding only the terrains whose zones use what changed.
internal sealed partial class TerrainController
{
    /// <summary>The document's build-up library. Callers must not mutate it; use <see cref="MutateBuildUps"/>.</summary>
    public IReadOnlyList<BuildUpDefinition> GetBuildUps(RhinoDoc doc) => GetState(doc).BuildUps;

    /// <summary>True when the stored library could not be read, so edits are refused.</summary>
    public bool IsBuildUpLibraryUnreadable(RhinoDoc doc) => GetState(doc).BuildUpsLoadFailed;

    /// <summary>
    /// Edits the library as one undo step, saves it, and rebuilds every live terrain with a zone that uses
    /// a build-up whose content changed (or that was added or removed).
    /// </summary>
    public void MutateBuildUps(
        RhinoDoc doc,
        Action<List<BuildUpDefinition>> mutator,
        bool deferDocumentSave = false,
        string undoDescription = "Edit MoleHill Build-ups")
    {
        DocumentState state = GetState(doc);
        if (state.BuildUpsLoadFailed)
        {
            RhinoApp.WriteLine("[MoleHill] Not editing build-ups: this document's library could not be read.");
            return;
        }

        TerrainUndoTransaction? undoTransaction = null;
        if (deferDocumentSave)
            EnsurePendingTerrainEdit(doc, undoDescription);
        else if (!_pendingTerrainEdits.ContainsKey(doc.RuntimeSerialNumber))
            undoTransaction = BeginTerrainUndoTransaction(doc, undoDescription);

        try
        {
            Dictionary<Guid, string> before = DescribeBuildUps(state.BuildUps);
            mutator(state.BuildUps);
            Dictionary<Guid, string> after = DescribeBuildUps(state.BuildUps);

            var changed = new HashSet<Guid>(before.Keys.Concat(after.Keys)
                .Where(id => !before.TryGetValue(id, out string? old) ||
                             !after.TryGetValue(id, out string? now) ||
                             !string.Equals(old, now, StringComparison.Ordinal)));

            if (deferDocumentSave)
                QueuePendingDocumentSave(doc.RuntimeSerialNumber, LiveEditSaveDebounceMs);
            else
                Save(doc, state, raiseStateChanged: true);

            if (changed.Count == 0)
                return;

            foreach (TerrainDefinition terrain in state.Terrains.Where(terrain => UsesAnyBuildUp(terrain, changed)))
            {
                if (terrain.LiveUpdateEnabled)
                    ScheduleRebuild(doc, terrain.TerrainId, notify: true);
                else
                    MarkUnbuiltEdits(doc, terrain.TerrainId);
            }
        }
        finally
        {
            undoTransaction?.Dispose();
            if (!deferDocumentSave &&
                _pendingTerrainEdits.TryGetValue(doc.RuntimeSerialNumber, out PendingTerrainEdit? pending) &&
                pending.Depth == 0)
            {
                CommitPendingTerrainEdit(doc);
            }
        }
    }

    internal static bool UsesAnyBuildUp(TerrainDefinition terrain, IReadOnlySet<Guid> buildUpIds) =>
        terrain.Zones.Any(zone => zone.BuildUpId is Guid id && buildUpIds.Contains(id));

    private static Dictionary<Guid, string> DescribeBuildUps(IEnumerable<BuildUpDefinition> buildUps)
    {
        var description = new Dictionary<Guid, string>();
        foreach (BuildUpDefinition buildUp in buildUps)
            description[buildUp.Id] = BuildUpLibrarySerializer.Serialize(new[] { buildUp });
        return description;
    }
}
