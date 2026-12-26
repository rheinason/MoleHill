using MoleHill.Core.Engine;
using MoleHill.Rhino.Model;
using MoleHill.Shared;
using Rhino;
using RhinoMesh = Rhino.Geometry.Mesh;

namespace MoleHill.Rhino.Services;

// Build-up layers as closed solids, for the terrains that ask for them (TerrainDefinition.ShowLayerSolids).
internal sealed partial class TerrainBuildService
{
    /// <summary>Solids are shaded flat across sharper folds than this, so their sides stay crisp.</summary>
    private const double LayerSolidCreaseDegrees = 30.0;

    /// <summary>
    /// Adds one closed solid per build-up layer and separate piece of the zone. Rhino fills only closed
    /// objects where it cuts them, so these are what its clipping sections and drawings can show of a build-up.
    /// </summary>
    /// <param name="insertAt">Where the zone's output starts. The top layer's upper face is the finished
    /// surface itself, and of two faces in one place the later drawn shows: the solids go before the zone's
    /// mesh so the zone keeps its own colour and material.</param>
    private static void AddLayerSolids(
        TerrainBuildSnapshot snapshot,
        CollageZoneDefinition zone,
        BuildUpDefinition buildUp,
        RhinoMesh surface,
        TerrainBuildResult build,
        int insertAt)
    {
        if (!RhinoGeometryConversions.TryExtractMesh(surface, out IndexedTriMesh extracted, out string? error))
        {
            build.Diagnostics.Add($"Zone '{zone.Name}': layer solids were not built. {error}");
            return;
        }

        IReadOnlyList<VerticalSlab> pieces = VerticalSlab.FromSurface(extracted);
        double depth = 0.0;
        foreach (BuildUpLayer layer in buildUp.Layers)
        {
            double thickness = layer.EffectiveThickness;
            if (thickness <= 0.0)
                continue;

            var fill = new GeneratedSectionFill(
                layer.SectionHatchPatternName,
                snapshot.HatchPatterns.ResolveScaleForLayer(layer.SectionHatchPatternName, HatchPatternService.SolidPatternName, thickness),
                layer.SectionColorArgb);
            foreach (VerticalSlab piece in pieces)
            {
                IndexedTriMesh solid = piece.Build(depth, depth + thickness);
                using RhinoMesh welded = RhinoGeometryConversions.BuildMesh(solid.Vertices, solid.VertexCount, solid.Faces, solid.FaceCount);

                // Unwelded on a copy: the built mesh carries its extracted arrays, which must keep matching it.
                RhinoMesh geometry = welded.DuplicateMesh();
                geometry.Unweld(RhinoMath.ToRadians(LayerSolidCreaseDegrees), modifyNormals: true);
                build.ZoneObjects.Insert(insertAt++, new GeneratedRhinoObject
                {
                    Role = LayerRole.ZoneLayerSolids,
                    ZoneId = zone.ZoneId,
                    Geometry = geometry,
                    Name = $"{zone.Name} {layer.Name}",
                    ColorArgb = layer.SectionColorArgb,
                    LayerPath = snapshot.LayerRoles.Path(LayerRole.ZoneLayerSolids, LayerSolidPath(buildUp, layer)),
                    MaterialName = string.IsNullOrWhiteSpace(layer.MaterialName) ? null : layer.MaterialName!.Trim(),
                    SectionFill = fill
                });
            }

            depth += thickness;
        }
    }

    /// <summary>The build-up's name, then the layer's: one Rhino layer per layer of ground, whichever zones use
    /// it. A <c>::</c> typed in a name would nest it, so it becomes a single colon.</summary>
    internal static string LayerSolidPath(BuildUpDefinition buildUp, BuildUpLayer layer)
    {
        static string Segment(string? name, string fallback)
        {
            string cleaned = (name ?? string.Empty).Trim();
            while (cleaned.Contains("::", StringComparison.Ordinal))
                cleaned = cleaned.Replace("::", ":", StringComparison.Ordinal);
            cleaned = cleaned.Trim(':', ' ');
            return cleaned.Length == 0 ? fallback : cleaned;
        }

        return $"{Segment(buildUp.Name, "Build-up")}::{Segment(layer.Name, "Layer")}";
    }
}
