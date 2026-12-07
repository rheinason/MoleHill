using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

internal static class CommandScriptRunner
{
    public static bool RunTransformScript(RhinoDoc doc, IReadOnlyList<Guid> objectIds, Transform transform)
    {
        return RunTransformScript(doc, objectIds, transform, out _, out _);
    }

    public static bool RunTransformScript(
        RhinoDoc doc,
        IReadOnlyList<Guid> objectIds,
        Transform transform,
        out string? error)
    {
        return RunTransformScript(doc, objectIds, transform, out error, out _);
    }

    public static bool RunTransformScript(
        RhinoDoc doc,
        IReadOnlyList<Guid> objectIds,
        Transform transform,
        out string? error,
        out Guid[] transformedIds,
        bool includeLockedLayers = false)
    {
        error = null;
        transformedIds = objectIds.Where(id => id != Guid.Empty).Distinct().ToArray();
        if (objectIds.Count == 0 || !transform.IsValid || transform.IsIdentity)
            return true;

        if (!transform.TryGetInverse(out Transform inverse))
        {
            error = "The requested transform is not invertible.";
            return false;
        }

        var objects = transformedIds
            .Select(id => doc.Objects.FindId(id))
            .OfType<RhinoObject>()
            .ToList();
        if (!includeLockedLayers)
        {
            RhinoObject? lockedLayerObject = objects.FirstOrDefault(obj => IsLayerOrParentLocked(doc, obj.Attributes.LayerIndex));
            if (lockedLayerObject != null)
            {
                string layerName = RhinoDocumentHelpers.GetLayerPath(doc, lockedLayerObject.Attributes.LayerIndex) ?? "(unknown layer)";
                error = $"Cannot transform object {lockedLayerObject.Id} because layer '{layerName}' is locked. Unlock the layer and retry.";
                return false;
            }
        }

        // Moving the whole document (Orient To Origin) must carry objects on locked layers too, or
        // they are left behind in real-world coordinates. Those layers are unlocked for the move only
        // and every one is put back exactly as it was, whatever happens.
        List<int> unlockedLayers = includeLockedLayers
            ? UnlockLayersOf(doc, objects)
            : new List<int>();
        try
        {
            return TransformObjects(doc, objects, transform, inverse, out error, out transformedIds);
        }
        finally
        {
            RelockLayers(doc, unlockedLayers);
        }
    }

    private static bool TransformObjects(
        RhinoDoc doc,
        List<RhinoObject> objects,
        Transform transform,
        Transform inverse,
        out string? error,
        out Guid[] transformedIds)
    {
        error = null;
        transformedIds = objects.Select(obj => obj.Id).ToArray();
        var selectedBefore = doc.Objects.GetSelectedObjects(false, false).Select(obj => obj.Id).ToHashSet();
        var updated = new List<TransformedObject>(objects.Count);
        try
        {
            foreach (RhinoObject obj in objects)
            {
                bool wasLocked = obj.IsLocked;
                if (wasLocked)
                    doc.Objects.Unlock(obj.Id, ignoreLayerMode: true);

                Guid newId = doc.Objects.Transform(obj.Id, transform, deleteOriginal: true);
                if (newId == Guid.Empty)
                {
                    if (wasLocked)
                        doc.Objects.Lock(obj.Id, ignoreLayerMode: true);

                    error = $"Failed to transform object {obj.Id}.";
                    RollBackTransforms(doc, updated, inverse, ref error);
                    transformedIds = updated.Select(item => item.CurrentId).ToArray();
                    return false;
                }

                if (wasLocked)
                    doc.Objects.Lock(newId, ignoreLayerMode: true);

                updated.Add(new TransformedObject(obj.Id, newId, wasLocked));
            }

            transformedIds = updated.Select(item => item.CurrentId).ToArray();
            return true;
        }
        finally
        {
            doc.Objects.UnselectAll();
            var currentByOriginal = updated.ToDictionary(item => item.OriginalId, item => item.CurrentId);
            foreach (Guid selectedId in selectedBefore)
            {
                Guid currentId = currentByOriginal.TryGetValue(selectedId, out Guid replacementId)
                    ? replacementId
                    : selectedId;
                if (doc.Objects.FindId(currentId) != null)
                    doc.Objects.Select(currentId, true, true);
            }
        }
    }

    private static void RollBackTransforms(
        RhinoDoc doc,
        List<TransformedObject> updated,
        Transform inverse,
        ref string? error)
    {
        bool rollbackFailed = false;
        for (int index = updated.Count - 1; index >= 0; index--)
        {
            TransformedObject item = updated[index];
            if (item.WasLocked)
                doc.Objects.Unlock(item.CurrentId, ignoreLayerMode: true);

            Guid restoredId = doc.Objects.Transform(item.CurrentId, inverse, deleteOriginal: true);
            if (restoredId == Guid.Empty)
            {
                rollbackFailed = true;
                if (item.WasLocked)
                    doc.Objects.Lock(item.CurrentId, ignoreLayerMode: true);
                continue;
            }

            if (item.WasLocked)
                doc.Objects.Lock(restoredId, ignoreLayerMode: true);
            updated[index] = item with { CurrentId = restoredId };
        }

        if (rollbackFailed)
            error = $"{error} Automatic rollback was incomplete; use Undo before continuing.";
    }

    /// <summary>
    /// Unlocks every locked layer an object sits on, ancestors included (a locked parent locks its
    /// children whatever their own flag says). Returns the indices unlocked, child before parent.
    /// </summary>
    private static List<int> UnlockLayersOf(RhinoDoc doc, IEnumerable<RhinoObject> objects)
    {
        var unlocked = new List<int>();
        var seen = new HashSet<int>();
        foreach (RhinoObject obj in objects)
        {
            int layerIndex = obj.Attributes.LayerIndex;
            while (layerIndex >= 0 && layerIndex < doc.Layers.Count && seen.Add(layerIndex))
            {
                Layer layer = doc.Layers[layerIndex];
                if (layer.IsLocked && SetLayerLocked(doc, layerIndex, false))
                    unlocked.Add(layerIndex);

                if (layer.ParentLayerId == Guid.Empty)
                    break;
                layerIndex = FindLayerIndex(doc, layer.ParentLayerId);
            }
        }

        return unlocked;
    }

    private static void RelockLayers(RhinoDoc doc, List<int> layerIndices)
    {
        // Reverse order, so each chain's parent is locked again before its children; only layers this
        // move unlocked are touched, and each goes back to locked.
        for (int index = layerIndices.Count - 1; index >= 0; index--)
        {
            int layerIndex = layerIndices[index];
            if (layerIndex < 0 || layerIndex >= doc.Layers.Count)
                continue;
            if (!doc.Layers[layerIndex].IsLocked)
                SetLayerLocked(doc, layerIndex, true);
        }
    }

    /// <summary>
    /// Changes a layer's lock outside the undo record. The unlock and re-lock are one round trip, so the
    /// layer ends where it began; recorded, Rhino's Undo of the move replays the pair and leaves every
    /// touched layer unlocked (found live). Unrecorded, Undo replays only the object moves.
    /// </summary>
    private static bool SetLayerLocked(RhinoDoc doc, int layerIndex, bool locked)
    {
        bool recording = doc.UndoRecordingEnabled;
        doc.UndoRecordingEnabled = false;
        try
        {
            Layer layer = doc.Layers[layerIndex];
            layer.IsLocked = locked;
            return doc.Layers.Modify(layer, layerIndex, quiet: true);
        }
        finally
        {
            doc.UndoRecordingEnabled = recording;
        }
    }

    private static bool IsLayerOrParentLocked(RhinoDoc doc, int layerIndex)
    {
        var visited = new HashSet<Guid>();
        while (layerIndex >= 0 && layerIndex < doc.Layers.Count)
        {
            Layer layer = doc.Layers[layerIndex];
            if (!visited.Add(layer.Id))
                break;
            if (layer.IsLocked)
                return true;
            if (layer.ParentLayerId == Guid.Empty)
                break;

            layerIndex = FindLayerIndex(doc, layer.ParentLayerId);
        }

        return false;
    }

    private static int FindLayerIndex(RhinoDoc doc, Guid layerId)
    {
        for (int index = 0; index < doc.Layers.Count; index++)
        {
            if (doc.Layers[index].Id == layerId)
                return index;
        }

        return -1;
    }

    private readonly record struct TransformedObject(Guid OriginalId, Guid CurrentId, bool WasLocked);
}
