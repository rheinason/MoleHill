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
        string layerPath = Roles(layerRoles).Path(LayerRole.SectionsBuildUps);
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

            if (loop.Count < 3)
                continue;

            loop.Add(loop[0]);
            string? pattern = band.Layer.SectionHatchPatternName;
            Hatch[]? hatches = Hatch.Create(
                new PolylineCurve(loop),
                Math.Max(hatchPatterns.ResolveIndex(pattern, HatchPatternService.SolidPatternName), 0),
                0.0,
                Math.Max(hatchPatterns.ResolveScale(pattern, HatchPatternService.SolidPatternName, 0.0, textHeight), RhinoMath.ZeroTolerance),
                Math.Max(tolerance, RhinoMath.ZeroTolerance));
            if (hatches == null)
                continue;

            foreach (Hatch hatch in hatches.Where(hatch => hatch != null))
            {
                build.AuxiliaryObjects.Add(new GeneratedRhinoObject
                {
                    Role = LayerRole.SectionsBuildUps,
                    Geometry = hatch,
                    Name = $"{sectionLabel} {band.ZoneName} {band.Layer.Name}",
                    AnalysisId = analysis.Id,
                    ColorArgb = band.Layer.SectionColorArgb,
                    LayerPath = layerPath,
                    DisplayOrder = SectionDisplayOrder.Grid
                });
                emitted++;
            }
        }

        return emitted;
    }
}
