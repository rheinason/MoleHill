using System.Text.Json;
using MoleHill.Core.IO;
using MoleHill.Rhino.Model;
using MoleHill.Shared;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Render;

namespace MoleHill.Rhino.Services;

internal static class TerrainBuildSnapshotBuilder
{
    /// <summary>Every hatch pattern name the terrain's analyses reference, so the document-thread capture
    /// can resolve them all in one pass.</summary>
    /// <summary>
    /// Resolves the role table and, once per document, creates the layers it declares.
    ///
    /// Layer creation has to happen here because this is the document thread — the build itself has
    /// no document access. Creating them up front is also what lets preview read real layer colours
    /// instead of the template's, so nothing shifts appearance the first time it is baked.
    /// </summary>
    private static LayerRoleTable EnsureRoleLayers(RhinoDoc doc, TerrainDefinition terrain)
    {
        LayerRoleService.EnsureTemplateLayers(doc, terrain);
        return LayerRoleService.GetTable(doc, terrain);
    }

    /// <summary>Copies of the library entries the terrain's enabled zones reference, so the build sees the
    /// library as it was when the build started.</summary>
    internal static Dictionary<Guid, BuildUpDefinition> CaptureUsedBuildUps(
        TerrainDefinition terrain,
        IReadOnlyList<BuildUpDefinition> library)
    {
        var used = new Dictionary<Guid, BuildUpDefinition>();
        foreach (CollageZoneDefinition zone in terrain.Zones.Where(zone => zone.IsEnabled))
        {
            if (zone.BuildUpId is not Guid id || used.ContainsKey(id))
                continue;

            BuildUpDefinition? buildUp = library.FirstOrDefault(item => item.Id == id);
            if (buildUp != null)
                used[id] = BuildUpLibrarySerializer.Clone(buildUp);
        }

        return used;
    }

    private static IEnumerable<string?> EnumerateHatchPatternNames(
        TerrainDefinition terrain,
        LayerRoleTable roles,
        IReadOnlyDictionary<Guid, BuildUpDefinition> buildUps)
    {
        // Section bands draw each build-up layer in its own pattern.
        foreach (BuildUpDefinition buildUp in buildUps.Values)
        {
            foreach (BuildUpLayer layer in buildUp.Layers)
                yield return HatchPatternService.ResolvePatternName(layer.SectionHatchPatternName, HatchPatternService.SolidPatternName);
        }

        // Pattern indices are document-scoped, so every pattern the build might ask for has to be
        // resolved here. The template's are the ones that matter now; the per-analysis names remain
        // for documents whose template predates them.
        foreach (var role in new[] { LayerRole.SectionsCutFillCut, LayerRole.SectionsCutFillFill })
        {
            yield return HatchPatternService.ResolvePatternName(
                roles.Appearance(role).HatchPatternName, HatchPatternService.DefaultCutPatternName);
        }

        foreach (CollageZoneDefinition zone in terrain.Zones)
        {
            if (zone.DrawHatch && terrain.ShowZoneHatches)
                yield return HatchPatternService.ResolvePatternName(zone.HatchPatternName, HatchPatternService.SolidPatternName);
        }

        foreach (AnnotationDefinition annotation in terrain.Annotations)
        {
            if (annotation is not TerrainSectionAnnotationDefinitionBase section)
                continue;

            yield return HatchPatternService.ResolvePatternName(
                section.CutHatchPatternName, HatchPatternService.DefaultCutPatternName);
            yield return HatchPatternService.ResolvePatternName(
                section.FillHatchPatternName, HatchPatternService.DefaultFillPatternName);
        }
    }

    public static TerrainBuildSnapshot Create(
        RhinoDoc doc,
        TerrainDefinition terrain,
        IEnumerable<TerrainSectionReferenceSnapshot>? sectionTerrains = null,
        IReadOnlyList<BuildUpDefinition>? buildUps = null,
        SourceObjectCache? cache = null)
    {
        if (!ModelUnitGuard.TryGet(doc, out ModelUnitContext unitContext))
            throw new InvalidOperationException(ModelUnitGuard.RequiredMessage);

        // Object-carried history also sees API transforms and cancelled/undone commands.
        // Reconcile before cloning, so a missing BeforeTransformObjects event cannot double-place.
        foreach (var definition in terrain.Objects.Where(item => item is not ScatterObjectDefinition))
            foreach (var state in definition.PlacementStates)
                if (doc.Objects.FindId(state.ObjectId)?.Geometry is { } geometry &&
                    ObjectPlacementReference.Find(geometry) is { } reference)
                    state.SetLastAppliedTransform(reference.LastPlacement);
        TerrainDefinition terrainClone = CloneTerrain(terrain);

        // Resolved first: the annotation style and the hatch patterns both come from it, and every
        // layer decision in the build reads it.
        LayerRoleTable layerRoles = EnsureRoleLayers(doc, terrainClone);
        Dictionary<Guid, BuildUpDefinition> usedBuildUps = CaptureUsedBuildUps(
            terrainClone,
            buildUps ?? new TerrainDocumentStore().LoadBuildUps(doc, out _) ?? new List<BuildUpDefinition>());

        var snapshot = new TerrainBuildSnapshot
        {
            Terrain = terrainClone,
            ModelAbsoluteTolerance = doc.ModelAbsoluteTolerance,
            ModelUnitSystem = doc.ModelUnitSystem,
            UnitContext = unitContext,
            NorthAzimuthDegrees = DocumentNorth.AzimuthDegrees(doc),
            AnnotationStyle = AnnotationStyleService.Capture(
                doc,
                layerRoles.Appearance(LayerRole.Annotation).AnnotationStyleName
                    ?? terrainClone.LegacyAnnotationStyleName),
            LayerRoles = layerRoles,
            HatchPatterns = HatchPatternService.Capture(doc, EnumerateHatchPatternNames(terrainClone, layerRoles, usedBuildUps)),
            BuildUps = usedBuildUps
        };

        // Only the ground's own sources: a planted object or block carries state its serial number says nothing about.
        HashSet<SourceReferenceSet> groundSets = terrainClone.Modifiers
            .SelectMany(modifier => modifier.EnumerateSourceSets())
            .ToHashSet(ReferenceEqualityComparer<SourceReferenceSet>.Instance);
        var layerPaths = new Dictionary<int, string?>();
        foreach (var sourceSet in terrainClone.EnumerateSourceSets().Distinct(ReferenceEqualityComparer<SourceReferenceSet>.Instance))
        {
            SourceObjectCache? reusable = groundSets.Contains(sourceSet) ? cache : null;
            List<ResolvedSourceObject> resolvedObjects = RhinoSourceResolver.ResolveObjects(doc, sourceSet, out SourceResolutionDiagnostics diagnostics, reusable)
                .Select(obj => CreateResolvedSourceObject(doc, obj, reusable, layerPaths))
                .Where(entry => entry != null)
                .Cast<ResolvedSourceObject>()
                .ToList();

            snapshot.SourceObjects[sourceSet] = resolvedObjects;
            snapshot.SourceFingerprints[sourceSet] = ComputeSourceSetFingerprint(sourceSet, resolvedObjects);
            snapshot.SourceDiagnostics[sourceSet] = diagnostics;
        }

        cache?.Complete();
        PopulateDemSamples(doc, terrainClone, snapshot);

        PopulateBlockDefinitionBounds(doc, terrainClone, snapshot);
        PopulateBlockTextHeights(doc, terrainClone, snapshot);

        if (sectionTerrains != null)
        {
            foreach (TerrainSectionReferenceSnapshot reference in sectionTerrains)
                snapshot.SectionTerrains[reference.TerrainId] = reference;
        }

        return snapshot;
    }

    private static void PopulateDemSamples(RhinoDoc doc, TerrainDefinition terrain, TerrainBuildSnapshot snapshot)
    {
        foreach (TriangulateModifierDefinition triangulate in terrain.Modifiers.OfType<TriangulateModifierDefinition>())
        {
            if (!snapshot.SourceObjects.TryGetValue(triangulate.DemSurface, out List<ResolvedSourceObject>? surfaces) ||
                surfaces.Count == 0)
                continue;

            var points = new List<Point3d>();
            var errors = new List<string>();
            foreach (ResolvedSourceObject source in surfaces)
            {
                RhinoObject? obj = doc.Objects.FindId(source.ObjectId);
                string? texturePath = obj == null ? null : GetBitmapTexturePath(doc, obj);
                if (string.IsNullOrWhiteSpace(texturePath))
                {
                    errors.Add("A DEM surface has no bitmap texture.");
                    continue;
                }
                if (!GeoTiffElevationReader.TryReadSamples(texturePath, 20_000, out GeoTiffElevationSamples? raster, out string? readError) ||
                    raster == null)
                {
                    errors.Add(readError ?? $"Could not read DEM texture '{Path.GetFileName(texturePath)}'.");
                    continue;
                }

                double elevationScale = ResolveDemElevationScale(texturePath, triangulate, snapshot.ResolvedUnitContext);
                if (!DemSurfaceSampler.TrySample(source.Geometry, raster, elevationScale, out List<Point3d> sampled, out string? sampleError))
                {
                    errors.Add(sampleError ?? "Could not map the DEM texture through its surface.");
                    continue;
                }
                points.AddRange(sampled);
            }

            if (points.Count > 0)
            {
                snapshot.DemPoints[triangulate.Id] = points;
                var cloud = new PointCloud(points);
                snapshot.DemFingerprints[triangulate.Id] = cloud.DataCRC(0u);
            }
            if (errors.Count > 0)
                snapshot.DemDiagnostics[triangulate.Id] = string.Join(" ", errors.Distinct(StringComparer.Ordinal));
        }
    }

    private static double ResolveDemElevationScale(
        string texturePath,
        TriangulateModifierDefinition triangulate,
        ModelUnitContext documentUnits)
    {
        if (triangulate.DemElevationScale > 0.0 && double.IsFinite(triangulate.DemElevationScale))
            return triangulate.DemElevationScale;

        return GeoTiffMetadataReader.TryRead(texturePath, out _, out _, out GeoTiffLinearUnit? sourceUnits) && sourceUnits.HasValue
            ? sourceUnits.Value.MetersPerUnit / documentUnits.MetersPerModelUnit
            : 1.0;
    }

    internal static string? GetBitmapTexturePath(RhinoDoc doc, RhinoObject obj)
    {
        RenderMaterial? renderMaterial = obj.GetRenderMaterial(frontMaterial: true);
        Material? material = renderMaterial?.ToMaterial(RenderTexture.TextureGeneration.Allow);
        Texture? texture = material?.GetBitmapTexture();
        string? path = texture?.FileName;
        if (string.IsNullOrWhiteSpace(path))
            return null;
        if (Path.IsPathRooted(path))
            return path;

        string? documentDirectory = string.IsNullOrWhiteSpace(doc.Path) ? null : Path.GetDirectoryName(doc.Path);
        return string.IsNullOrWhiteSpace(documentDirectory) ? path : Path.Combine(documentDirectory, path);
    }

    // Capture local bounds of every named block referenced by a scatter mix. The background build picks
    // blocks by name and can't reach the doc, so edge-to-edge spacing reads sizes from here.
    private static void PopulateBlockDefinitionBounds(RhinoDoc doc, TerrainDefinition terrain, TerrainBuildSnapshot snapshot)
    {
        foreach (var scatter in terrain.Objects.OfType<ScatterObjectDefinition>())
        {
            foreach (var entry in scatter.Blocks)
            {
                string? name = entry.BlockDefinitionName;
                if (string.IsNullOrWhiteSpace(name) || snapshot.BlockDefinitionBounds.ContainsKey(name!))
                    continue;

                InstanceDefinition? definition = doc.InstanceDefinitions.Find(name!);
                if (definition != null && TryGetInstanceDefinitionBoundingBox(definition, out BoundingBox bbox))
                    snapshot.BlockDefinitionBounds[name!] = bbox;
            }
        }
    }

    // Label text height inside every block an annotation or marker can place — the cards' own blocks and
    // the built-ins — so the background build can size each block to the style. See
    // AnnotationStyleSnapshot.GetBlockScale.
    private static void PopulateBlockTextHeights(RhinoDoc doc, TerrainDefinition terrain, TerrainBuildSnapshot snapshot)
    {
        IEnumerable<string?> names = terrain.Annotations
            .OfType<BlockAttributeAnnotationDefinition>()
            .Select(annotation => annotation.BlockDefinitionName)
            .Concat(terrain.Markers.Select(marker => marker.BlockDefinitionName))
            .Concat(new[]
            {
                MarkerBlockTemplate.AnnotationElevation,
                MarkerBlockTemplate.AnnotationSlope,
                MarkerBlockTemplate.Elevation,
                MarkerBlockTemplate.Slope
            }.Select(GeneratedBlockCatalog.GetDefaultDefinitionName));

        foreach (string? name in names)
        {
            if (string.IsNullOrWhiteSpace(name) || snapshot.BlockTextHeights.ContainsKey(name!))
                continue;

            if (AnnotationBlockLibrary.MeasureTextHeight(doc, doc.InstanceDefinitions.Find(name!)) is { } height)
                snapshot.BlockTextHeights[name!] = height;
        }
    }

    private static TerrainDefinition CloneTerrain(TerrainDefinition terrain)
    {
        string json = JsonSerializer.Serialize(terrain, TerrainSerializer.SharedOptions);
        TerrainDefinition? clone = JsonSerializer.Deserialize<TerrainDefinition>(json, TerrainSerializer.SharedOptions);
        if (clone == null)
            throw new InvalidOperationException("Could not clone terrain definition for background rebuild.");

        clone.EnsureBaseModifier();
        return clone;
    }

    internal static ResolvedSourceObject? CreateResolvedSourceObject(
        RhinoDoc doc, RhinoObject obj, SourceObjectCache? cache = null, Dictionary<int, string?>? layerPaths = null)
    {
        // Rhino makes a new string each time a layer is asked for its path, and a survey is one layer.
        string? LayerPathOf(int layerIndex)
        {
            if (layerPaths == null)
                return RhinoDocumentHelpers.GetLayerPath(doc, layerIndex);
            if (!layerPaths.TryGetValue(layerIndex, out string? path))
                layerPaths[layerIndex] = path = RhinoDocumentHelpers.GetLayerPath(doc, layerIndex);
            return path;
        }

        if (cache?.Find(obj) is { } entry)
        {
            ResolvedSourceObject known = entry.Source;
            string? layerPath = LayerPathOf(entry.LayerIndex);
            GeometryBase? current = known.Geometry is Point ? known.Geometry : obj.Geometry?.Duplicate();
            if (current == null)
                return null;

            if (!ReferenceEquals(current, known.Geometry) || layerPath != known.LayerPath)
                known = known.Again(current, layerPath);
            cache.KeepKnown(obj, entry, known);
            return known;
        }

        var geometry = obj.Geometry?.Duplicate();
        if (geometry == null)
            return null;

        Transform sourceTransform = Transform.Identity;
        bool hasSourceTransform = false;
        string? instanceDefinitionName = null;
        BoundingBox localBoundingBox = geometry.GetBoundingBox(true);
        if (obj is global::Rhino.DocObjects.InstanceObject instanceObject)
        {
            sourceTransform = instanceObject.InstanceXform;
            hasSourceTransform = true;
            instanceDefinitionName = instanceObject.InstanceDefinition?.Name;
            if (TryGetInstanceDefinitionBoundingBox(instanceObject.InstanceDefinition, out BoundingBox instanceDefinitionBoundingBox))
                localBoundingBox = instanceDefinitionBoundingBox;
        }

        BoundingBox worldBoundingBox;
        if (!RhinoObject.GetTightBoundingBox(new[] { obj }, out worldBoundingBox))
        {
            worldBoundingBox = hasSourceTransform
                ? geometry.GetBoundingBox(sourceTransform)
                : geometry.GetBoundingBox(true);
        }

        var resolved = new ResolvedSourceObject
        {
            ObjectId = obj.Id,
            LayerPath = LayerPathOf(obj.Attributes.LayerIndex),
            InstanceDefinitionName = instanceDefinitionName,
            Geometry = geometry,
            LocalBoundingBox = localBoundingBox,
            WorldBoundingBox = worldBoundingBox,
            SourceTransform = sourceTransform,
            HasSourceTransform = hasSourceTransform,
            GeometryDataCrc = geometry.DataCRC(0u)
        };
        cache?.Keep(obj, resolved);
        return resolved;
    }

    private static bool TryGetInstanceDefinitionBoundingBox(InstanceDefinition? definition, out BoundingBox bbox)
    {
        bbox = BoundingBox.Empty;
        if (definition == null)
            return false;

        bool found = false;
        foreach (RhinoObject obj in definition.GetObjects())
        {
            if (!TryGetDefinitionObjectBoundingBox(obj, out BoundingBox objectBoundingBox))
                continue;

            if (!found)
            {
                bbox = objectBoundingBox;
                found = true;
            }
            else
            {
                bbox.Union(objectBoundingBox);
            }
        }

        return found && bbox.IsValid;
    }

    private static bool TryGetDefinitionObjectBoundingBox(RhinoObject obj, out BoundingBox bbox)
    {
        bbox = BoundingBox.Empty;
        if (obj == null || obj.IsDeleted)
            return false;

        if (obj is InstanceObject instanceObject)
        {
            if (!TryGetInstanceDefinitionBoundingBox(instanceObject.InstanceDefinition, out BoundingBox nestedBoundingBox))
                return false;

            bbox = TransformBoundingBox(nestedBoundingBox, instanceObject.InstanceXform);
            return bbox.IsValid;
        }

        GeometryBase? geometry = obj.Geometry;
        if (geometry == null)
            return false;

        bbox = geometry.GetBoundingBox(true);
        return bbox.IsValid;
    }

    private static BoundingBox TransformBoundingBox(BoundingBox bbox, Transform transform)
    {
        if (!bbox.IsValid)
            return BoundingBox.Empty;

        Point3d[] corners = bbox.GetCorners();
        for (int index = 0; index < corners.Length; index++)
            corners[index].Transform(transform);

        return new BoundingBox(corners);
    }

    internal static ulong ComputeSourceSetFingerprint(SourceReferenceSet sourceSet, IReadOnlyList<ResolvedSourceObject> objects)
    {
        var builder = new FingerprintBuilder();

        foreach (Guid objectId in sourceSet.ObjectIds.OrderBy(id => id))
            builder.Add(objectId);

        foreach (string layerPath in sourceSet.LayerPaths.OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
            builder.Add(layerPath);

        builder.Add(objects.Count);

        // A sum, so the order Rhino lists the objects in does not matter and unchanged ones are not hashed again.
        ulong sum = 0;
        foreach (ResolvedSourceObject obj in objects)
            sum = unchecked(sum + obj.Fingerprint);
        builder.Add(sum);

        return builder.ToUInt64();
    }
}
