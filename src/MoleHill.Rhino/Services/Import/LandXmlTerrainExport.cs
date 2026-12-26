using MoleHill.Core.Interop;
using MoleHill.Interop;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

/// <summary>Projects one completed terrain snapshot into metre-based LandXML geometry.</summary>
internal static class LandXmlTerrainExport
{
    internal static TinSurfaceData Create(TerrainInteropSnapshot snapshot)
    {
        var surface = new TinSurfaceData
        {
            Name = snapshot.Name,
            // Core carries no version of its own; the plug-in does.
            ApplicationVersion = typeof(LandXmlTerrainExport).Assembly.GetName().Version?.ToString(3),
            CoordinateDescription = snapshot.HasProjectBaseTransform
                ? "Project base applied. Northing, easting, elevation in metres."
                : "Model coordinates. Northing, easting, elevation in metres."
        };
        TinSurfaceVertex ConvertPoint(Point3d point)
        {
            point.Transform(snapshot.LocalToWorld);
            double scale = snapshot.MetersPerModelUnit;
            return new(point.X * scale, point.Y * scale, point.Z * scale);
        }

        var mesh = snapshot.Mesh;
        for (int i = 0; i < mesh.Vertices.Count; i++)
        {
            var p = ConvertPoint(mesh.Vertices.Point3dAt(i));
            surface.Points.Add(new(i + 1, p.X, p.Y, p.Z));
        }
        foreach (var face in mesh.Faces)
        {
            surface.Triangles.Add(new(face.A + 1, face.B + 1, face.C + 1));
            if (face.IsQuad)
                surface.Triangles.Add(new(face.A + 1, face.C + 1, face.D + 1));
        }

        foreach (var curve in snapshot.Breaklines)
        {
            if (curve.TryGetPolyline(out var line) && line.Count >= 2)
                surface.Breaklines.Add(new(null, "Terrain breakline", "standard", true,
                    line.Select(ConvertPoint).ToArray()));
        }

        foreach (var zone in snapshot.Regions.Where(region => region.IsEnabled))
        {
            int part = 0;
            foreach (var curve in zone.Boundaries)
            {
                if (!curve.TryGetPolyline(out var ring) || !ring.IsClosed || ring.Count < 4)
                    continue;
                string name = zone.Boundaries.Count == 1 ? zone.Name : $"{zone.Name} ({++part})";
                string description = $"Zone {zone.StackIndex + 1}: {zone.Name}";
                if (!string.IsNullOrWhiteSpace(zone.MaterialName))
                    description += $", material: {zone.MaterialName}";
                if (!string.IsNullOrWhiteSpace(zone.LayerName))
                    description += $", layer: {zone.LayerName}";
                // The snapshot's constant Z is a priority value, not a surveyed height.
                surface.Zones.Add(new(name, description, null, false,
                    ring.Select(p => ConvertPoint(p) with { Z = 0 }).ToArray()));
            }
        }
        return surface;
    }
}
