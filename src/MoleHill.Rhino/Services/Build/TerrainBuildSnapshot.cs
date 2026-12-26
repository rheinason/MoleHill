using MoleHill.Rhino.Model;
using MoleHill.Shared;
using Rhino;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

/// <summary>
/// Everything a background build needs from the document, captured once on the document thread. The build
/// has no document access, so anything document-scoped — resolved sources, layer roles, annotation style,
/// hatch pattern indices, the model units, north — has to be read into here first.
/// </summary>
internal sealed class TerrainBuildSnapshot
{
    public required TerrainDefinition Terrain { get; init; }

    public required double ModelAbsoluteTolerance { get; init; }

    public required UnitSystem ModelUnitSystem { get; init; }

    public ModelUnitContext UnitContext { get; init; }

    /// <summary>
    /// The document's north, as an angle CCW from +X, captured on the document thread. The aspect analysis
    /// reads it; the build has no document access, so it cannot ask <see cref="DocumentNorth"/> itself.
    /// </summary>
    public double NorthAzimuthDegrees { get; init; } = DocumentNorth.DefaultAzimuthDegrees;

    /// <summary>The terrain's annotation style, captured on the document thread. Generated text binds to
    /// its id; marker block instances derive their scale from its effective text height.</summary>
    public AnnotationStyleSnapshot AnnotationStyle { get; init; } =
        new() { StyleName = AnnotationStyleService.DefaultStyleName };

    /// <summary>Hatch pattern indices referenced by this terrain's analyses, resolved on the document
    /// thread. Pattern indices are document-scoped, so the background build cannot look them up.</summary>
    public HatchPatternSnapshot HatchPatterns { get; init; } = new();

    /// <summary>
    /// Where each kind of output lands and how it looks, resolved from the active layer template on
    /// the document thread. Every layer decision in the build reads this — the build has no document
    /// access, so it cannot consult the layer table itself.
    /// </summary>
    public LayerRoleTable LayerRoles { get; init; } = LayerRoleTable.Default;

    /// <summary>
    /// Copies of the document build-ups this terrain's enabled zones use, by id. A zone whose id is missing
    /// here has no build-up (none set, or the library no longer holds it).
    /// </summary>
    public IReadOnlyDictionary<Guid, BuildUpDefinition> BuildUps { get; init; } = new Dictionary<Guid, BuildUpDefinition>();

    /// <summary>The build-up under <paramref name="zone"/>, or null when it has none with any thickness.</summary>
    public BuildUpDefinition? ResolveBuildUp(CollageZoneDefinition zone) =>
        zone.BuildUpId is Guid id && BuildUps.TryGetValue(id, out BuildUpDefinition? buildUp) && buildUp.TotalThickness > 0.0
            ? buildUp
            : null;

    public ModelUnitContext ResolvedUnitContext => UnitContext.IsSupported
        ? UnitContext
        : ModelUnitContext.FromUnitSystem(ModelUnitSystem, ModelAbsoluteTolerance);

    public Dictionary<SourceReferenceSet, List<ResolvedSourceObject>> SourceObjects { get; } =
        new(ReferenceEqualityComparer<SourceReferenceSet>.Instance);

    public Dictionary<SourceReferenceSet, ulong> SourceFingerprints { get; } =
        new(ReferenceEqualityComparer<SourceReferenceSet>.Instance);

    public Dictionary<SourceReferenceSet, SourceResolutionDiagnostics> SourceDiagnostics { get; } =
        new(ReferenceEqualityComparer<SourceReferenceSet>.Instance);

    /// <summary>GeoTIFF samples mapped through each Triangulate card's live textured surface.</summary>
    public Dictionary<Guid, List<Point3d>> DemPoints { get; } = new();

    public Dictionary<Guid, ulong> DemFingerprints { get; } = new();

    public Dictionary<Guid, string> DemDiagnostics { get; } = new();

    /// <summary>Local bounding box of each named block definition referenced by a scatter mix, captured on
    /// the main thread (the background build has no doc access). Used by edge-to-edge spacing to size each
    /// block. Keyed by instance-definition name.</summary>
    public Dictionary<string, BoundingBox> BlockDefinitionBounds { get; } = new(StringComparer.Ordinal);

    /// <summary>How tall each annotation or marker block's label text is drawn inside the block
    /// (<see cref="AnnotationBlockLibrary.MeasureTextHeight"/>), captured on the main thread. Only blocks in
    /// the document that hold text appear. Keyed by instance-definition name, case-insensitively as Rhino
    /// matches block names.</summary>
    public Dictionary<string, double> BlockTextHeights { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<Guid, TerrainSectionReferenceSnapshot> SectionTerrains { get; } = new();

    /// <summary>
    /// Every other terrain this terrain compares against, with that terrain's final-mesh fingerprint at
    /// snapshot time — 0 when it had none, which is exactly the case <see cref="SectionTerrains"/> cannot
    /// record, since it holds only the terrains that had a mesh to copy.
    /// </summary>
    public Dictionary<Guid, ulong> ReferencedTerrainFingerprints { get; } = new();

    /// <summary>
    /// This snapshot with the dragged objects where <paramref name="pose"/> has them, sharing everything else.
    /// Null when the pose moves nothing this terrain can show moved. A pose that leaves the originals behind adds
    /// a moved copy to every set that takes the object's layer, which is where Rhino will put the copy; a set
    /// that names the object alone does not get one.
    /// </summary>
    public TerrainBuildSnapshot? WithMovedSources(LiveDragPose pose)
    {
        var moved = new TerrainBuildSnapshot
        {
            Terrain = Terrain,
            ModelAbsoluteTolerance = ModelAbsoluteTolerance,
            ModelUnitSystem = ModelUnitSystem,
            UnitContext = UnitContext,
            NorthAzimuthDegrees = NorthAzimuthDegrees,
            AnnotationStyle = AnnotationStyle,
            HatchPatterns = HatchPatterns,
            LayerRoles = LayerRoles,
            BuildUps = BuildUps
        };
        bool any = false;
        foreach ((SourceReferenceSet set, List<ResolvedSourceObject> objects) in SourceObjects)
        {
            if (!objects.Any(source => pose.Moves(source.ObjectId)))
            {
                moved.SourceObjects[set] = objects;
                moved.SourceFingerprints[set] = SourceFingerprints[set];
                continue;
            }

            // Copies first: Rhino lists the newest object of a layer first, and where two breaklines cross the
            // order decides whose height counts.
            List<ResolvedSourceObject> posed = pose.LeavesOriginals
                ? objects
                    .Where(source => pose.ObjectIds.Contains(source.ObjectId) &&
                        set.LayerPaths.Contains(source.LayerPath ?? "", StringComparer.OrdinalIgnoreCase))
                    .Select(pose.CopyOf).OfType<ResolvedSourceObject>().Concat(objects).ToList()
                : objects.Select(source => pose.Moves(source.ObjectId) ? pose.Apply(source) ?? source : source).ToList();
            any |= !posed.SequenceEqual(objects);
            moved.SourceObjects[set] = posed;
            moved.SourceFingerprints[set] = TerrainBuildSnapshotBuilder.ComputeSourceSetFingerprint(set, posed);
        }

        if (!any)
            return null;

        Copy(SourceDiagnostics, moved.SourceDiagnostics);
        Copy(DemPoints, moved.DemPoints);
        Copy(DemFingerprints, moved.DemFingerprints);
        Copy(DemDiagnostics, moved.DemDiagnostics);
        Copy(BlockDefinitionBounds, moved.BlockDefinitionBounds);
        Copy(BlockTextHeights, moved.BlockTextHeights);
        Copy(SectionTerrains, moved.SectionTerrains);
        Copy(ReferencedTerrainFingerprints, moved.ReferencedTerrainFingerprints);
        return moved;

        static void Copy<TKey, TValue>(Dictionary<TKey, TValue> from, Dictionary<TKey, TValue> to) where TKey : notnull
        {
            foreach ((TKey key, TValue value) in from)
                to[key] = value;
        }
    }

    /// <summary>The build that owned this snapshot freed the terrains it compared with, so only a build that
    /// needs none can use it again.</summary>
    public bool LostReferenceTerrains { get; private set; }

    public void DisposeSectionTerrainMeshes()
    {
        LostReferenceTerrains |= SectionTerrains.Count > 0;
        foreach (TerrainSectionReferenceSnapshot reference in SectionTerrains.Values)
            reference.Mesh.Dispose();
        SectionTerrains.Clear();
    }
}

internal sealed class TerrainSectionReferenceSnapshot
{
    public required Guid TerrainId { get; init; }

    public required string Name { get; init; }

    public required int ColorArgb { get; init; }

    public required Mesh Mesh { get; init; }

    public required ulong MeshFingerprint { get; init; }
}

internal sealed class SourceResolutionDiagnostics
{
    public int AcceptedObjects { get; set; }
    public int AcceptedNormalOrLayerHiddenObjects { get; set; }
    public int AcceptedObjectHiddenObjects { get; set; }
    public int AcceptedLockedObjects { get; set; }
    public int RejectedDeletedObjects { get; set; }
    public int RejectedStaleLayerObjects { get; set; }
    public int RejectedWrongLayerObjects { get; set; }
    public int RejectedPageSpaceObjects { get; set; }
    public int RejectedInstanceDefinitionObjects { get; set; }
    public int RejectedReferenceObjects { get; set; }
    public int MissingReferences { get; set; }
    public int ResolvedLayers { get; set; }
    public int MissingLayers { get; set; }
    public BoundingBox AcceptedBounds { get; set; } = BoundingBox.Empty;

    public string Describe()
    {
        string bounds = AcceptedBounds.IsValid
            ? $", XY bounds ({AcceptedBounds.Min.X:G8}, {AcceptedBounds.Min.Y:G8})-({AcceptedBounds.Max.X:G8}, {AcceptedBounds.Max.Y:G8})"
            : string.Empty;
        return $"{AcceptedObjects:N0} accepted ({AcceptedLockedObjects:N0} object-locked, {AcceptedObjectHiddenObjects:N0} object-hidden), " +
               $"{RejectedPageSpaceObjects:N0} page-space rejected, " +
               $"{RejectedStaleLayerObjects:N0} stale layer records rejected, " +
               $"{RejectedWrongLayerObjects:N0} remapped-layer records rejected, {ResolvedLayers:N0} layers{bounds}";
    }
}
