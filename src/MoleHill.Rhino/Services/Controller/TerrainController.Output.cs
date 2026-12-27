using MoleHill.Rhino.Model;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Rhino.Runtime;

namespace MoleHill.Rhino.Services;

// Output sync + bake: generated/baked object creation, attributes, block definitions, layers, owned-object lifecycle.
internal sealed partial class TerrainController
{
    private const string EmptyBlockAttributeValue = "\u200B";

    /// <summary>
    /// Binds generated text to the terrain's annotation style so size, font, and mask come from a style the
    /// user edits in Rhino rather than from values baked into the geometry. Falls back to the document's
    /// current style only when no style was captured. The entity is duplicated before stamping because
    /// generated geometry is shared with the display conduit.
    ///
    /// <para>Assigning a dimension style <em>resets the entity's justification to the style's</em>: alignment
    /// is a style field, and an entity only keeps its own by overriding it, which assigning the style clears.
    /// So the alignment the producer chose is read off before the stamp and set back after — otherwise every
    /// generated label bakes top-left however it previewed, which silently misplaces anything whose position
    /// depends on its alignment (a right-aligned figure in a report column, a centred section label).</para>
    /// </summary>
    private static Guid AddTextEntity(
        RhinoDoc doc,
        TextEntity textEntity,
        ObjectAttributes attributes,
        TerrainDefinition terrain)
    {
        if (textEntity.Duplicate() is not TextEntity toBake)
            toBake = textEntity;

        TextHorizontalAlignment horizontalAlignment = toBake.TextHorizontalAlignment;
        TextVerticalAlignment verticalAlignment = toBake.TextVerticalAlignment;

        int styleIndex = AnnotationStyleService.EnsureStyle(
            doc,
            LayerRoleService.GetTable(doc, terrain).Appearance(LayerRole.Annotation).AnnotationStyleName
                ?? terrain.LegacyAnnotationStyleName);
        if (styleIndex >= 0 && styleIndex < doc.DimStyles.Count)
        {
            toBake.DimensionStyleId = doc.DimStyles[styleIndex].Id;
        }
        else if (toBake.DimensionStyleId == Guid.Empty)
        {
            int currentStyleIndex = doc.DimStyles.CurrentIndex;
            if (currentStyleIndex >= 0 && currentStyleIndex < doc.DimStyles.Count)
                toBake.DimensionStyleId = doc.DimStyles[currentStyleIndex].Id;
        }

        toBake.TextHorizontalAlignment = horizontalAlignment;
        toBake.TextVerticalAlignment = verticalAlignment;

        return doc.Objects.AddText(toBake, attributes);
    }

    private static int EnsureBlockDefinition(RhinoDoc doc, string definitionName, MarkerBlockTemplate template)
    {
        var existingDefinition = doc.InstanceDefinitions.Find(definitionName);
        if (existingDefinition != null)
        {
            if (ShouldRefreshManagedBlockDefinition(definitionName, template))
            {
                var refreshedGeometry = GeneratedBlockCatalog.CreateBlockGeometry(template);
                var refreshedAttributes = refreshedGeometry.Select(_ => CreateBlockDefinitionAttributes()).ToList();
                doc.InstanceDefinitions.ModifyGeometry(existingDefinition.Index, refreshedGeometry, refreshedAttributes);
            }

            return existingDefinition.Index;
        }

        var geometry = GeneratedBlockCatalog.CreateBlockGeometry(template);
        if (geometry.Count == 0)
            return -1;

        var attributes = geometry.Select(_ => CreateBlockDefinitionAttributes()).ToList();
        return doc.InstanceDefinitions.Add(definitionName, string.Empty, Point3d.Origin, geometry, attributes);
    }

    private static bool ShouldRefreshManagedBlockDefinition(string definitionName, MarkerBlockTemplate template)
    {
        return string.Equals(
            definitionName,
            GeneratedBlockCatalog.GetDefaultDefinitionName(template),
            StringComparison.Ordinal);
    }

    private static ObjectAttributes CreateBlockDefinitionAttributes() =>
        AnnotationBlockLibrary.CreateMemberAttributes();

    private ObjectAttributes CreateAttributes(
        RhinoDoc doc,
        TerrainDefinition terrain,
        GeneratedRhinoObject generated,
        bool trackOwnership,
        bool materialFromLayer = false)
    {
        var attributes = new ObjectAttributes
        {
            Name = $"{terrain.Name} :: {generated.Name}"
        };

        if (trackOwnership)
        {
            attributes.SetUserString(OutputOwnerKey, terrain.TerrainId.ToString());
            if (!string.IsNullOrWhiteSpace(generated.MaterialName))
                attributes.SetUserString(OutputBaseMaterialNameKey, generated.MaterialName!);
            else
                attributes.DeleteUserString(OutputBaseMaterialNameKey);

            if (generated.Kind != GeneratedObjectKind.Default)
                attributes.SetUserString(OutputKindKey, generated.Kind.ToString());
            else
                attributes.DeleteUserString(OutputKindKey);

            if (generated.AnalysisId.HasValue)
                attributes.SetUserString(OutputAnalysisIdKey, generated.AnalysisId.Value.ToString());
            else
                attributes.DeleteUserString(OutputAnalysisIdKey);
        }
        else
        {
            attributes.DeleteUserString(OutputOwnerKey);
            attributes.DeleteUserString(OutputBaseMaterialNameKey);
            attributes.DeleteUserString(OutputKindKey);
            attributes.DeleteUserString(OutputAnalysisIdKey);

            // Baked output keeps the material it previewed with (a zone's Material row). Found live: the bake
            // dropped it, because only owned output ran through ApplyOutputRenderAttributes. A material the
            // document no longer has is left to the layer rather than replaced by a blank one.
            // A zone layer that carries the zone's material (PlanZoneLayerMaterials) leaves it to the layer.
            if (!materialFromLayer && !string.IsNullOrWhiteSpace(generated.MaterialName))
            {
                int materialIndex = FindMaterialIndex(doc, generated.MaterialName!);
                if (materialIndex >= 0)
                {
                    attributes.MaterialSource = ObjectMaterialSource.MaterialFromObject;
                    attributes.MaterialIndex = materialIndex;
                }
            }
        }

        // Layer-sourced output stays ByLayer so print colour and print width come from the layer table
        // rather than being frozen onto each generated object.
        bool useLayerAppearance = generated.AppearanceSource == GeneratedAppearanceSource.Layer;
        if (generated.ColorArgb.HasValue && !useLayerAppearance)
        {
            attributes.ColorSource = ObjectColorSource.ColorFromObject;
            attributes.ObjectColor = GetOpaqueColor(System.Drawing.Color.FromArgb(generated.ColorArgb.Value));
            if (!trackOwnership)
                ApplyBakedColorTransparency(doc, generated.ColorArgb.Value, attributes);
        }

        // Unconditional: a generated object must never inherit Rhino's current layer. Every producer
        // names a role, and every role resolves to a path, so a blank one here means something
        // constructed an object without going through the role table.
        string layerPath = !string.IsNullOrWhiteSpace(generated.LayerPath)
            ? generated.LayerPath!
            : LayerRoleService.GetTable(doc, terrain).Path(generated.Role);
        attributes.LayerIndex = EnsureLayer(
            doc, layerPath, generated.SourceLayerPath, terrain, LayerRoleService.GetTable(doc, terrain).LayerSeed(generated));

        if (generated.PlotWeight.HasValue && !useLayerAppearance)
        {
            attributes.PlotWeightSource = ObjectPlotWeightSource.PlotWeightFromObject;
            attributes.PlotWeight = generated.PlotWeight.Value;
        }

        if (generated.SectionFill is { } fill)
            ApplySectionFill(doc, attributes, fill);

        if (generated.DisplayOrder != 0)
            attributes.DisplayOrder = generated.DisplayOrder;

        ApplyOutputWireAttributes(terrain, attributes);
        if (trackOwnership)
            ApplyOutputRenderAttributes(doc, terrain, attributes);
        return attributes;
    }

    /// <summary>On the object, not its layer, so baking again always shows the build-up as it is now, while the
    /// layer stays the user's to style.</summary>
    private static void ApplySectionFill(RhinoDoc doc, ObjectAttributes attributes, GeneratedSectionFill fill)
    {
        int pattern = HatchPatternService.EnsurePattern(doc, fill.HatchPatternName);
        if (pattern < 0)
            pattern = HatchPatternService.EnsurePattern(doc, HatchPatternService.SolidPatternName);

        using var style = new SectionStyle
        {
            SectionFillRule = ObjectSectionFillRule.SolidObjects,
            HatchIndex = pattern,
            HatchScale = fill.HatchScale,
            HatchPatternColor = GetOpaqueColor(System.Drawing.Color.FromArgb(fill.ColorArgb)),
            BoundaryVisible = true,
            BoundaryColor = System.Drawing.Color.Black
        };
        attributes.SetCustomSectionStyle(style);
        attributes.SectionAttributesSource = ObjectSectionAttributesSource.FromObject;
    }

    private static void ApplyInstanceUserStrings(ObjectAttributes attributes, IReadOnlyDictionary<string, string>? userStrings)
    {
        if (userStrings == null)
            return;

        foreach (var pair in userStrings)
        {
            if (string.IsNullOrWhiteSpace(pair.Key))
                continue;

            SetUserStringPreservingEmpty(attributes, pair.Key, pair.Value ?? string.Empty);
        }
    }

    private static void ApplyBlockAttributeValues(
        ObjectAttributes attributes,
        InstanceDefinition definition,
        IReadOnlyDictionary<string, string>? userStrings)
    {
        foreach (var pair in BlockAttributePayload.BuildValues(userStrings, GetBlockAttributeFieldDefinitions(definition)))
            SetBlockAttributeUserString(attributes, pair.Key, pair.Value);
    }

    private bool EnsureBlockInstanceAttributeKeys(
        RhinoDoc doc,
        Guid objectId,
        InstanceDefinition definition,
        IReadOnlyDictionary<string, string>? userStrings)
    {
        var fields = GetBlockAttributeFieldDefinitions(definition);
        var values = BlockAttributePayload.BuildValues(userStrings, fields);
        if (values.Count == 0)
            return true;

        if (doc.Objects.FindId(objectId) is not InstanceObject instanceObject)
            return true;

        var currentStrings = instanceObject.Attributes.GetUserStrings();
        if (BlockAttributePayload.FindMissingFieldKeys(currentStrings, fields).Count == 0)
            return true;

        var attributes = instanceObject.Attributes.Duplicate();
        bool changed = false;
        foreach (var pair in values)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) || attributes.GetUserString(pair.Key) != null)
                continue;

            changed |= SetBlockAttributeUserString(attributes, pair.Key, pair.Value);
        }

        if (!changed)
            return BlockAttributePayload.FindMissingFieldKeys(instanceObject.Attributes.GetUserStrings(), fields).Count == 0;

        instanceObject.Attributes = attributes;
        instanceObject.CommitChanges();
        currentStrings = instanceObject.Attributes.GetUserStrings();
        if (BlockAttributePayload.FindMissingFieldKeys(currentStrings, fields).Count == 0)
            return true;

        bool objectChanged = false;
        foreach (var pair in values)
        {
            if (string.IsNullOrWhiteSpace(pair.Key) || instanceObject.Attributes.GetUserString(pair.Key) != null)
                continue;

            objectChanged |= SetBlockAttributeUserString(instanceObject, pair.Key, pair.Value);
        }

        if (objectChanged)
            instanceObject.CommitChanges();

        return BlockAttributePayload.FindMissingFieldKeys(instanceObject.Attributes.GetUserStrings(), fields).Count == 0;
    }

    private static IReadOnlyList<BlockAttributeFieldDefinition> GetBlockAttributeFieldDefinitions(InstanceDefinition definition)
    {
        return TextFields.GetInstanceAttributeFields(definition)
            .Select(field => new BlockAttributeFieldDefinition(field.Key, field.Prompt, field.DefaultValue))
            .ToArray();
    }

    private void EmulateAddMissingBlockAttributeKeys(RhinoDoc doc, IEnumerable<Guid> objectIds)
    {
        var targets = objectIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();
        if (targets.Count == 0)
            return;

        if (RhinoDoc.ActiveDoc?.RuntimeSerialNumber != doc.RuntimeSerialNumber)
        {
            RhinoApp.WriteLine("MoleHill: skipped AddMissingBlockAttributeKeys emulation because the document is not active.");
            return;
        }

        var previousSelection = doc.Objects
            .GetSelectedObjects(false, false)
            .Select(item => item.Id)
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();

        using var _ = new EventSuppression(this);
        try
        {
            doc.Objects.UnselectAll();
            foreach (Guid objectId in targets)
                doc.Objects.Select(objectId, true, true);

            bool ran = RhinoApp.RunScript(AddMissingBlockAttributeKeysCommand, false);
            if ((!ran || HasMissingBlockAttributeKeys(doc, targets)) &&
                RhinoApp.RunScript(AddMissingBlockAttributeKeysAllInstancesCommand, false))
            {
                // Rhino only exposes this repair via command execution.
            }
        }
        finally
        {
            doc.Objects.UnselectAll();
            foreach (Guid objectId in previousSelection)
                doc.Objects.Select(objectId, true, true);
        }
    }

    private static bool SetUserStringPreservingEmpty(CommonObject target, string key, string value)
    {
        if (string.IsNullOrWhiteSpace(key))
            return false;

        if (TryInvokeInternalSetUserString(target, key, value))
            return true;

        return target switch
        {
            ObjectAttributes attributes => attributes.SetUserString(key, value),
            GeometryBase geometry => geometry.SetUserString(key, value),
            InstanceDefinition definition => definition.SetUserString(key, value),
            _ => false
        };
    }

    private static bool SetBlockAttributeUserString(CommonObject target, string key, string value)
    {
        string storedValue = string.IsNullOrEmpty(value) ? EmptyBlockAttributeValue : value;
        return SetUserStringPreservingEmpty(target, key, storedValue);
    }

    private static bool TryInvokeInternalSetUserString(CommonObject target, string key, string value)
    {
        if (InternalSetUserStringMethod == null)
            return false;

        try
        {
            object? result = InternalSetUserStringMethod.Invoke(target, new object?[] { key, value });
            return result is not bool success || success;
        }
        catch
        {
            return false;
        }
    }

    private static bool HasMissingBlockAttributeKeys(RhinoDoc doc, IEnumerable<Guid> objectIds)
    {
        foreach (Guid objectId in objectIds)
        {
            if (doc.Objects.FindId(objectId) is not InstanceObject instanceObject)
                continue;

            var definition = instanceObject.InstanceDefinition;
            if (definition == null)
                continue;

            if (BlockAttributePayload.FindMissingFieldKeys(
                    instanceObject.Attributes.GetUserStrings(),
                    GetBlockAttributeFieldDefinitions(definition)).Count > 0)
            {
                return true;
            }
        }

        return false;
    }

    private void QueuePendingBlockAttributeKeyRepair(RhinoDoc doc, IEnumerable<Guid> objectIds)
    {
        var targets = objectIds
            .Where(id => id != Guid.Empty)
            .Distinct()
            .ToList();
        if (targets.Count == 0)
            return;

        if (!_pendingBlockAttributeKeyRepairs.TryGetValue(doc.RuntimeSerialNumber, out var pendingIds))
        {
            pendingIds = new HashSet<Guid>();
            _pendingBlockAttributeKeyRepairs[doc.RuntimeSerialNumber] = pendingIds;
        }

        foreach (Guid objectId in targets)
            pendingIds.Add(objectId);
    }

    private Guid AddBakedObject(
        RhinoDoc doc,
        TerrainDefinition terrain,
        GeneratedRhinoObject generated,
        ICollection<Guid>? blockAttributeRefreshIds = null,
        bool materialFromLayer = false)
    {
        var attributes = CreateAttributes(doc, terrain, generated, trackOwnership: false, materialFromLayer);
        ApplyInstanceUserStrings(attributes, generated.InstanceUserStrings);

        if (!string.IsNullOrWhiteSpace(generated.InstanceDefinitionName))
        {
            int definitionIndex = EnsureBlockDefinition(doc, generated.InstanceDefinitionName!, generated.MarkerBlockTemplate);
            if (definitionIndex >= 0)
            {
                var definition = doc.InstanceDefinitions[definitionIndex];
                if (definition != null)
                {
                    ApplyBlockAttributeValues(attributes, definition, generated.InstanceUserStrings);
                    Guid id = doc.Objects.AddInstanceObject(definitionIndex, generated.InstanceTransform, attributes);
                    if (id != Guid.Empty && !EnsureBlockInstanceAttributeKeys(doc, id, definition, generated.InstanceUserStrings))
                        blockAttributeRefreshIds?.Add(id);

                    return id;
                }
            }
        }

        return generated.Geometry switch
        {
            Mesh mesh => doc.Objects.AddMesh(mesh, attributes),
            Brep brep => doc.Objects.AddBrep(PrepareBrepForBake(doc, brep), attributes),
            Curve curve => doc.Objects.AddCurve(curve, attributes),
            Hatch hatch => doc.Objects.AddHatch(hatch, attributes),
            TextDot textDot => doc.Objects.AddTextDot(textDot, attributes),
            TextEntity textEntity => AddTextEntity(doc, textEntity, attributes, terrain),
            _ => Guid.Empty
        };
    }

    /// <summary>
    /// Gives a baked terrain mesh its surface image as an ordinary Rhino material. One material per
    /// texture, so an earlier bake kept alongside keeps the image it was baked with.
    /// </summary>
    private static void ApplySurfaceImageMaterial(RhinoDoc doc, TerrainDefinition terrain, Guid id, SurfaceImageTexture texture)
    {
        RhinoObject? obj = doc.Objects.FindId(id);
        if (obj == null)
            return;

        double transparency = TerrainDisplayColors.ResolveTransparency(terrain, terrain.TerrainColorArgb);
        string textureName = Path.GetFileNameWithoutExtension(texture.TexturePath);
        string opacity = transparency > 0.0 ? $" {Math.Round((1.0 - transparency) * 100.0):0}%" : string.Empty;
        string name = $"MoleHill {terrain.Name} Surface Image {textureName[..Math.Min(8, textureName.Length)]}{opacity}";
        string texturePath = SurfaceImageService.PlaceForBake(doc, texture, terrain.Name, out string? folder);
        if (folder == null && string.IsNullOrEmpty(doc.Path))
            RhinoApp.WriteLine("MoleHill: save the document, then bake again, to keep the surface image in a folder beside it. Until then the baked terrain references the image cache, which is local to this computer.");

        Material material = SurfaceImageService.CreateMaterial(texturePath, transparency, name);
        int index = doc.Materials.Find(name, ignoreDeletedMaterials: true);
        if (index < 0)
            index = doc.Materials.Add(material);
        else if (!string.Equals(doc.Materials[index].GetBitmapTexture()?.FileName, texturePath, StringComparison.OrdinalIgnoreCase))
            doc.Materials.Modify(material, index, quiet: true); // baked before the document was saved
        if (index < 0)
            return;

        ObjectAttributes attributes = obj.Attributes.Duplicate();
        attributes.MaterialSource = ObjectMaterialSource.MaterialFromObject;
        attributes.MaterialIndex = index;
        doc.Objects.ModifyAttributes(obj, attributes, quiet: true);
        // A real Rhino planar mapping over the texture's extent, so the baked mesh is mapped like any
        // other Rhino object: it shows in Properties > Texture Mapping and survives editing the mesh.
        MoleHill.Core.Imagery.SurfaceImageLayout layout = texture.Layout;
        global::Rhino.Render.TextureMapping mapping = global::Rhino.Render.TextureMapping.CreatePlaneMapping(
            new Plane(new Point3d(layout.MinX, layout.MinY, 0.0), Vector3d.ZAxis),
            new Interval(0.0, layout.PixelSize * layout.PixelWidth),
            new Interval(0.0, layout.PixelSize * layout.PixelHeight),
            new Interval(0.0, 1.0));
        doc.Objects.ModifyTextureMapping(id, SurfaceImageMappingChannel, mapping);
    }

    /// <summary>The mapping channel a Rhino material's bitmap texture reads by default.</summary>
    private const int SurfaceImageMappingChannel = 1;

    private static Brep PrepareBrepForBake(RhinoDoc doc, Brep brep)
    {
        Brep baked = brep.DuplicateBrep();
        baked.MergeCoplanarFaces(doc.ModelAbsoluteTolerance, doc.ModelAngleToleranceRadians);
        return baked;
    }

    private static void ApplyBakedColorTransparency(RhinoDoc doc, int colorArgb, ObjectAttributes attributes)
    {
        var color = System.Drawing.Color.FromArgb(colorArgb);
        double transparency = 1.0 - (color.A / 255.0);
        if (transparency <= 0.0)
            return;

        var material = new Material
        {
            DiffuseColor = GetOpaqueColor(color),
            Transparency = transparency,
            Name = $"__MoleHillBakedColor__{colorArgb:X8}"
        };

        int materialIndex = doc.Materials.Find(material.Name, true);
        if (materialIndex >= 0)
            doc.Materials.Modify(material, materialIndex, quiet: true);
        else
            materialIndex = doc.Materials.Add(material);

        if (materialIndex >= 0)
        {
            attributes.MaterialSource = ObjectMaterialSource.MaterialFromObject;
            attributes.MaterialIndex = materialIndex;
        }
    }

    /// <summary>
    /// Puts each zone's material on its layer where that is safe (see <see cref="ZoneMaterialBakePlan"/>),
    /// so a baked zone renders by layer and one change in the Layers panel restyles it. Returns the layers
    /// that now carry the material; meshes baked onto them leave theirs to the layer. Objects in
    /// <paramref name="replacedIds"/> are about to be deleted, so they do not hold a layer to its material.
    /// </summary>
    private IReadOnlyDictionary<string, (string Material, bool Assign)> PlanZoneLayerMaterials(
        RhinoDoc doc,
        TerrainDefinition terrain,
        IReadOnlyList<GeneratedRhinoObject> zoneObjects,
        IReadOnlySet<Guid> replacedIds,
        ICollection<(int LayerIndex, int PreviousMaterialIndex)> restyledLayers)
    {
        string zonesRoot = LayerRoleService.GetTable(doc, terrain).Path(LayerRole.Zones);
        IReadOnlyDictionary<string, (string Material, bool Assign)> plan = ZoneMaterialBakePlan.Plan(
            zoneObjects
                .Where(item => item.Role == LayerRole.Zones && item.LayerPath != null)
                .Select(item => (item.LayerPath!, item.MaterialName)),
            path => ZoneMaterialBakePlan.IsAtOrBelow(path, zonesRoot),
            (path, material) =>
            {
                int layerIndex = doc.Layers.FindByFullPath(path, -1);
                if (layerIndex < 0)
                    return false;
                int materialIndex = FindMaterialIndex(doc, material);
                return materialIndex >= 0 && doc.Layers[layerIndex].RenderMaterialIndex == materialIndex;
            },
            path =>
            {
                int layerIndex = doc.Layers.FindByFullPath(path, -1);
                return layerIndex >= 0 && doc.Objects.FindByLayer(doc.Layers[layerIndex])?.Any(item =>
                    !replacedIds.Contains(item.Id) &&
                    item.Attributes.MaterialSource == ObjectMaterialSource.MaterialFromLayer) == true;
            });

        var applied = new Dictionary<string, (string Material, bool Assign)>(StringComparer.OrdinalIgnoreCase);
        foreach ((string path, (string material, bool assign)) in plan)
        {
            if (!assign)
            {
                applied[path] = (material, false);
                continue;
            }

            // A material the document no longer has stays off the layer, and its meshes off the plan, so
            // they bake as before rather than by a layer with no material.
            int materialIndex = FindMaterialIndex(doc, material);
            if (materialIndex < 0)
                continue;

            GeneratedRhinoObject? first = zoneObjects.FirstOrDefault(item =>
                string.Equals(item.LayerPath, path, StringComparison.OrdinalIgnoreCase));
            int layerIndex = EnsureLayer(doc, path, first?.SourceLayerPath, terrain);
            if (layerIndex < 0)
                continue;

            var layer = doc.Layers[layerIndex];
            int previousMaterialIndex = layer.RenderMaterialIndex;
            layer.RenderMaterialIndex = materialIndex;
            if (doc.Layers.Modify(layer, layerIndex, quiet: true))
            {
                restyledLayers.Add((layerIndex, previousMaterialIndex));
                applied[path] = (material, true);
            }
        }

        return applied;
    }

    private int EnsureLayer(
        RhinoDoc doc,
        string fullPath,
        string? sourceLayerPath = null,
        TerrainDefinition? terrain = null,
        LayerAppearance? leafAppearance = null)
    {
        global::Rhino.DocObjects.Layer? sourceLayer = TryGetSourceLayer(doc, sourceLayerPath);
        int existingIndex = doc.Layers.FindByFullPath(fullPath, -1);
        if (existingIndex >= 0)
        {
            SyncLayerAppearance(doc, existingIndex, sourceLayer);
            return existingIndex;
        }

        return EnsureLayerPath(doc, fullPath, sourceLayer, terrain, leafAppearance);
    }

    /// <summary>
    /// Creates a <c>::</c>-delimited layer path. Delegates to <see cref="LayerCreationService"/> so
    /// the build pipeline, applying a layer template, and interactive commands like the curve
    /// inspector's labelling all create layers by the same rule: seed appearance once at creation,
    /// then leave the layer alone.
    /// </summary>
    internal static int EnsureLayerPath(
        RhinoDoc doc,
        string fullPath,
        global::Rhino.DocObjects.Layer? sourceLayer = null,
        TerrainDefinition? terrain = null,
        LayerAppearance? leafAppearance = null)
    {
        return LayerCreationService.EnsureLayerPath(doc, fullPath, LayerRoleService.GetTable(doc, terrain), sourceLayer, leafAppearance: leafAppearance);
    }

    private static global::Rhino.DocObjects.Layer? TryGetSourceLayer(RhinoDoc doc, string? sourceLayerPath)
    {
        if (string.IsNullOrWhiteSpace(sourceLayerPath))
            return null;

        int sourceIndex = doc.Layers.FindByFullPath(sourceLayerPath, -1);
        return sourceIndex >= 0 ? doc.Layers[sourceIndex] : null;
    }

    private static void SyncLayerAppearance(RhinoDoc doc, int layerIndex, global::Rhino.DocObjects.Layer? sourceLayer)
    {
        if (sourceLayer == null || layerIndex < 0 || layerIndex >= doc.Layers.Count)
            return;

        var existing = doc.Layers[layerIndex];
        if (existing == null ||
            existing.Color == sourceLayer.Color &&
            existing.PlotColor == sourceLayer.PlotColor)
            return;

        var updated = existing;
        updated.Color = sourceLayer.Color;
        updated.PlotColor = sourceLayer.PlotColor;
        doc.Layers.Modify(updated, layerIndex, quiet: true);
    }

    private void DeleteOwnedObjects(RhinoDoc doc, TerrainDefinition terrain)
    {
        using var _ = new EventSuppression(this);
        DeleteObjects(doc, terrain.OutputObjectIds);
        DeleteObjects(doc, terrain.ZoneObjectIds);
        DeleteObjects(doc, terrain.AuxiliaryObjectIds);
        DeleteObjects(doc, terrain.MarkerObjectIds);
        terrain.OutputObjectIds.Clear();
        terrain.ZoneObjectIds.Clear();
        terrain.AuxiliaryObjectIds.Clear();
        terrain.MarkerObjectIds.Clear();
    }

    private bool RestoreTerrainObjectPlacements(RhinoDoc doc, TerrainDefinition terrain)
    {
        bool restored = true;
        foreach (var definition in terrain.Objects)
            restored &= RestorePlacementStates(doc, definition.PlacementStates);
        return restored;
    }

    private bool RestorePlacementStates(RhinoDoc doc, IList<TerrainObjectPlacementState> placementStates)
    {
        if (placementStates.Count == 0)
            return true;

        using var _ = new EventSuppression(this);
        bool restored = true;
        foreach (var state in placementStates.ToList())
        {
            restored &= TryRestorePlacementState(doc, state);
        }
        return restored;
    }

    private void PurgeOrphanedOwnedObjects(RhinoDoc doc, TerrainDefinition terrain)
    {
        var protectedIds = new HashSet<Guid>(AllOwnedIds(terrain).Concat(terrain.BakedObjectIds));
        string terrainIdString = terrain.TerrainId.ToString();

        var orphanedIds = doc.Objects
            .GetObjectList(new ObjectEnumeratorSettings
            {
                ActiveObjects = true,
                DeletedObjects = false,
                HiddenObjects = true,
                LockedObjects = true,
                NormalObjects = true,
                ReferenceObjects = false
            })
            .Where(obj =>
                obj?.Attributes?.GetUserString(OutputOwnerKey) == terrainIdString &&
                !protectedIds.Contains(obj.Id))
            .Select(obj => obj.Id)
            .ToList();

        if (orphanedIds.Count > 0)
        {
            using var _ = new EventSuppression(this);
            DeleteObjects(doc, orphanedIds);
        }
    }

    /// <summary>Deletes the objects and returns the ids still in the document afterwards.</summary>
    private static List<Guid> DeleteObjects(RhinoDoc doc, IEnumerable<Guid> objectIds)
    {
        var ids = objectIds.Where(id => id != Guid.Empty).Distinct().ToList();
        if (ids.Count == 0)
            return ids;

        foreach (var id in ids)
        {
            doc.Objects.Show(id, ignoreLayerMode: true);
            doc.Objects.Unlock(id, ignoreLayerMode: true);
        }

        doc.Objects.Delete(ids, quiet: true);
        return ids.Where(id => doc.Objects.FindId(id) is { IsDeleted: false }).ToList();
    }

    public void BakeTerrain(RhinoDoc doc, Guid terrainId) => BakeTerrainCore(doc, terrainId, null);

    public void BakeScatter(RhinoDoc doc, Guid terrainId, Guid scatterId) => BakeTerrainCore(doc, terrainId, scatterId);

    private void BakeTerrainCore(RhinoDoc doc, Guid terrainId, Guid? scatterId)
    {
        if (!ModelUnitGuard.TryGet(doc, out MoleHill.Shared.ModelUnitContext unitContext))
            return;

        var state = GetState(doc);
        var terrain = state.Terrains.FirstOrDefault(t => t.TerrainId == terrainId);
        if (terrain == null || (scatterId.HasValue && !terrain.Objects.OfType<ScatterObjectDefinition>().Any(item => item.Id == scatterId && item.IsEnabled)))
            return;

        if (!terrain.IsVisible)
        {
            terrain.LastBuildMessage = "Not baked: the terrain is hidden. Show it with the eye button, then bake again.";
            RhinoApp.WriteLine($"MoleHill: '{terrain.Name}' was not baked because it is hidden. Show it with the eye button, then bake again.");
            RaiseStateChanged();
            return;
        }

        using TerrainUndoTransaction? undo = BeginTerrainUndoTransaction(doc, scatterId.HasValue ? "Bake MoleHill Scatter" : "Bake MoleHill Terrain");
        var runtimeCache = GetRuntimeCache(doc.RuntimeSerialNumber, terrain.TerrainId);
        bool requiresCurrentFinalBuild = runtimeCache.DisplayState?.TerrainMesh == null ||
                                         runtimeCache.DisplayState.IsPreview ||
                                         runtimeCache.DisplayState.HasDeferredOutputs ||
                                         HasPendingFinalBuild(doc.RuntimeSerialNumber, terrain.TerrainId) ||
                                         _unbuiltEdits.Contains((doc.RuntimeSerialNumber, terrain.TerrainId));
        if (requiresCurrentFinalBuild)
        {
            RemovePendingBuild(doc.RuntimeSerialNumber, terrain.TerrainId, TerrainBuildMode.Preview);
            RemovePendingBuild(doc.RuntimeSerialNumber, terrain.TerrainId, TerrainBuildMode.Final);
            if (_rebuildStates.TryGetValue((doc.RuntimeSerialNumber, terrain.TerrainId), out var rebuildState) &&
                rebuildState.IsBuilding)
            {
                CancelRunningBuild(doc.RuntimeSerialNumber, terrain.TerrainId);
            }

            if (!BuildTerrainSynchronously(doc, state, terrain, TerrainBuildMode.Final))
                return;
            runtimeCache = GetRuntimeCache(doc.RuntimeSerialNumber, terrain.TerrainId);
        }

        var displayState = runtimeCache.DisplayState;
        if (displayState == null)
            return;

        FinishColoring(doc, terrain, displayState);
        using var _ = new EventSuppression(this);
        // Preview instances are conduit-only. Clean up any managed live objects left by an older
        // output-sync path before materializing the current display state for bake.
        PurgeOrphanedOwnedObjects(doc, terrain);
        // The earlier bake is deleted only once its replacement is complete (see the end of this method).
        List<Guid> replacedIds = terrain.ReplacePreviouslyBaked
            ? terrain.BakedObjectIds.Where(id => !scatterId.HasValue ||
                doc.Objects.FindId(id)?.Attributes.GetUserString("MoleHill.ScatterDefinitionId") == scatterId.Value.ToString()).ToList()
            : new List<Guid>();

        var blockAttributeRefreshIds = new List<Guid>();
        var bakedIds = new List<Guid>();
        int failedCount = 0;
        var restyledLayers = new List<(int LayerIndex, int PreviousMaterialIndex)>();
        var missingBlocks = new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
        void Track(Guid id)
        {
            if (id == Guid.Empty)
                failedCount++;
            else
                bakedIds.Add(id);
        }

        if (!scatterId.HasValue && terrain.ShowTerrainMesh)
        {
            Mesh? terrainMesh = displayState.ActiveAnalysisId.HasValue
                ? displayState.PreviewTerrainMesh
                : displayState.TerrainMesh;
            if (terrainMesh != null)
            {
                // Bake what the viewport shades, seams and all — see TerrainPresentationMesh.
                Mesh presentation = TerrainPresentationMesh.CreateForDisplay(terrainMesh, displayState, doc.ModelAbsoluteTolerance) ?? terrainMesh;
                bool analysisColoured = presentation.VertexColors.Count > 0 && presentation.VertexColors.Count == presentation.Vertices.Count;
                // Prepared before the copy, so the copy carries the texture coordinates.
                string? surfaceImageProblem = null;
                SurfaceImageTexture? surfaceImage = analysisColoured ? null : SurfaceImageService.PrepareForBake(doc, terrain, presentation, out surfaceImageProblem);
                if (surfaceImageProblem != null)
                    RhinoApp.WriteLine($"MoleHill: {surfaceImageProblem}");

                Guid id = AddBakedObject(doc, terrain, new GeneratedRhinoObject
                {
                    Role = LayerRole.Terrain,
                    Geometry = presentation.DuplicateMesh(),
                    Name = terrain.Name,
                    LayerPath = LayerRoleService.GetTable(doc, terrain).Path(LayerRole.Terrain),
                    ColorArgb = terrain.TerrainColorArgb
                }, blockAttributeRefreshIds);
                Track(id);
                if (id != Guid.Empty && surfaceImage != null)
                    ApplySurfaceImageMaterial(doc, terrain, id, surfaceImage);
            }
        }

        if (!scatterId.HasValue)
        {
            List<GeneratedRhinoObject> zoneObjects = displayState.ZoneObjects
                .Where(item => TerrainDisplayState.IsZoneOutputShown(terrain, item))
                // A layer solid's upper face is the finished surface. Of two baked faces in one place Rhino
                // shows the one added first (seen live; the preview shows the last drawn), and that must be
                // the zone's own.
                .OrderBy(item => item.Role == LayerRole.ZoneLayerSolids)
                .ToList();
            IReadOnlyDictionary<string, (string Material, bool Assign)> layerMaterials =
                PlanZoneLayerMaterials(doc, terrain, zoneObjects, replacedIds.ToHashSet(), restyledLayers);
            foreach (var zoneObject in zoneObjects)
            {
                bool materialFromLayer = zoneObject.Role == LayerRole.Zones &&
                                         zoneObject.LayerPath != null &&
                                         layerMaterials.ContainsKey(zoneObject.LayerPath);
                Track(AddBakedObject(
                    doc,
                    terrain,
                    TerrainRuntimeCacheCloner.CloneGeneratedObject(zoneObject),
                    blockAttributeRefreshIds,
                    materialFromLayer));
            }
        }

        foreach (var auxiliary in displayState.AuxiliaryObjects.Where(_ => !scatterId.HasValue))
        {
            if (!TerrainAnalysisPreviewBuilder.ShouldDisplayGeneratedOutput(terrain, auxiliary))
                continue;

            Track(AddBakedObject(doc, terrain, TerrainRuntimeCacheCloner.CloneGeneratedObject(auxiliary), blockAttributeRefreshIds));
        }

        foreach (var marker in displayState.MarkerObjects.Where(_ => !scatterId.HasValue))
        {
            Track(AddBakedObject(doc, terrain, TerrainRuntimeCacheCloner.CloneGeneratedObject(marker), blockAttributeRefreshIds));
        }

        // Scatter carries only instance transforms. Resolve its layer/definition/attribute fields
        // once per block and card rather than re-running layer styling for every placement.
        bool redrawEnabled = doc.Views.RedrawEnabled;
        doc.Views.RedrawEnabled = false;
        try
        {
            foreach (var group in displayState.ScatterObjects.Where(item => !scatterId.HasValue || item.ScatterDefinitionId == scatterId).GroupBy(item =>
                         (item.ScatterDefinitionId, item.InstanceDefinitionName)))
            {
                GeneratedRhinoObject first = group.First();
                InstanceDefinition? block = doc.InstanceDefinitions.Find(first.InstanceDefinitionName);
                if (block == null)
                {
                    failedCount += group.Count();
                    missingBlocks.Add(first.InstanceDefinitionName ?? string.Empty);
                    continue;
                }
                using ObjectAttributes attributes = CreateAttributes(doc, terrain, first, trackOwnership: false);
                ApplyScatterAssetAttributes(attributes, block);
                if (first.ScatterDefinitionId.HasValue)
                    attributes.SetUserString("MoleHill.ScatterDefinitionId", first.ScatterDefinitionId.Value.ToString());
                ApplyInstanceUserStrings(attributes, first.InstanceUserStrings);
                ApplyBlockAttributeValues(attributes, block, first.InstanceUserStrings);
                bool hasAttributeFields = GetBlockAttributeFieldDefinitions(block).Count > 0;
                foreach (GeneratedRhinoObject scatter in group)
                {
                    Guid id = doc.Objects.AddInstanceObject(block.Index, scatter.InstanceTransform, attributes);
                    Track(id);
                    if (id == Guid.Empty)
                        continue;
                    if (hasAttributeFields && !EnsureBlockInstanceAttributeKeys(doc, id, block, scatter.InstanceUserStrings))
                        blockAttributeRefreshIds.Add(id);
                }
            }
        }
        finally
        {
            doc.Views.RedrawEnabled = redrawEnabled;
        }

        string failure = failedCount == 0
            ? string.Empty
            : $"{failedCount} object(s) could not be added" +
                (missingBlocks.Count > 0 ? $" (missing block: {string.Join(", ", missingBlocks)})" : string.Empty);
        if (failedCount > 0 && replacedIds.Any(id => doc.Objects.FindId(id) != null))
        {
            DeleteObjects(doc, bakedIds);
            // The kept bake may render by these layers, so they get their earlier material back.
            foreach ((int layerIndex, int previousMaterialIndex) in restyledLayers)
            {
                var layer = doc.Layers[layerIndex];
                layer.RenderMaterialIndex = previousMaterialIndex;
                doc.Layers.Modify(layer, layerIndex, quiet: true);
            }
            RhinoApp.WriteLine($"MoleHill: '{terrain.Name}' was not baked again: {failure}. The previous bake was kept. " +
                "To bake without it, use Untrack All in Terrain Settings and bake again.");
            doc.Views.Redraw();
            return;
        }
        if (failedCount > 0)
            RhinoApp.WriteLine($"MoleHill: '{terrain.Name}' was baked incompletely: {failure}.");

        // An object Rhino refused to delete stays tracked, so the next bake tries again.
        HashSet<Guid> undeleted = DeleteObjects(doc, replacedIds).ToHashSet();
        if (undeleted.Count > 0)
            RhinoApp.WriteLine($"MoleHill: {undeleted.Count} object(s) from the previous bake of '{terrain.Name}' could not be deleted.");
        HashSet<Guid> retired = replacedIds.Where(id => !undeleted.Contains(id)).ToHashSet();
        terrain.BakedObjectIds.RemoveAll(retired.Contains);
        terrain.BakedObjectIds.AddRange(bakedIds);
        QueuePendingBlockAttributeKeyRepair(doc, blockAttributeRefreshIds);
        // The panel shows what is tracked (Untrack Selected / Untrack All enable on it), so a bake refreshes
        // it like an untrack does. Without this both buttons stayed greyed after a bake until some other
        // edit refreshed the panel (found in the manual test run).
        Save(doc, state);

        doc.Views.Redraw();
    }

    public void UntrackSelectedBakedObjects(RhinoDoc doc, Guid terrainId)
    {
        var state = GetState(doc);
        var terrain = state.Terrains.FirstOrDefault(t => t.TerrainId == terrainId);
        if (terrain == null || terrain.BakedObjectIds.Count == 0)
            return;

        var selectedIds = doc.Objects
            .GetSelectedObjects(false, false)
            .Select(obj => obj.Id)
            .Where(id => id != Guid.Empty)
            .ToHashSet();
        if (selectedIds.Count == 0)
            return;

        using TerrainUndoTransaction? undo = BeginTerrainUndoTransaction(doc, "Untrack MoleHill Bakes");
        int beforeCount = terrain.BakedObjectIds.Count;
        terrain.BakedObjectIds = terrain.BakedObjectIds
            .Where(id => id != Guid.Empty && doc.Objects.FindId(id) != null && !selectedIds.Contains(id))
            .Distinct()
            .ToList();
        if (terrain.BakedObjectIds.Count == beforeCount)
            return;

        Save(doc, state);
    }

    public void UntrackAllBakedObjects(RhinoDoc doc, Guid terrainId)
    {
        var state = GetState(doc);
        var terrain = state.Terrains.FirstOrDefault(t => t.TerrainId == terrainId);
        if (terrain == null || terrain.BakedObjectIds.Count == 0)
            return;

        using TerrainUndoTransaction? undo = BeginTerrainUndoTransaction(doc, "Untrack MoleHill Bakes");
        terrain.BakedObjectIds.Clear();
        Save(doc, state);
    }

    private void ClearPendingBlockAttributeKeyRepairs(uint docSerial)
    {
        _pendingBlockAttributeKeyRepairs.Remove(docSerial);
    }
}
