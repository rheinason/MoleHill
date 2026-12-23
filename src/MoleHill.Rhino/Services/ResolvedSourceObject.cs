using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

internal sealed class ResolvedSourceObject
{
    public Guid ObjectId { get; init; }

    public string? LayerPath { get; init; }

    /// <summary>Block definition name when this object is a block instance; null otherwise.</summary>
    public string? InstanceDefinitionName { get; init; }

    public required GeometryBase Geometry { get; init; }

    public BoundingBox LocalBoundingBox { get; init; }

    public BoundingBox WorldBoundingBox { get; init; }

    public Transform SourceTransform { get; init; } = Transform.Identity;

    public bool HasSourceTransform { get; init; }

    public uint GeometryDataCrc { get; init; }

    public ObjectPlacementReference? PlacementReference { get; init; }

    private ulong? _placementFingerprint;

    public ulong PlacementFingerprint => _placementFingerprint ??= ObjectPlacementGeometry.ReferenceFingerprint(Geometry);

    /// <summary>The same unchanged object read again: a fresh copy of its geometry, everything measured kept.</summary>
    public ResolvedSourceObject Again(GeometryBase geometry, string? layerPath) => new()
    {
        ObjectId = ObjectId,
        LayerPath = layerPath,
        InstanceDefinitionName = InstanceDefinitionName,
        Geometry = geometry,
        LocalBoundingBox = LocalBoundingBox,
        WorldBoundingBox = WorldBoundingBox,
        SourceTransform = SourceTransform,
        HasSourceTransform = HasSourceTransform,
        GeometryDataCrc = GeometryDataCrc,
        PlacementReference = PlacementReference
    };

    /// <summary>This source with other geometry, as while it is dragged. <paramref name="moved"/> is the
    /// transform that took it there; a block instance needs it on top of its own.</summary>
    public ResolvedSourceObject At(GeometryBase geometry, Transform moved, Guid? objectId = null)
    {
        Transform sourceTransform = HasSourceTransform ? moved * SourceTransform : SourceTransform;
        BoundingBox localBounds = HasSourceTransform ? LocalBoundingBox : geometry.GetBoundingBox(true);
        BoundingBox worldBounds = localBounds;
        if (HasSourceTransform)
            worldBounds.Transform(sourceTransform);
        return new ResolvedSourceObject
        {
            ObjectId = objectId ?? ObjectId,
            LayerPath = LayerPath,
            InstanceDefinitionName = InstanceDefinitionName,
            Geometry = geometry,
            LocalBoundingBox = localBounds,
            WorldBoundingBox = worldBounds,
            SourceTransform = sourceTransform,
            HasSourceTransform = HasSourceTransform,
            GeometryDataCrc = geometry.DataCRC(0u),
            PlacementReference = PlacementReference
        };
    }
}
