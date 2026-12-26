using MoleHill.Rhino.Model;
using Rhino;
using Rhino.Geometry;
using RhinoMesh = Rhino.Geometry.Mesh;

namespace MoleHill.Rhino.Services;

// Sections: the build-up layers under each zone the cut crosses, drawn as bands below the finished profile.
internal static partial class TerrainAnalysisAnnotationBuilder
{
    /// <summary>One build-up layer's band along one piece of a zone's profile: its top and bottom elevation at
    /// each station, the finished surface minus the layers above it.</summary>
    private sealed record SectionBuildUpBand(
        BuildUpLayer Layer,
        string ZoneName,
        IReadOnlyList<(double Station, double Top, double Bottom)> Points);

    /// <summary>
    /// Cuts every zone mesh that has a build-up along the section line, as the terrain was cut, and stacks its
    /// layers under the cut. Thickness is vertical, so each band is the profile moved down, and where two
    /// zones meet each band ends in a vertical step at the seam. Empty when no zone has a build-up.
    /// </summary>
    private static IReadOnlyList<SectionBuildUpBand> SliceBuildUpBands(
        TerrainBuildSnapshot snapshot,
        TerrainBuildResult build,
        SectionCutGeometry cut,
        double tolerance)
    {
        if (snapshot.BuildUps.Count == 0)
            return Array.Empty<SectionBuildUpBand>();

        var zones = snapshot.Terrain.Zones.ToDictionary(zone => zone.ZoneId);
        var bands = new List<SectionBuildUpBand>();
        foreach (GeneratedRhinoObject output in build.ZoneObjects)
        {
            if (output.Role != LayerRole.Zones || output.Geometry is not RhinoMesh mesh ||
                output.ZoneId is not Guid zoneId || !zones.TryGetValue(zoneId, out CollageZoneDefinition? zone) ||
                snapshot.ResolveBuildUp(zone) is not { } buildUp ||
                cut.Slice(mesh, tolerance) is not { } slice)
            {
                continue;
            }

            foreach (TerrainSectionSegment segment in slice.Segments.Where(segment => segment.Vertices.Count >= 2))
            {
                double depth = 0.0;
                foreach (BuildUpLayer layer in buildUp.Layers)
                {
                    double thickness = layer.EffectiveThickness;
                    if (thickness <= 0.0)
                        continue;

                    double top = depth;
                    double bottom = depth + thickness;
                    bands.Add(new SectionBuildUpBand(
                        layer,
                        zone.Name,
                        segment.Vertices
                            .Select(vertex => (vertex.Station, vertex.World.Z - top, vertex.World.Z - bottom))
                            .ToList()));
                    depth = bottom;
                }
            }
        }

        return bands;
    }

    private static int EmitBuildUpBands(
        TerrainSectionAnnotationDefinitionBase analysis,
        TerrainBuildResult build,
        IReadOnlyList<SectionBuildUpBand> bands,
        Plane cellPlane,
        double horizontalScale,
        double verticalScale,
        double baseElevation,
        double textHeight,
        LayerRoleTable? layerRoles,
        HatchPatternSnapshot hatchPatterns,
        string sectionLabel,
        double tolerance)
    {
        int emitted = 0;
        foreach (SectionBuildUpBand band in bands)
        {
            var loop = new List<Point3d>(band.Points.Count * 2 + 1);
            foreach ((double station, double top, _) in band.Points)
                AppendDistinct(loop, SectionLayoutHelper.ProjectToInsertionPlane(cellPlane, station, top, horizontalScale, verticalScale, baseElevation), tolerance);
            for (int i = band.Points.Count - 1; i >= 0; i--)
            {
                (double station, _, double bottom) = band.Points[i];
                AppendDistinct(loop, SectionLayoutHelper.ProjectToInsertionPlane(cellPlane, station, bottom, horizontalScale, verticalScale, baseElevation), tolerance);
            }

            emitted += EmitBuildUpFill(
                analysis, build, band.Layer, loop, band.Layer.EffectiveThickness * verticalScale, textHeight,
                layerRoles, hatchPatterns, $"{sectionLabel} {band.ZoneName} {band.Layer.Name}", tolerance);
        }

        return emitted;
    }

    /// <summary>
    /// One closed piece of a build-up layer as a drawing shows it: its hatch, and an outline in the
    /// Build-ups layer's own colour. Without the outline a line pattern has no edge, and a thin layer was a
    /// few loose strokes that belonged to nothing.
    /// </summary>
    /// <param name="depth">How deep the piece is on the drawing, which caps the pattern's spacing.</param>
    private static int EmitBuildUpFill(
        TerrainSectionAnnotationDefinitionBase analysis,
        TerrainBuildResult build,
        BuildUpLayer layer,
        List<Point3d> loop,
        double depth,
        double textHeight,
        LayerRoleTable? layerRoles,
        HatchPatternSnapshot hatchPatterns,
        string name,
        double tolerance)
    {
        if (loop.Count < 3)
            return 0;

        if (loop[0].DistanceTo(loop[^1]) > 0.0)
            loop.Add(loop[0]);

        int emitted = 0;
        string layerPath = Roles(layerRoles).Path(LayerRole.SectionsBuildUps);
        var outline = new PolylineCurve(loop);
        string? pattern = layer.SectionHatchPatternName;
        Hatch[] hatches = Hatch.Create(
            outline,
            Math.Max(hatchPatterns.ResolveIndex(pattern, HatchPatternService.SolidPatternName), 0),
            0.0,
            Math.Max(hatchPatterns.ResolveScaleForDepth(pattern, HatchPatternService.SolidPatternName, textHeight, depth), RhinoMath.ZeroTolerance),
            Math.Max(tolerance, RhinoMath.ZeroTolerance)) ?? Array.Empty<Hatch>();
        foreach (Hatch hatch in hatches.Where(hatch => hatch != null))
        {
            build.AuxiliaryObjects.Add(new GeneratedRhinoObject
            {
                Role = LayerRole.SectionsBuildUps,
                Geometry = hatch,
                Name = name,
                AnalysisId = analysis.Id,
                ColorArgb = layer.SectionColorArgb,
                LayerPath = layerPath,
                DisplayOrder = SectionDisplayOrder.BuildUp
            });
            emitted++;
        }

        build.AuxiliaryObjects.Add(new GeneratedRhinoObject
        {
            Role = LayerRole.SectionsBuildUps,
            Geometry = outline,
            Name = $"{name} outline",
            AnalysisId = analysis.Id,
            AppearanceSource = GeneratedAppearanceSource.Layer,
            LayerPath = layerPath,
            DisplayOrder = SectionDisplayOrder.BuildUpOutline
        });
        return emitted + 1;
    }

    /// <summary>
    /// The build-up layers a section's key names, in the order they are drawn. Layers that look the same and
    /// have the same name (a sub-base two build-ups share) are one row, whatever their thicknesses.
    /// </summary>
    internal static IReadOnlyList<BuildUpLayer> DescribeBuildUpKey(IEnumerable<BuildUpLayer> layers) =>
        layers
            .DistinctBy(layer => (
                layer.Name.Trim().ToUpperInvariant(),
                layer.SectionColorArgb,
                HatchPatternService.ResolvePatternName(layer.SectionHatchPatternName, HatchPatternService.SolidPatternName).ToUpperInvariant()))
            .ToList();

    /// <summary>Places the build-up rows beside the key's line samples. Measured and drawn from here alike, so
    /// the room left under a section is the room its key takes.</summary>
    private static (IReadOnlyList<SectionKeyLayout.Place> Places, int Rows) ArrangeBuildUpKey(
        TerrainSectionAnnotationDefinitionBase analysis,
        IReadOnlyList<SectionTerrainProfile> profiles,
        TerrainSectionResult? existingGround,
        IReadOnlyList<SectionBuildUpBand> bands,
        double horizontalScale,
        double textHeight) =>
        SectionKeyLayout.Arrange(
            DescribeProfileKey(analysis, DescribeProfiles(profiles, existingGround), existingGround != null)
                .Select(entry => entry.Text).ToList(),
            DescribeBuildUpKey(bands.Select(band => band.Layer)).Select(layer => layer.Name).ToList(),
            profiles.Max(profile => profile.Slice.TotalStationLength) * horizontalScale / textHeight);

    /// <summary>The key's build-up rows: a box filled as the layer is, then the layer's name.</summary>
    private static int EmitBuildUpKey(
        TerrainSectionAnnotationDefinitionBase analysis,
        TerrainBuildResult build,
        IReadOnlyList<SectionBuildUpBand> bands,
        IReadOnlyList<SectionKeyLayout.Place> places,
        Plane cellPlane,
        double horizontalScale,
        double verticalScale,
        double baseElevation,
        double firstRowElevation,
        double rowStep,
        double textHeight,
        LayerRoleTable? layerRoles,
        HatchPatternSnapshot hatchPatterns,
        string sectionLabel,
        double tolerance)
    {
        double perStationUnit = 1.0 / Math.Max(horizontalScale, double.Epsilon);
        double perElevationUnit = 1.0 / Math.Max(verticalScale, double.Epsilon);
        double halfBox = 0.5 * textHeight * perElevationUnit;
        int emitted = 0;
        IReadOnlyList<BuildUpLayer> layers = DescribeBuildUpKey(bands.Select(band => band.Layer));
        for (int i = 0; i < layers.Count; i++)
        {
            BuildUpLayer layer = layers[i];
            double elevation = firstRowElevation - (places[i].Row * rowStep);
            double left = places[i].Offset * textHeight * perStationUnit;
            Point3d Corner(double station, double height) => SectionLayoutHelper.ProjectToInsertionPlane(
                cellPlane, station, height, horizontalScale, verticalScale, baseElevation);
            double right = left + (2.0 * textHeight * perStationUnit);
            var box = new List<Point3d>
            {
                Corner(left, elevation - halfBox),
                Corner(right, elevation - halfBox),
                Corner(right, elevation + halfBox),
                Corner(left, elevation + halfBox)
            };
            emitted += EmitBuildUpFill(
                analysis, build, layer, box, textHeight, textHeight, layerRoles, hatchPatterns,
                $"{sectionLabel} key {layer.Name}", tolerance);

            var label = SectionLayoutHelper.BuildLabel(
                cellPlane,
                left + (SectionKeyLayout.TextOffset * textHeight * perStationUnit),
                elevation,
                horizontalScale,
                verticalScale,
                baseElevation,
                layer.Name,
                textHeight,
                TextJustification.MiddleLeft);
            build.AuxiliaryObjects.Add(BuildTextObject(analysis, label, layerRoles, $"{sectionLabel} key {layer.Name} label", LayerRole.SectionsLabels));
            emitted++;
        }

        return emitted;
    }
}
