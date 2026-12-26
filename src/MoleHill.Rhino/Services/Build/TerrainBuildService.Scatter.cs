using MoleHill.Core.Scattering;
using MoleHill.Rhino.Model;
using Rhino.Geometry;
using RhinoMesh = Rhino.Geometry.Mesh;

namespace MoleHill.Rhino.Services;

// Scatter stage: generate randomized block instances across the terrain inside boundary regions.
// Reuses the object-placement helpers (terrain sampling/frame, deterministic random) from the Objects
// partial; emits GeneratedRhinoObject block instances the conduit previews and bake materialises.
internal sealed partial class TerrainBuildService
{
    private static void BuildScatterPlacements(
        TerrainBuildSnapshot snapshot,
        TerrainDefinition terrain,
        RhinoMesh mesh,
        TerrainBuildResult build,
        Func<bool>? shouldCancel)
    {
        var scatters = terrain.Objects
            .OfType<ScatterObjectDefinition>()
            .Where(item => item.IsEnabled)
            .ToList();
        if (scatters.Count == 0)
            return;

        mesh.Normals.ComputeNormals();

        foreach (var definition in scatters)
        {
            ThrowIfCancellationRequested(shouldCancel);

            void Skip(string reason)
            {
                build.ScatterSummaries.Add(new ScatterBuildSummary { DefinitionId = definition.Id, Message = reason });
            }
            var blocks = ResolveScatterBlocks(snapshot, definition, out var extentByName, out var boundsByName);
            if (blocks.Count == 0)
            {
                Skip("No enabled blocks with positive weights resolved.");
                build.Diagnostics.Add($"Scatter '{definition.Name}' skipped: no block instances were selected.");
                continue;
            }

            double totalWeight = blocks.Sum(entry => entry.Weight);
            if (totalWeight <= 0.0)
            {
                Skip("Block weights sum to zero.");
                build.Diagnostics.Add($"Scatter '{definition.Name}' skipped: block weights sum to zero.");
                continue;
            }

            // Block selection per slot. Curve + Sequence cycles the mix in order (repeating pattern);
            // everything else picks weighted-random. The same index must select the same block at
            // footprint time (edge-to-edge) and placement time, so extents and instances stay in sync.
            string SelectBlockName(int slotIndex, Guid instanceKey)
            {
                if (definition.SourceMode == ScatterSourceMode.Curve &&
                    definition.BlockOrder == ScatterBlockOrder.Sequence &&
                    blocks.Count > 1)
                {
                    int wrapped = ((slotIndex % blocks.Count) + blocks.Count) % blocks.Count;
                    return blocks[wrapped].Name;
                }

                return PickWeightedBlock(blocks, totalWeight, definition.Id, instanceKey, definition.RandomSeed);
            }

            // Sample the scatter domain into a flat list of (point, optional curve tangent).
            var samples = new List<(double X, double Y, double? Tangent)>();
            double? regionArea = null;
            var loops = new List<double[]>();
            var regions = new List<IReadOnlyList<double[]>>();
            var exclusions = new List<double[]>();
            foreach (Curve curve in TerrainBuildSnapshotResolver.ResolveCurves(snapshot, definition.Exclusions))
                if (curve.IsClosed && TryCurveToXyLoop(curve, snapshot.ModelAbsoluteTolerance, out double[] exclusion))
                    exclusions.Add(exclusion);
            if (definition.SourceMode == ScatterSourceMode.Curve)
            {
                var paths = new List<double[]>();
                foreach (Curve curve in TerrainBuildSnapshotResolver.ResolveCurves(snapshot, definition.Paths))
                {
                    if (TryCurveToXyPolyline(curve, snapshot.ModelAbsoluteTolerance, out double[] polyline))
                        paths.Add(polyline);
                }

                if (paths.Count == 0)
                {
                    Skip("No curves resolved.");
                    build.Diagnostics.Add($"Scatter '{definition.Name}' skipped: no curves were resolved.");
                    continue;
                }

                // Edge-to-edge needs each item's along-curve footprint. ResolveScatterBlocks already folds
                // in worst-case random scale + rotation/orientation so blocks never overlap; just look the
                // extent up for the block this slot will use (same selector as placement → in sync).
                Func<int, double>? itemExtent = definition.DensityMode == ScatterDensityMode.EdgeToEdge
                    ? index =>
                    {
                        string name = SelectBlockName(index, InstanceKeyFromIndex(index));
                        return extentByName.TryGetValue(name, out double e) && e > 0.0
                            ? e
                            : Math.Max(snapshot.ModelAbsoluteTolerance, snapshot.ResolvedUnitContext.FromMeters(1e-9));
                    }
                    : null;

                var request = new ScatterRequest
                {
                    Source = ScatterSourceMode.Curve,
                    Paths = paths,
                    DensityMode = definition.DensityMode,
                    Count = definition.Count,
                    Spacing = definition.Spacing,
                    EdgeGap = definition.EdgeGap,
                    JitterXy = definition.JitterXy,
                    AlongJitter = definition.AlongJitter,
                    Seed = definition.RandomSeed,
                    ShouldCancel = shouldCancel
                };

                foreach (ScatterCurvePoint point in ScatterSampler.SampleCurve(request, itemExtent))
                    samples.Add((point.X, point.Y, point.TangentRadians));
            }
            else
            {
                if (definition.UseTerrainZones)
                {
                    using var joined = new RhinoMesh();
                    // The zone's surface only. Its formation and layer solids have the same outline, and a
                    // region counts loops even/odd, so a second one emptied it: nothing was planted.
                    joined.Append(build.ZoneObjects.Where(item => item.Role == LayerRole.Zones && item.ZoneId.HasValue && definition.ZoneIds.Contains(item.ZoneId.Value))
                        .Select(item => item.Geometry).OfType<RhinoMesh>());
                    joined.Vertices.CombineIdentical(true, true);
                    foreach (Polyline border in joined.GetNakedEdges() ?? Array.Empty<Polyline>())
                    {
                        if (!border.IsClosed || border.Count < 4) continue;
                        double[] loop = new double[(border.Count - 1) * 2];
                        for (int i = 0; i < border.Count - 1; i++)
                        {
                            loop[2 * i] = border[i].X;
                            loop[2 * i + 1] = border[i].Y;
                        }
                        loops.Add(loop);
                    }
                    if (loops.Count > 0) regions.Add(loops);
                }
                else
                {
                    foreach (Curve curve in TerrainBuildSnapshotResolver.ResolveCurves(snapshot, definition.Boundaries))
                    {
                        if (curve.IsClosed && TryCurveToXyLoop(curve, snapshot.ModelAbsoluteTolerance, out double[] loop))
                        {
                            loops.Add(loop);
                            regions.Add(new[] { loop });
                        }
                    }
                }

                if (loops.Count == 0)
                {
                    Skip(definition.UseTerrainZones ? "No selected enabled zones have resolved area." : "No closed boundary curves resolved.");
                    build.Diagnostics.Add($"Scatter '{definition.Name}' skipped: no closed boundary curves were resolved.");
                    continue;
                }

                var domain = new ScatterRegionMask(regions, exclusions);
                regionArea = domain.PlanArea;
                var request = new ScatterRequest
                {
                    Boundaries = loops,
                    DomainContains = definition.UseTerrainZones ? domain.Contains : null,
                    DomainArea = definition.UseTerrainZones ? domain.PlanArea : null,
                    Pattern = definition.Pattern,
                    DensityMode = definition.DensityMode,
                    Count = definition.Count,
                    PerAreaDensity = definition.PerAreaDensity,
                    Spacing = definition.Spacing,
                    Seed = definition.RandomSeed,
                    // Make the sampler itself abortable so a superseded build doesn't hang inside a
                    // runaway sample; ThrowIfCancellationRequested below unwinds the rest.
                    ShouldCancel = shouldCancel
                };

                foreach ((double px, double py) in ScatterSampler.Sample(request))
                    samples.Add((px, py, null));
            }

            var mask = new ScatterRegionMask(regions, exclusions);
            int outside = 0, excluded = 0, setback = 0, feathered = 0, misses = 0, slopeRejected = 0, elevationRejected = 0, footprintRejected = 0;
            var blockCounts = new Dictionary<string, int>(StringComparer.Ordinal);
            var rejected = new RuntimeOverlayItem
            {
                StableId = $"scatter:{definition.Id}:rejected", Owner = new RuntimeOverlayOwner(RuntimeOverlayOwnerKind.Object, definition.Id),
                Code = "scatter.rejected", ShortLabel = "Rejected samples", Message = "Rejected scatter samples (up to 500 shown).",
                Channel = RuntimeOverlayChannel.Diagnostic
            };
            void Reject(double x, double y, string reason)
            {
                if (rejected.Primitives.Count >= 500) return;
                Point3d point = new(x, y, 0);
                if (TryResolveTerrainPoint(snapshot, mesh, point, out Point3d hit, out _, out _)) point = hit;
                rejected.Primitives.Add(RuntimeOverlayPrimitive.Dot(point, reason));
            }
            int placed = 0;
            for (int index = 0; index < samples.Count; index++)
            {
                if ((index & 63) == 0)
                    ThrowIfCancellationRequested(shouldCancel);

                (double px, double py, double? tangent) = samples[index];
                if (definition.SourceMode == ScatterSourceMode.Region)
                {
                    if (definition.UseTerrainZones && !mask.Contains(px, py)) { outside++; Reject(px, py, "Outside zone"); continue; }
                    if (mask.IsExcluded(px, py, definition.ExclusionClearance)) { excluded++; Reject(px, py, "Exclusion"); continue; }
                    double distance = definition.BoundarySetback > 0 || definition.BoundaryFeather > 0 ? mask.BoundaryDistance(px, py) : 0;
                    if (distance < definition.BoundarySetback) { setback++; Reject(px, py, "Setback"); continue; }
                    double probability = ScatterRegionMask.FeatherProbability(distance, definition.BoundarySetback, definition.BoundaryFeather);
                    if (SampleDeterministicUnit(definition.Id, InstanceKeyFromIndex(index), definition.RandomSeed, 17) >= probability)
                    { feathered++; Reject(px, py, "Feather"); continue; }
                }
                if (!TryResolveTerrainPoint(snapshot, mesh, new Point3d(px, py, 0.0), out Point3d terrainPoint, out Vector3d terrainNormal, out _))
                { misses++; Reject(px, py, "Terrain miss"); continue; }

                if (definition.SlopeFilterEnabled)
                {
                    double slopeDegrees = SlopeDegreesFromNormal(terrainNormal);
                    if (slopeDegrees < definition.SlopeMinDegrees - 1e-9 || slopeDegrees > definition.SlopeMaxDegrees + 1e-9)
                    { slopeRejected++; Reject(px, py, "Slope"); continue; }
                }

                if (definition.ElevationFilterEnabled &&
                    (terrainPoint.Z < definition.ElevationMin - 1e-9 || terrainPoint.Z > definition.ElevationMax + 1e-9))
                {
                    elevationRejected++;
                    Reject(px, py, "Elevation");
                    continue;
                }

                // Align-to-tangent (curve mode) sets the frame's X axis along the curve direction.
                Vector3d referenceX = definition.SourceMode == ScatterSourceMode.Curve &&
                                      definition.AlignToTangent && tangent.HasValue
                    ? new Vector3d(Math.Cos(tangent.Value), Math.Sin(tangent.Value), 0.0)
                    : Vector3d.XAxis;

                Vector3d up = definition.AlignToSlope ? terrainNormal : Vector3d.ZAxis;
                Plane frame;
                if (definition.AlignToSlope)
                {
                    if (!TryCreateTerrainFrame(terrainPoint, terrainNormal, referenceX, out frame))
                        frame = new Plane(terrainPoint, referenceX, Vector3d.CrossProduct(Vector3d.ZAxis, referenceX));
                }
                else
                {
                    frame = new Plane(terrainPoint, referenceX, Vector3d.CrossProduct(Vector3d.ZAxis, referenceX));
                }

                if (Math.Abs(definition.ZOffset) > 1e-9)
                    frame.Origin += frame.Normal * definition.ZOffset;

                Guid instanceKey = InstanceKeyFromIndex(index);
                string blockName = SelectBlockName(index, instanceKey);
                Transform basePlacement = Transform.PlaneToPlane(Plane.WorldXY, frame);
                Transform random = CreateRandomPlacementTransform(definition, instanceKey, frame.Origin, up);
                Transform instanceTransform = random * basePlacement;

                if (definition.SourceMode == ScatterSourceMode.Region && definition.KeepWholeBlocksInside)
                {
                    if (!boundsByName.TryGetValue(blockName, out BoundingBox bounds) || !bounds.IsValid)
                    { footprintRejected++; Reject(px, py, "Whole block"); continue; }
                    // A world-XY box around all eight transformed corners conservatively contains
                    // the full block, including off-origin bases, slope tilt and random transforms.
                    Point3d[] corners = bounds.GetCorners();
                    for (int c = 0; c < corners.Length; c++)
                        corners[c].Transform(instanceTransform);
                    var plan = new BoundingBox(corners);
                    double[] footprint = { plan.Min.X, plan.Min.Y, plan.Max.X, plan.Min.Y,
                        plan.Max.X, plan.Max.Y, plan.Min.X, plan.Max.Y };
                    if (!ScatterFootprint.IsInside(loops, footprint) ||
                        !mask.ContainsFootprint(footprint, definition.BoundarySetback, definition.ExclusionClearance))
                    { footprintRejected++; Reject(px, py, "Whole block"); continue; }
                }

                build.ScatterObjects.Add(new GeneratedRhinoObject
                {
                    Role = LayerRole.Scatter,
                    Name = definition.Name,
                    LayerPath = snapshot.LayerRoles.Path(LayerRole.Scatter),
                    InstanceDefinitionName = blockName,
                    InstanceTransform = instanceTransform,
                    ScatterDefinitionId = definition.Id
                });
                placed++;
                blockCounts.TryGetValue(blockName, out int currentCount);
                blockCounts[blockName] = currentCount + 1;
            }
            if (rejected.Primitives.Count > 0) build.RuntimeOverlays.Add(rejected);
            build.ScatterSummaries.Add(new ScatterBuildSummary
            {
                DefinitionId = definition.Id, Sampled = samples.Count, RegionArea = regionArea, OutsideRegion = outside,
                Excluded = excluded, Setback = setback, Feathered = feathered, TerrainMisses = misses,
                SlopeRejected = slopeRejected, ElevationRejected = elevationRejected,
                FootprintRejected = footprintRejected, BlockCounts = blockCounts
            });

            if (placed == 0)
                build.Diagnostics.Add($"Scatter '{definition.Name}' produced no instances (all samples fell outside the terrain or its filters).");
        }
    }

    private static List<(string Name, double Weight)> ResolveScatterBlocks(
        TerrainBuildSnapshot snapshot,
        ScatterObjectDefinition definition,
        out Dictionary<string, double> extentByName,
        out Dictionary<string, BoundingBox> blockBounds)
    {
        var weightByName = new Dictionary<string, double>(StringComparer.Ordinal);
        var boundsByName = new Dictionary<string, BoundingBox>(StringComparer.Ordinal);
        var order = new List<string>(); // first-appearance order — drives Sequence block ordering.

        void Note(string name, double weight, BoundingBox bbox)
        {
            if (string.IsNullOrWhiteSpace(name) || weight <= 0.0)
                return;

            if (!weightByName.ContainsKey(name))
                order.Add(name);

            weightByName.TryGetValue(name, out double current);
            weightByName[name] = current + weight;

            if (bbox.IsValid)
            {
                if (boundsByName.TryGetValue(name, out BoundingBox existing) && existing.IsValid)
                {
                    existing.Union(bbox);
                    boundsByName[name] = existing;
                }
                else
                {
                    boundsByName[name] = bbox;
                }
            }
        }

        void AccumulateSource(SourceReferenceSet source, double weight)
        {
            if (weight <= 0.0)
                return;

            foreach (var resolved in TerrainBuildSnapshotResolver.ResolveObjects(snapshot, source))
            {
                if (string.IsNullOrWhiteSpace(resolved.InstanceDefinitionName))
                    continue;

                Note(resolved.InstanceDefinitionName!, weight, resolved.LocalBoundingBox);
            }
        }

        if (definition.Blocks.Count > 0)
        {
            foreach (var entry in definition.Blocks)
            {
                double weight = definition.EffectiveWeight(entry);
                if (weight <= 0.0)
                    continue;

                if (!string.IsNullOrWhiteSpace(entry.BlockDefinitionName))
                {
                    // Named blocks aren't resolved as source objects, so their size comes from the
                    // snapshot's block-bounds catalog (captured on the main thread).
                    if (!snapshot.BlockDefinitionBounds.TryGetValue(entry.BlockDefinitionName!, out BoundingBox bbox))
                        continue;
                    Note(entry.BlockDefinitionName!, weight, bbox);
                }
                else
                {
                    AccumulateSource(entry.Source, weight);
                }
            }
        }
        else
        {
            AccumulateSource(definition.Sources, 1.0);
        }

        extentByName = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (string name in order)
        {
            boundsByName.TryGetValue(name, out BoundingBox bbox);
            extentByName[name] = WorstAlongExtent(bbox, definition);
        }

        blockBounds = boundsByName;
        return order.Select(name => (name, weightByName[name])).ToList();
    }

    // Worst-case along-curve footprint of a block, so edge-to-edge spacing never overlaps regardless of
    // the per-instance random scale/rotation. Folds in the maximum random scale; for align-to-tangent the
    // worst projection of the axis-aligned footprint over the yaw range, otherwise the diagonal (the
    // tangent can meet the un-aligned block at any angle).
    private static double WorstAlongExtent(BoundingBox bbox, ScatterObjectDefinition definition)
    {
        if (!bbox.IsValid)
            return 0.0;

        double dx = bbox.Max.X - bbox.Min.X;
        double dy = bbox.Max.Y - bbox.Min.Y;
        if (!(dx > 0.0) && !(dy > 0.0))
            return 0.0;

        double scaleMax = Math.Max(0.01, Math.Max(definition.RandomScaleMin, definition.RandomScaleMax));

        double extent;
        if (definition.AlignToTangent)
        {
            double a = Math.Min(definition.RandomRotationMinDegrees, definition.RandomRotationMaxDegrees);
            double b = Math.Max(definition.RandomRotationMinDegrees, definition.RandomRotationMaxDegrees);
            double best = 0.0;
            const int steps = 24;
            for (int i = 0; i <= steps; i++)
            {
                double theta = (a + (b - a) * i / steps) * Math.PI / 180.0;
                double e = (dx * Math.Abs(Math.Cos(theta))) + (dy * Math.Abs(Math.Sin(theta)));
                if (e > best)
                    best = e;
            }

            extent = best;
        }
        else
        {
            extent = Math.Sqrt((dx * dx) + (dy * dy));
        }

        return extent * scaleMax;
    }

    private static string PickWeightedBlock(
        List<(string Name, double Weight)> blocks,
        double totalWeight,
        Guid definitionId,
        Guid instanceKey,
        int seed)
    {
        if (blocks.Count == 1)
            return blocks[0].Name;

        double pick = SampleDeterministicUnit(definitionId, instanceKey, seed, 2) * totalWeight;
        double accumulated = 0.0;
        foreach (var (name, weight) in blocks)
        {
            accumulated += weight;
            if (pick <= accumulated)
                return name;
        }

        return blocks[^1].Name;
    }

    private static double SlopeDegreesFromNormal(Vector3d normal)
    {
        double horizontal = Math.Sqrt(normal.X * normal.X + normal.Y * normal.Y);
        double slopeRadians = Math.Atan2(horizontal, Math.Abs(normal.Z));
        return slopeRadians * 180.0 / Math.PI;
    }

    private static Guid InstanceKeyFromIndex(int index)
    {
        // Stable per-instance key so the deterministic random transforms reproduce between rebuilds.
        var bytes = new byte[16];
        BitConverter.TryWriteBytes(bytes.AsSpan(0, 4), index);
        return new Guid(bytes);
    }

    private static bool TryCurveToXyPolyline(Curve curve, double tolerance, out double[] polyline)
    {
        polyline = Array.Empty<double>();
        if (curve == null)
            return false;

        Polyline pl;
        if (!curve.TryGetPolyline(out pl) || !pl.IsValid || pl.Count < 2)
        {
            double length = curve.GetLength();
            double chord = Math.Max(tolerance * 10.0, Math.Max(length * 1e-12, double.Epsilon));
            int segments = Math.Clamp((int)Math.Ceiling(length / chord), 8, 1024);
            double[]? parameters = curve.DivideByCount(segments, includeEnds: true);
            if (parameters == null || parameters.Length < 2)
                return false;

            pl = new Polyline(parameters.Select(curve.PointAt));
        }

        int count = pl.Count;
        if (count < 2)
            return false;

        polyline = new double[count * 2];
        for (int i = 0; i < count; i++)
        {
            polyline[i * 2] = pl[i].X;
            polyline[i * 2 + 1] = pl[i].Y;
        }

        return true;
    }

    private static bool TryCurveToXyLoop(Curve curve, double tolerance, out double[] loop)
    {
        loop = Array.Empty<double>();
        if (curve == null)
            return false;

        Polyline polyline;
        if (!curve.TryGetPolyline(out polyline) || !polyline.IsValid || polyline.Count < 4)
        {
            double length = curve.GetLength();
            double chord = Math.Max(tolerance * 10.0, Math.Max(length * 1e-12, double.Epsilon));
            int segments = Math.Clamp((int)Math.Ceiling(length / chord), 24, 512);
            double[]? parameters = curve.DivideByCount(segments, includeEnds: true);
            if (parameters == null || parameters.Length < 4)
                return false;

            polyline = new Polyline(parameters.Select(curve.PointAt));
        }

        int count = polyline.Count;
        // Drop a duplicated closing vertex so the loop is non-repeating.
        if (count >= 2 && polyline[0].DistanceTo(polyline[count - 1]) <= Math.Max(Math.Abs(tolerance), double.Epsilon))
            count--;

        if (count < 3)
            return false;

        loop = new double[count * 2];
        for (int i = 0; i < count; i++)
        {
            loop[i * 2] = polyline[i].X;
            loop[i * 2 + 1] = polyline[i].Y;
        }

        return true;
    }
}
