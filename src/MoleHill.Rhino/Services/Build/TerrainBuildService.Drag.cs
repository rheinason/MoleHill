using MoleHill.Core.Analysis;
using MoleHill.Core.Engine;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using MoleHill.Shared;
using RhinoMesh = Rhino.Geometry.Mesh;

namespace MoleHill.Rhino.Services;

// Drag frames: how a TerrainBuildMode.Drag build gets past a heavy refinement card.
internal sealed partial class TerrainBuildService
{
    private const string BoundaryRolesStageKey = "boundary-roles:current";

    /// <summary>
    /// A refinement card whose result is no larger than this simply runs during a drag: it costs about 2 to 3
    /// ms per thousand faces, so up to here it fits in a frame and the frame stays exact.
    /// </summary>
    internal const int DragRefinementFaceLimit = 15_000;

    /// <summary>
    /// The finished terrain of the last final build, with the change between that build's mesh above this card
    /// (<paramref name="settledIncoming"/>) and the dragged one carried onto it. Everything below the card
    /// comes along, because the finished mesh already has it. Null when the card should run instead: nothing
    /// above it changed, it is small, or there is no finished build to start from.
    /// </summary>
    private static RhinoMesh? TryCarryDragChange(
        TerrainBuildSnapshot snapshot,
        TerrainDefinition terrain,
        TerrainRuntimeCache runtimeCache,
        StageCacheEntry? settledIncoming,
        StageCacheEntry? settledOutput,
        RhinoMesh incoming,
        ulong incomingFingerprint)
    {
        if (settledIncoming?.MeshOutput == null || settledOutput?.MeshOutput == null ||
            settledIncoming.OutputFingerprint == incomingFingerprint ||
            settledOutput.MeshOutput.Faces.Count <= DragRefinementFaceLimit)
        {
            return null;
        }

        RhinoMesh? finished = FindSettledTerrain(snapshot, terrain, runtimeCache);
        if (finished == null)
            return null;

        LiveDragBaselines baselines = runtimeCache.DragBaselines ?? new LiveDragBaselines();
        IndexedTriMesh target = baselines.Of(finished).Mesh;
        SurfaceHeightChange change = SurfaceHeightChange.Between(
            baselines.Of(settledIncoming.MeshOutput),
            RhinoGeometryConversions.ReadStoredMesh(incoming),
            snapshot.ModelAbsoluteTolerance);
        return RhinoGeometryConversions.CopyWithVertices(finished, change.Carry(target.Vertices, target.VertexCount));
    }

    /// <summary>The walls and stairs of cards a drag frame did not run, as the last final build made them.</summary>
    private static void AddSettledCardObjects(
        TerrainBuildResult build, TerrainRuntimeCache runtimeCache, IEnumerable<ModifierDefinition> cards)
    {
        foreach (ModifierDefinition card in cards.Where(card => card.IsEnabled))
        {
            string key = TerrainStageKey.ForMode(TerrainBuildMode.Drag, TerrainStageKey.CreateModifier(card));
            if (runtimeCache.StageEntries.TryGetValue(key, out StageCacheEntry? entry))
                build.AuxiliaryObjects.AddRange(TerrainRuntimeCacheCloner.CloneGeneratedObjects(entry.AuxiliaryObjects));
        }
    }

    /// <summary>The terrain as the last final build finished it: the boundary trim's result, or the last card's.</summary>
    private static RhinoMesh? FindSettledTerrain(
        TerrainBuildSnapshot snapshot, TerrainDefinition terrain, TerrainRuntimeCache runtimeCache)
    {
        RhinoMesh? Output(string key) =>
            runtimeCache.StageEntries.TryGetValue(TerrainStageKey.ForMode(TerrainBuildMode.Drag, key), out StageCacheEntry? entry)
                ? entry.MeshOutput
                : null;

        TriangulateModifierDefinition? owner = GetBoundaryOwner(terrain);
        if (owner != null &&
            (owner.OuterBoundaries.HasReferences || owner.HideBoundaries.HasReferences || owner.ShowBoundaries.HasReferences))
        {
            return Output(BoundaryRolesStageKey);
        }

        ModifierDefinition? last = terrain.Modifiers.LastOrDefault(modifier =>
            modifier.IsEnabled &&
            TerrainTypeRegistry.ForModifierType(modifier.GetType()) is { } descriptor &&
            descriptor.InertReason(modifier, snapshot) == null);
        return last == null ? null : Output(TerrainStageKey.CreateModifier(last));
    }
}
