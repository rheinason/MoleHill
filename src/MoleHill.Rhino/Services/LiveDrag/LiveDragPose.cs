using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

/// <summary>One control point being dragged.</summary>
internal readonly record struct DraggedGrip(Guid OwnerId, int Index);

/// <summary>
/// Where the objects under the cursor are right now, read from Rhino's own drag: one transform for whole
/// objects (Move, gumball, Rotate, Scale), or one location per control point. The document still holds the
/// objects where they started, so a frame applies the pose to its own copies.
/// </summary>
internal sealed class LiveDragPose
{
    public required IReadOnlySet<Guid> ObjectIds { get; init; }

    public required Transform Transform { get; init; }

    public required IReadOnlyList<DraggedGrip> Grips { get; init; }

    /// <summary>Current location of each of <see cref="Grips"/>.</summary>
    public required Point3d[] GripLocations { get; init; }

    /// <summary>The command makes copies: the originals stay and what moves will be a new object.</summary>
    public bool LeavesOriginals { get; init; }

    public bool SamePlaceAs(LiveDragPose? other) =>
        other != null && LeavesOriginals == other.LeavesOriginals && Transform.Equals(other.Transform) && GripLocations.AsSpan().SequenceEqual(other.GripLocations);

    public bool Moves(Guid objectId) => ObjectIds.Contains(objectId) || Grips.Any(grip => grip.OwnerId == objectId);

    /// <summary>The source as it stands in this pose, or null when it cannot be shown there.</summary>
    public ResolvedSourceObject? Apply(ResolvedSourceObject source)
    {
        if (!ObjectIds.Contains(source.ObjectId))
            return ApplyGrips(source.Geometry, source.ObjectId) is { } reshaped ? source.At(reshaped, Transform.Identity) : null;

        GeometryBase? moved = source.Geometry.Duplicate();
        return moved != null && moved.Transform(Transform) ? source.At(moved, Transform) : null;
    }

    /// <summary>The copy the command would leave at this pose, under an id of its own.</summary>
    public ResolvedSourceObject? CopyOf(ResolvedSourceObject source)
    {
        GeometryBase? moved = source.Geometry.Duplicate();
        if (moved == null || !moved.Transform(Transform))
            return null;

        byte[] id = source.ObjectId.ToByteArray();
        for (int i = 0; i < id.Length; i++)
            id[i] ^= 0xA5;
        return source.At(moved, Transform, new Guid(id));
    }

    private Curve? ApplyGrips(GeometryBase geometry, Guid objectId)
    {
        if (geometry is not Curve curve || EditableCurve(curve) is not { } editable)
            return null;

        var locations = new Dictionary<int, Point3d>();
        for (int g = 0; g < Grips.Count; g++)
        {
            if (Grips[g].OwnerId == objectId)
                locations[Grips[g].Index] = GripLocations[g];
        }

        return locations.Count > 0 && ControlPointSlopeEdit.TryReplaceLocations(editable, locations, out Curve? moved, out _)
            ? moved
            : null;
    }

    /// <summary>The curve whose control points are the grips Rhino shows: itself, or its NURBS form when it is
    /// an arc or a joined curve, which is also what Rhino turns those into once a point has moved.</summary>
    private static Curve? EditableCurve(Curve curve) =>
        ControlPointSlopeEdit.GetLocations(curve) != null ? curve : curve.ToNurbsCurve();

    /// <summary>
    /// True when <paramref name="gripLocation"/> is control point <paramref name="index"/> of the curve. False
    /// for an edit point or a grip of anything but a curve: those cannot be followed, so their owner waits for
    /// the release.
    /// </summary>
    public static bool IsControlPoint(GeometryBase? geometry, int index, Point3d gripLocation, double tolerance) =>
        geometry is Curve curve && EditableCurve(curve) is { } editable &&
        ControlPointSlopeEdit.GetLocations(editable) is { } locations &&
        index >= 0 && index < locations.Length && locations[index].DistanceTo(gripLocation) <= tolerance;
}
