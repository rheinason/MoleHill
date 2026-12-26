using MoleHill.Core.Interop;
using MoleHill.Interop;
using MoleHill.Rhino.Services;
using Rhino.Geometry;
using Xunit;

namespace MoleHill.Rhino.Tests;

public sealed class LandXmlTerrainExportTests
{
    [RhinoNativeFact]
    public void Create_RotatedMillimetreProject_TransformsMeshLinesAndZoneTogether()
    {
        var mesh = new Mesh();
        mesh.Vertices.UseDoublePrecisionVertices = true;
        var a = new Point3d(123456.789, 2000, 3000);
        var b = a + new Vector3d(1000, 0, 0);
        var c = b + new Vector3d(0, 1000, 0);
        var d = a + new Vector3d(0, 1000, 0);
        foreach (var point in new[] { a, b, c, d })
            mesh.Vertices.Add(point);
        mesh.Faces.AddFace(0, 1, 2, 3);
        using var snapshot = new TerrainInteropSnapshot
        {
            Mesh = mesh,
            HasProjectBaseTransform = true,
            LocalToWorld = Transform.Translation(213000000, 889000000, 15000) *
                Transform.Rotation(Math.PI / 2, Vector3d.ZAxis, Point3d.Origin),
            MetersPerModelUnit = 0.001,
            Breaklines = new[] { new PolylineCurve(new[] { a, b }) },
            Regions = new[]
            {
                new TerrainInteropRegion { Name = "Soft & green", MaterialName = "Grass",
                    Boundaries = new[] { new PolylineCurve(new[] { a, b, c, d, a }) } },
                new TerrainInteropRegion { IsEnabled = false,
                    Boundaries = new[] { new PolylineCurve(new[] { a, b, c, a }) } }
            }
        };
        var surface = LandXmlCodec.Read(LandXmlCodec.Write(LandXmlTerrainExport.Create(snapshot)));
        Assert.Equal(2, surface.Triangles.Count);
        var p = surface.Points[0];
        Assert.Equal(212998, p.X, 8);
        Assert.Equal(889123.456789, p.Y, 8);
        Assert.Equal(18, p.Z, 8);
        Assert.Equal(new TinSurfaceVertex(p.X, p.Y, p.Z), Assert.Single(surface.Breaklines).Vertices[0]);
        var zone = Assert.Single(surface.Zones);
        Assert.Equal("Soft & green", zone.Name);
        Assert.Contains("Grass", zone.Description);
        Assert.Equal(new TinSurfaceVertex(p.X, p.Y, 0), zone.Vertices[0]);
        Assert.Single(surface.Boundaries);
    }
}
