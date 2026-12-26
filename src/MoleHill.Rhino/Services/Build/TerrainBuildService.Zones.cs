using System.Diagnostics;
using MoleHill.Core.Engine;
using MoleHill.Core.Grading;
using MoleHill.Core.Processing;
using MoleHill.Rhino.Model;
using MoleHill.Shared;
using Rhino.Geometry;
using RhinoMesh = Rhino.Geometry.Mesh;

namespace MoleHill.Rhino.Services;

// Zone (collage) stage: building zone meshes and resolving/ordering zone boundary curves and breps.
internal sealed partial class TerrainBuildService
{
    private static void BuildTerrainZones(
        TerrainBuildSnapshot snapshot,
        RhinoMesh mesh,
        TerrainDefinition terrain,
        TerrainBuildResult build,
        Dictionary<ReferenceProjectionCacheKey, ReferenceProjectionContext> projectionCache,
        Func<bool>? shouldCancel)
    {
        if (terrain.Zones.Count == 0)
            return;

        var totalTimer = Stopwatch.StartNew();
        if (!RhinoGeometryConversions.TryExtractMeshData(
                mesh, out var vertices, out int vertexCount, out var faces, out int faceCount, out var errorMessage))
        {
            build.Diagnostics.Add(errorMessage ?? "Could not extract mesh data for terrain zones.");
            return;
        }

        var entries = new List<ZoneBoundaryEntry>();
        TerrainTolerancePolicy.Profile toleranceProfile = GetToleranceProfile(snapshot, terrain);
        double tolerance = toleranceProfile.InputMergeTolerance;
        Dictionary<Guid, PathGrader.PathDefinition> gradePathLookup = BuildGradePathSourceLookup(
            snapshot,
            terrain,
            terrain.Modifiers.Count,
            toleranceProfile.CurveChordTolerance,
            toleranceProfile.GradePathTolerance);
        var resolveTimer = Stopwatch.StartNew();
        for (int zoneIndex = 0; zoneIndex < terrain.Zones.Count; zoneIndex++)
        {
            var zone = terrain.Zones[zoneIndex];
            if (!zone.IsEnabled)
                continue;

            var zoneEntries = ResolveZoneBoundaries(snapshot, zone, zoneIndex, tolerance, gradePathLookup);
            if (zone.Boundaries.HasReferences && zoneEntries.Count == 0)
            {
                build.Diagnostics.Add($"Zone '{zone.Name}' has no valid closed curves, hatches or horizontal planar surfaces.");
            }

            if (zone.BuildUpId is Guid buildUpId && !snapshot.BuildUps.ContainsKey(buildUpId))
                build.Diagnostics.Add($"Zone '{zone.Name}' uses a build-up this document no longer has, so it is built without one.");

            entries.AddRange(zoneEntries);
        }
        resolveTimer.Stop();

        if (entries.Count == 0)
        {
            build.Diagnostics.Add("Zones has no valid closed boundaries.");
            return;
        }

        ZonePriorityResolver.SortInPlace(entries, entry => new ZonePriorityResolver.BoundaryPriority(
            entry.ZoneOrder, entry.SourceOrder, entry.PriorityZ,
            entry.Zone.UseInputElevationForPriority));
        foreach (IGrouping<Guid, ZoneBoundaryEntry> group in entries
                     .GroupBy(entry => entry.Zone.ZoneId)
                     .OrderBy(group => group.Min(entry => entry.ZoneOrder)))
        {
            ZoneBoundaryEntry first = group.First();
            build.TerrainRegions.Add(new TerrainRegionState
            {
                RegionId = first.Zone.ZoneId,
                Name = first.Zone.Name,
                Boundaries = group.Select(CreateRegionBoundaryCurve).ToList()
            });
        }
        var boundaries = entries.Select(entry => entry.Boundary).ToArray();

        var splitTimer = Stopwatch.StartNew();
        var result = MeshAreaSplitter.SplitPreservingTopology(
            // The extracted arrays describe a NORMALIZED copy of the mesh (quads split, identical
            // vertices combined, degenerate faces culled), so its counts are the only ones that match
            // them - mesh.Vertices.Count/mesh.Faces.Count belong to the un-normalized original.
            new IndexedTriMesh(vertices, vertexCount, faces, faceCount),
            boundaries,
            tolerance,
            out var splitWarning,
            shouldCancel,
            MeshAreaSplitter.BoundarySnap.FollowDrawnLine);
        splitTimer.Stop();

        if (result == null)
        {
            build.Diagnostics.Add(splitWarning ?? "Zones failed.");
            return;
        }

        if (!string.IsNullOrWhiteSpace(splitWarning))
            build.Diagnostics.Add(splitWarning);

        // Hide and Show validate the same split and refuse a damaged one; zones are drawing, so publish, but
        // say so. A fold here was invisible at viewing scale and only surfaced when Hide rejected the curve.
        int nonManifold = MeshTopologyValidator.AnalyzeBoundaryGraph(result.Faces, result.FaceCount).NonManifoldEdgeCount;
        if (nonManifold > 0)
            build.Diagnostics.Add($"Zones: the terrain split has {nonManifold:N0} non-manifold edge(s); zone meshes may overlap at their seams.");

        var zoneOutputCounts = new Dictionary<Guid, int>();
        var zoneMeshes = new Dictionary<Guid, List<RhinoMesh>>();
        var outputTimer = Stopwatch.StartNew();

        // One grouping pass owns face selection for every entry. Asking each entry to find its own faces
        // rescans the whole result per boundary, which is the dominant cost once a terrain has millions
        // of faces and a scene has many zones.
        FaceOwnerGroups faceGroups = FaceOwnerGroups.Build(result.FaceAreaIndex, result.FaceCount, result.AreaCount);
        var zoneRemap = new SubMeshVertexRemap(result.VertexCount);
        foreach (ZoneOutputGroup group in GroupZoneOutputs(entries))
        {
            CollageZoneDefinition zone = group.Zone;
            ZoneOutputLayers layers = ResolveZoneOutputLayers(snapshot, zone, group.InputLayerPath);
            if (group.EntryIndices.All(index => faceGroups.Faces(index).Length == 0))
                continue;

            int firstOutput = build.ZoneObjects.Count;
            RhinoMesh? joined = null;
            if (zone.SplitToSeparateMesh)
            {
                foreach (int entryIndex in group.EntryIndices)
                {
                    ReadOnlySpan<int> entryFaces = faceGroups.Faces(entryIndex);
                    if (entryFaces.Length > 0)
                        AddZoneMesh(RhinoGeometryConversions.BuildSubMesh(result, entryFaces, zoneRemap));
                }
            }
            else
            {
                joined = BuildGroupSubMesh(result, faceGroups, group, zoneRemap);
                AddZoneMesh(joined);
            }

            // The tab's Hatches switch stops hatches being built, not just shown: they can be the stage's
            // most expensive output.
            bool drawHatch = zone.DrawHatch && terrain.ShowZoneHatches;
            BuildUpDefinition? buildUp = snapshot.ResolveBuildUp(zone);
            if (!zone.DrawOutline && !drawHatch && buildUp == null)
                continue;

            // The outline of the whole group, not of each piece: two touching boundaries of one zone are
            // one area on the drawing, with no line between them.
            RhinoMesh? drawingMesh = joined ?? BuildGroupSubMesh(result, faceGroups, group, zoneRemap);
            if (drawingMesh == null || drawingMesh.Faces.Count == 0)
                continue;

            Polyline[] loops = drawingMesh.GetNakedEdges() ?? Array.Empty<Polyline>();
            if (zone.DrawOutline)
            {
                foreach (Polyline loop in loops.Where(loop => loop.Count >= 2))
                {
                    build.ZoneObjects.Add(new GeneratedRhinoObject
                    {
                        Role = LayerRole.ZoneOutlines,
                        ZoneId = zone.ZoneId,
                        Geometry = new PolylineCurve(loop),
                        Name = $"{zone.Name} outline",
                        AppearanceSource = GeneratedAppearanceSource.Layer,
                        LayerPath = layers.Outlines
                    });
                }
            }

            if (drawHatch)
            {
                // Just above the zone's own top: the preview draws the terrain and zone meshes shaded in
                // every display mode, so anything lower is hidden under them in Top view. Found live: a
                // hatch at the terrain's lowest point could not be seen at all.
                double planZ = drawingMesh.GetBoundingBox(accurate: false).Max.Z + HatchLift(snapshot);
                foreach (Hatch hatch in CreateZoneHatches(snapshot, zone, loops, planZ, tolerance))
                {
                    build.ZoneObjects.Add(new GeneratedRhinoObject
                    {
                        Role = LayerRole.ZoneHatches,
                        ZoneId = zone.ZoneId,
                        Geometry = hatch,
                        Name = $"{zone.Name} hatch",
                        ColorArgb = zone.UseColorOverride ? zone.ColorArgb : null,
                        LayerPath = layers.Hatches,
                        SourceLayerPath = layers.ColorSource
                    });
                }
            }

            if (buildUp != null)
            {
                // The build-up's underside, straight down in Z: thickness is vertical, so the formation is the
                // finished surface moved down, and a step to a neighbouring zone's formation is vertical.
                RhinoMesh formation = drawingMesh.DuplicateMesh();
                formation.Translate(0.0, 0.0, -buildUp.TotalThickness);
                build.ZoneObjects.Add(new GeneratedRhinoObject
                {
                    Role = LayerRole.ZoneFormation,
                    ZoneId = zone.ZoneId,
                    Geometry = formation,
                    Name = $"{zone.Name} formation",
                    AppearanceSource = GeneratedAppearanceSource.Layer,
                    LayerPath = layers.Formation
                });

                if (terrain.ShowLayerSolids)
                    AddLayerSolids(snapshot, zone, buildUp, drawingMesh, build, firstOutput);
            }

            if (!ReferenceEquals(drawingMesh, joined))
                drawingMesh.Dispose();

            void AddZoneMesh(RhinoMesh subMesh)
            {
                if (subMesh.Faces.Count == 0)
                    return;

                zoneOutputCounts.TryGetValue(zone.ZoneId, out int currentCount);
                currentCount++;
                zoneOutputCounts[zone.ZoneId] = currentCount;

                string outputName = currentCount == 1 ? zone.Name : $"{zone.Name} {currentCount}";
                build.ZoneObjects.Add(new GeneratedRhinoObject
                {
                    Role = LayerRole.Zones,
                    ZoneId = zone.ZoneId,
                    Geometry = subMesh,
                    Name = outputName,
                    ColorArgb = zone.UseColorOverride ? zone.ColorArgb : null,
                    LayerPath = layers.Meshes,
                    SourceLayerPath = layers.ColorSource,
                    MaterialName = string.IsNullOrWhiteSpace(zone.MaterialName) ? null : zone.MaterialName!.Trim()
                });
                if (!zoneMeshes.TryGetValue(zone.ZoneId, out List<RhinoMesh>? meshes))
                {
                    meshes = new List<RhinoMesh>();
                    zoneMeshes[zone.ZoneId] = meshes;
                }
                meshes.Add(subMesh);
            }
        }

        TimeSpan meshesElapsed = outputTimer.Elapsed;

        // No reference set (nor a reference terrain) is the normal case, not a missing input: it estimates
        // against this terrain's own base triangulation, same as the terrain-level Earthworks analysis.
        EarthworkAnalysisDefinition? earthwork = EnabledEarthworks(terrain).FirstOrDefault();
        // Zone statistics depend on each piece's own geometry, so they get a pass-local cache; the
        // reference projector is shared with the terrain-level analyses through the caller's cache.
        var comparisonCache = new Dictionary<ReferenceComparisonCacheKey, ReferenceComparisonStats>();
        foreach (CollageZoneDefinition zone in terrain.Zones.Where(item => item.IsEnabled))
        {
            zoneMeshes.TryGetValue(zone.ZoneId, out List<RhinoMesh>? meshes);
            ZoneAnalysisSummary summary = ZoneAnalysisCalculator.Summarize(
                zone.ZoneId,
                meshes ?? new List<RhinoMesh>());
            BuildUpDefinition? buildUp = snapshot.ResolveBuildUp(zone);
            if (buildUp != null)
                DescribeBuildUp(summary, buildUp);

            bool toFormation = buildUp != null && earthwork?.MeasureTo == EarthworkSurface.Formation;
            if (earthwork != null && meshes is { Count: > 0 })
            {
                summary.EarthworkMeasuredToFormation = toFormation;
                foreach (RhinoMesh zoneMesh in meshes)
                {
                    if (!RhinoGeometryConversions.TryExtractMeshData(zoneMesh, out double[] zoneVertices, out _, out int[] zoneFaces, out _, out _))
                        continue;

                    // One zone has one depth, so its formation is its own mesh moved down. Lowered on a copy:
                    // the extracted arrays are the mesh's cache, and lowering them in place made every later
                    // reader of this zone mesh (sections drawing the build-up) see its formation instead.
                    if (toFormation)
                        zoneVertices = LoweredCopy(zoneVertices, buildUp!.TotalThickness);

                    ReferenceComparisonStats stats = ComputeReferenceComparisonStats(
                        snapshot,
                        build.BaseMesh ?? mesh,
                        zoneVertices,
                        zoneFaces,
                        earthwork.Reference,
                        new SourceReferenceSet(),
                        build,
                        comparisonCache,
                        projectionCache,
                        shouldCancel,
                        earthwork.ReferenceTerrainId);
                    summary.HasEarthwork = true;
                    summary.EarthworkIsEstimated |= stats.IsEstimated;
                    summary.CutVolume += stats.CutVolume;
                    summary.FillVolume += stats.FillVolume;
                }
            }

            build.ZoneAnalysisResults.Add(summary);
        }

        // Zone results follow the first enabled Earthworks card; the terrain figure is each card's own.
        foreach (EarthworkAnalysisDefinition card in EnabledEarthworks(terrain)
                     .Where(card => card.MeasureTo == EarthworkSurface.Formation))
        {
            if (MeasureFormationEarthwork(snapshot, mesh, result, entries, card, build, comparisonCache, projectionCache, shouldCancel)
                is { } formationEarthwork)
                build.FormationEarthworks.Add(formationEarthwork);
        }
        outputTimer.Stop();
        totalTimer.Stop();

        build.RecordTiming(
            "Zones",
            totalTimer.Elapsed,
            FormattableString.Invariant($"{entries.Count} {(entries.Count == 1 ? "boundary" : "boundaries")} over {mesh.Faces.Count:N0} source faces; resolve {resolveTimer.Elapsed.TotalSeconds:0.##} s, classify {splitTimer.Elapsed.TotalSeconds:0.##} s, output {outputTimer.Elapsed.TotalSeconds:0.##} s (meshes {meshesElapsed.TotalSeconds:0.##} s, summaries {(outputTimer.Elapsed - meshesElapsed).TotalSeconds:0.##} s)"),
            StageTimingDiagnosticThresholdMs);
    }

    private static List<ZoneBoundaryEntry> ResolveZoneBoundaries(
        TerrainBuildSnapshot snapshot,
        CollageZoneDefinition zone,
        int zoneOrder,
        double tolerance,
        Dictionary<Guid, PathGrader.PathDefinition> gradePathLookup)
    {
        var result = new List<ZoneBoundaryEntry>();
        int sourceOrder = 0;

        string? inputLayerPath = zone.Boundaries.LayerPaths.FirstOrDefault(path => !string.IsNullOrWhiteSpace(path));
        foreach (var obj in TerrainBuildSnapshotResolver.ResolveObjects(snapshot, zone.Boundaries))
        {
            switch (obj.Geometry)
            {
                case Curve curve:
                    MeshAreaSplitter.AreaBoundary boundary = null!;
                    bool haveBoundary = false;
                    if (obj.ObjectId != Guid.Empty &&
                        gradePathLookup.TryGetValue(obj.ObjectId, out PathGrader.PathDefinition? gradePathDefinition) &&
                        !gradePathDefinition.IsClosed)
                    {
                        haveBoundary = TryCreateGradePathZoneBoundary(gradePathDefinition, tolerance, out boundary);
                    }

                    if (!haveBoundary && !TryCreateAreaBoundary(curve, tolerance, out boundary))
                        break;

                    result.Add(new ZoneBoundaryEntry
                    {
                        Zone = zone,
                        Boundary = boundary,
                        ZoneOrder = zoneOrder,
                        SourceOrder = sourceOrder++,
                        PriorityZ = GetCurvePriorityZ(curve),
                        InputLayerPath = inputLayerPath ?? obj.LayerPath
                    });

                    break;
                case Brep brep:
                    AppendPlanarBrepBoundaries(result, zone, zoneOrder, ref sourceOrder, brep, tolerance, inputLayerPath ?? obj.LayerPath);
                    break;
                case Hatch hatch:
                    // Like a planar surface, a hatch zones by its outer loops; its holes are left to the zones
                    // drawn inside them.
                    foreach (Curve outer in hatch.Get3dCurves(true))
                    {
                        if (TryCreateAreaBoundary(outer, tolerance, out MeshAreaSplitter.AreaBoundary hatchBoundary))
                        {
                            result.Add(new ZoneBoundaryEntry
                            {
                                Zone = zone,
                                Boundary = hatchBoundary,
                                ZoneOrder = zoneOrder,
                                SourceOrder = sourceOrder++,
                                PriorityZ = GetCurvePriorityZ(outer),
                                InputLayerPath = inputLayerPath ?? obj.LayerPath
                            });
                        }

                        outer.Dispose();
                    }

                    break;
                case Extrusion extrusion:
                    var extrusionBrep = extrusion.ToBrep();
                    if (extrusionBrep != null)
                        AppendPlanarBrepBoundaries(result, zone, zoneOrder, ref sourceOrder, extrusionBrep, tolerance, inputLayerPath ?? obj.LayerPath);
                    break;
            }
        }

        return result;
    }

    /// <summary>Indexes every enabled Grade Path modifier's resolved centerlines by source curve id, so a
    /// zone boundary drawn on the same curve as a path's centerline can be expanded to that path's
    /// footprint instead of requiring its own closed polygon. Zones always run after the full modifier
    /// stack, so every Grade Path modifier is eligible regardless of its position.</summary>
    private static Dictionary<Guid, PathGrader.PathDefinition> BuildGradePathSourceLookup(
        TerrainBuildSnapshot snapshot,
        TerrainDefinition terrain,
        int modifierBound,
        double curveTolerance,
        double gradePathTolerance)
    {
        var lookup = new Dictionary<Guid, PathGrader.PathDefinition>();
        foreach (GradePathModifierDefinition gradePath in EnumeratePriorEnabledGradePathModifiers(terrain, modifierBound))
        {
            (ResolvedGradePathDefinition[] resolvedPaths, _) = ResolveGradePathDefinitions(
                snapshot, gradePath, curveTolerance, gradePathTolerance);
            foreach (ResolvedGradePathDefinition resolvedPath in resolvedPaths)
            {
                if (resolvedPath.SourceObjectId != Guid.Empty)
                    lookup[resolvedPath.SourceObjectId] = resolvedPath.Definition;
            }
        }

        return lookup;
    }

    /// <summary>Builds a zone boundary that tracks a Grade Path's resolved width: the variable-width
    /// left/right rails when width edges are in play, otherwise the centerline inflated by half the
    /// constant Width, squared off at both ends.</summary>
    private static bool TryCreateGradePathZoneBoundary(
        PathGrader.PathDefinition path,
        double tolerance,
        out MeshAreaSplitter.AreaBoundary boundary)
    {
        boundary = null!;

        if (path.HasVariableWidth)
        {
            int count = path.VertexCount;
            var footprint = new double[count * 4];
            for (int i = 0; i < count; i++)
            {
                footprint[i * 2] = path.LeftEdgeXy![i * 2];
                footprint[(i * 2) + 1] = path.LeftEdgeXy[(i * 2) + 1];
                int source = count - 1 - i;
                int destination = count + i;
                footprint[destination * 2] = path.RightEdgeXy![source * 2];
                footprint[(destination * 2) + 1] = path.RightEdgeXy[(source * 2) + 1];
            }

            boundary = new MeshAreaSplitter.AreaBoundary(footprint, footprint.Length / 2);
            return true;
        }

        if (!ClipperGeometry.TryInflateOpenPolylineToLoop(path.XyVertices, path.VertexCount, path.Width * 0.5, tolerance, out double[] loop))
            return false;

        boundary = new MeshAreaSplitter.AreaBoundary(loop, loop.Length / 2);
        return true;
    }

    private static bool TryCreateAreaBoundary(Curve curve, double tolerance, out MeshAreaSplitter.AreaBoundary boundary)
    {
        boundary = null!;

        if (!RhinoSourceResolver.TryGetPolyline(curve, tolerance, requireClosed: true, out var polyline))
            return false;

        int count = polyline.Count;
        if (polyline[0].DistanceTo(polyline[^1]) < tolerance)
            count--;

        if (count < 3)
            return false;

        var xyVerts = new double[count * 2];
        for (int i = 0; i < count; i++)
        {
            xyVerts[i * 2] = polyline[i].X;
            xyVerts[i * 2 + 1] = polyline[i].Y;
        }

        boundary = new MeshAreaSplitter.AreaBoundary(xyVerts, count);
        return true;
    }

    private static void AppendPlanarBrepBoundaries(
        List<ZoneBoundaryEntry> entries,
        CollageZoneDefinition zone,
        int zoneOrder,
        ref int sourceOrder,
        Brep brep,
        double tolerance,
        string? inputLayerPath)
    {
        var candidates = new List<(Curve curve, double priorityZ)>();

        foreach (var face in brep.Faces)
        {
            if (!face.TryGetPlane(out var plane, tolerance))
                continue;

            if (Math.Abs(plane.Normal.Z) < 0.5)
                continue;

            foreach (var loop in face.Loops)
            {
                if (loop.LoopType != BrepLoopType.Outer)
                    continue;

                var loopCurve = loop.To3dCurve();
                if (loopCurve == null)
                    continue;

                candidates.Add((loopCurve, GetCurvePriorityZ(loopCurve)));
            }
        }

        if (candidates.Count == 0)
            return;

        double topZ = candidates.Max(candidate => candidate.priorityZ);
        foreach (var (curve, priorityZ) in candidates.Where(candidate => Math.Abs(candidate.priorityZ - topZ) <= tolerance))
        {
            if (!TryCreateAreaBoundary(curve, tolerance, out var boundary))
                continue;

            entries.Add(new ZoneBoundaryEntry
            {
                Zone = zone,
                Boundary = boundary,
                ZoneOrder = zoneOrder,
                SourceOrder = sourceOrder++,
                PriorityZ = priorityZ,
                InputLayerPath = inputLayerPath
            });
        }
    }

    private static double GetCurvePriorityZ(Curve curve)
    {
        var bbox = curve.GetBoundingBox(true);
        return (bbox.Min.Z + bbox.Max.Z) * 0.5;
    }

    /// <summary>The pieces of one zone that share an input layer, in priority order.</summary>
    private sealed record ZoneOutputGroup(CollageZoneDefinition Zone, string? InputLayerPath, List<int> EntryIndices);

    /// <summary>Where a zone group's output goes. <see cref="ColorSource"/> is the layer the zone takes its
    /// colour from when it has no override: the output layer the user picked, else the input layer.</summary>
    private readonly record struct ZoneOutputLayers(string Meshes, string Outlines, string Hatches, string Formation, string? ColorSource);

    /// <summary>Each layer's quantity is its plan area times its thickness: exact, because thickness is
    /// measured straight down.</summary>
    private static void DescribeBuildUp(ZoneAnalysisSummary summary, BuildUpDefinition buildUp)
    {
        summary.BuildUpName = buildUp.Name;
        summary.FormationDepth = buildUp.TotalThickness;
        foreach (BuildUpLayer layer in buildUp.Layers.Where(layer => layer.EffectiveThickness > 0.0))
        {
            summary.BuildUpLayers.Add(new ZoneBuildUpLayerQuantity(
                layer.Name,
                string.IsNullOrWhiteSpace(layer.MaterialName) ? null : layer.MaterialName,
                layer.EffectiveThickness,
                summary.PlanArea * layer.EffectiveThickness));
        }
    }

    private static IEnumerable<EarthworkAnalysisDefinition> EnabledEarthworks(TerrainDefinition terrain) =>
        terrain.Analyses.OfType<EarthworkAnalysisDefinition>().Where(item => item.IsEnabled);

    private static double[] LoweredCopy(double[] xyz, double depth)
    {
        var lowered = (double[])xyz.Clone();
        for (int i = 2; i < lowered.Length; i += 3)
            lowered[i] -= depth;
        return lowered;
    }

    /// <summary>
    /// The terrain-wide Earthworks figure at formation level: the split terrain with every zone face moved
    /// down by its zone's build-up, measured against the Earthworks reference. Only the zone stage can do
    /// this, because only the split knows which ground each zone owns. Null when no zone has a build-up, so
    /// the analysis keeps its own finished-surface figure.
    /// </summary>
    private static FormationEarthwork? MeasureFormationEarthwork(
        TerrainBuildSnapshot snapshot,
        RhinoMesh mesh,
        MeshAreaSplitter.SplitResult result,
        List<ZoneBoundaryEntry> entries,
        EarthworkAnalysisDefinition earthwork,
        TerrainBuildResult build,
        Dictionary<ReferenceComparisonCacheKey, ReferenceComparisonStats> comparisonCache,
        Dictionary<ReferenceProjectionCacheKey, ReferenceProjectionContext> projectionCache,
        Func<bool>? shouldCancel)
    {
        var depthByEntry = new double[entries.Count];
        bool any = false;
        for (int i = 0; i < entries.Count; i++)
        {
            depthByEntry[i] = snapshot.ResolveBuildUp(entries[i].Zone)?.TotalThickness ?? 0.0;
            any |= depthByEntry[i] > 0.0;
        }

        if (!any)
            return null;

        (double[] vertices, int[] faces) = BuildFormationArrays(result, depthByEntry);
        ReferenceComparisonStats stats = ComputeReferenceComparisonStats(
            snapshot,
            build.BaseMesh ?? mesh,
            vertices,
            faces,
            earthwork.Reference,
            earthwork.Boundary,
            build,
            comparisonCache,
            projectionCache,
            shouldCancel,
            earthwork.ReferenceTerrainId);
        return new FormationEarthwork(earthwork.Id, stats.CutVolume, stats.FillVolume, stats.IsEstimated);
    }

    /// <summary>
    /// The split terrain with each face lowered by its owner's depth. A vertex shared by faces at different
    /// depths is duplicated per depth, which leaves a vertical gap at a seam rather than a slope; the volume
    /// is measured face by face in plan, so the gap adds nothing.
    /// </summary>
    internal static (double[] Vertices, int[] Faces) BuildFormationArrays(MeshAreaSplitter.SplitResult result, double[] depthByArea)
    {
        var vertices = new List<double>(result.VertexCount * 3);
        for (int i = 0; i < result.VertexCount * 3; i++)
            vertices.Add(result.Vertices[i]);

        var lowered = new Dictionary<(int Vertex, double Depth), int>();
        var faces = new int[result.FaceCount * 3];
        for (int f = 0; f < result.FaceCount; f++)
        {
            int area = result.FaceAreaIndex[f];
            double depth = area >= 0 && area < depthByArea.Length ? depthByArea[area] : 0.0;
            for (int corner = 0; corner < 3; corner++)
            {
                int vertex = result.Faces[f * 3 + corner];
                if (depth <= 0.0)
                {
                    faces[f * 3 + corner] = vertex;
                    continue;
                }

                if (!lowered.TryGetValue((vertex, depth), out int copy))
                {
                    copy = vertices.Count / 3;
                    vertices.Add(result.Vertices[vertex * 3]);
                    vertices.Add(result.Vertices[vertex * 3 + 1]);
                    vertices.Add(result.Vertices[vertex * 3 + 2] - depth);
                    lowered[(vertex, depth)] = copy;
                }

                faces[f * 3 + corner] = copy;
            }
        }

        return (vertices.ToArray(), faces);
    }

    private static List<ZoneOutputGroup> GroupZoneOutputs(List<ZoneBoundaryEntry> entries)
    {
        var groups = new List<ZoneOutputGroup>();
        var byKey = new Dictionary<(Guid ZoneId, string Layer), ZoneOutputGroup>();
        for (int i = 0; i < entries.Count; i++)
        {
            ZoneBoundaryEntry entry = entries[i];
            var key = (entry.Zone.ZoneId, entry.InputLayerPath ?? string.Empty);
            if (!byKey.TryGetValue(key, out ZoneOutputGroup? group))
            {
                group = new ZoneOutputGroup(entry.Zone, entry.InputLayerPath, new List<int>());
                byKey[key] = group;
                groups.Add(group);
            }

            group.EntryIndices.Add(i);
        }

        return groups;
    }

    /// <summary>
    /// A picked output layer takes the meshes only. Outlines and hatches stay on their own roles, still
    /// mirroring the input layer, because a plan drawing is styled by its own layers.
    /// </summary>
    private static ZoneOutputLayers ResolveZoneOutputLayers(
        TerrainBuildSnapshot snapshot,
        CollageZoneDefinition zone,
        string? inputLayerPath)
    {
        string? picked = string.IsNullOrWhiteSpace(zone.LayerName) ? null : zone.LayerName!.Trim();
        return new ZoneOutputLayers(
            picked ?? snapshot.LayerRoles.Path(LayerRole.Zones, inputLayerPath),
            snapshot.LayerRoles.Path(LayerRole.ZoneOutlines, inputLayerPath),
            snapshot.LayerRoles.Path(LayerRole.ZoneHatches, inputLayerPath),
            snapshot.LayerRoles.Path(LayerRole.ZoneFormation, inputLayerPath),
            picked ?? inputLayerPath);
    }

    private static RhinoMesh BuildGroupSubMesh(
        MeshAreaSplitter.SplitResult result,
        FaceOwnerGroups faceGroups,
        ZoneOutputGroup group,
        SubMeshVertexRemap remap)
    {
        if (group.EntryIndices.Count == 1)
            return RhinoGeometryConversions.BuildSubMesh(result, faceGroups.Faces(group.EntryIndices[0]), remap);

        int total = group.EntryIndices.Sum(index => faceGroups.Faces(index).Length);
        var faces = new int[total];
        int offset = 0;
        foreach (int index in group.EntryIndices)
        {
            ReadOnlySpan<int> entryFaces = faceGroups.Faces(index);
            entryFaces.CopyTo(faces.AsSpan(offset));
            offset += entryFaces.Length;
        }

        return RhinoGeometryConversions.BuildSubMesh(result, faces, remap);
    }

    /// <summary>How far above its zone's highest point a hatch sits: clear of the mesh in the depth
    /// buffer, small enough to read as lying on the zone.</summary>
    private static double HatchLift(TerrainBuildSnapshot snapshot) =>
        Math.Max(snapshot.ModelAbsoluteTolerance * 10.0, 1e-3);

    /// <summary>
    /// Flat hatches of a zone's area at <paramref name="planZ"/>: its naked-edge loops moved to one plane.
    /// Hatch.Create nests them, so a hole in the zone stays a hole in the hatch.
    /// </summary>
    private static IEnumerable<Hatch> CreateZoneHatches(
        TerrainBuildSnapshot snapshot,
        CollageZoneDefinition zone,
        IReadOnlyList<Polyline> loops,
        double planZ,
        double tolerance)
    {
        var curves = new List<Curve>();
        foreach (Polyline loop in loops)
        {
            if (!loop.IsClosed || loop.Count < 4)
                continue;

            var flat = new Polyline(loop.Count);
            foreach (Point3d point in loop)
                flat.Add(point.X, point.Y, planZ);
            curves.Add(new PolylineCurve(flat));
        }

        if (curves.Count == 0)
            return Array.Empty<Hatch>();

        string fallback = HatchPatternService.SolidPatternName;
        int patternIndex = snapshot.HatchPatterns.ResolveIndex(zone.HatchPatternName, fallback);
        double scale = snapshot.HatchPatterns.ResolveScale(
            zone.HatchPatternName, fallback, zone.HatchScale, snapshot.AnnotationStyle.TextHeight);
        Hatch[]? hatches = Hatch.Create(
            curves,
            Math.Max(patternIndex, 0),
            global::Rhino.RhinoMath.ToRadians(zone.HatchRotationDegrees),
            scale > 0.0 ? scale : 1.0,
            Math.Max(tolerance, global::Rhino.RhinoMath.ZeroTolerance));
        foreach (Curve curve in curves)
            curve.Dispose();

        return hatches?.Where(hatch => hatch != null).ToArray() ?? Array.Empty<Hatch>();
    }

    private static Curve CreateRegionBoundaryCurve(ZoneBoundaryEntry entry)
    {
        int count = entry.Boundary.VertexCount;
        var points = new Point3d[count + 1];
        for (int index = 0; index < count; index++)
        {
            points[index] = new Point3d(
                entry.Boundary.XyVertices[index * 2],
                entry.Boundary.XyVertices[index * 2 + 1],
                entry.PriorityZ);
        }

        points[^1] = points[0];
        return new PolylineCurve(points);
    }
}
