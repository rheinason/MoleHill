using MoleHill.Core.Engine;
using MoleHill.Grasshopper.Components;
using MoleHill.Shared;
using Rhino.Geometry;
using Xunit;

namespace MoleHill.Grasshopper.Tests;

public sealed class AddGeometryComponentTests
{
    [Fact]
    public void Inputs_TerrainOnlyWiring_MeshIsOptional()
    {
        Assert.True(new AddGeometryComponent().Params.Input[0].Optional);
    }

    [RhinoNativeFact]
    public void TryInsert_PointBesideNonDelaunayRidge_KeepsTheRidge()
    {
        // The long diagonal is the ridge; a Delaunay rebuild would take the short one across it.
        var mesh = new Mesh();
        mesh.Vertices.Add(0.0, 0.0, 5.0);
        mesh.Vertices.Add(10.0, -2.0, 0.0);
        mesh.Vertices.Add(20.0, 0.0, 5.0);
        mesh.Vertices.Add(10.0, 2.0, 0.0);
        mesh.Faces.AddFace(0, 1, 2);
        mesh.Faces.AddFace(0, 2, 3);
        var ridge = new LineCurve(new Point3d(0.0, 0.0, 5.0), new Point3d(20.0, 0.0, 5.0));

        Assert.True(AddGeometryComponent.TryInsert(
            mesh, new Curve[] { ridge }, new[] { new Point3d(10.0, 1.0, 2.0) }, Array.Empty<ConstraintPolyline>(), 0.001,
            out Mesh? output, out int added, out int outside, out string? error), error);

        Assert.Equal(1, added);
        Assert.Equal(0, outside);
        Assert.Equal(40.0, PlanArea(output!), 6);
        for (double x = 1.0; x < 20.0; x += 1.0)
            Assert.Equal(5.0, HeightAt(output!, x, 0.0), 6);
        Assert.Equal(2.0, HeightAt(output!, 10.0, 1.0), 6);
    }

    [RhinoNativeFact]
    public void TryInsert_LShapeWithCourtyard_KeepsFootprintAndHole()
    {
        Mesh mesh = LShapeWithCourtyard();
        double area = PlanArea(mesh);
        // Crosses the L's open corner and the courtyard: only the parts on the terrain may be used.
        ConstraintPolyline line = Line(new Point3d(1.0, 7.0, 3.0), new Point3d(29.0, 8.0, 3.0));

        Assert.True(AddGeometryComponent.TryInsert(
            mesh, Array.Empty<Curve>(),
            new[] { new Point3d(2.2, 21.3, 1.0), new Point3d(25.0, 25.0, 1.0), new Point3d(7.5, 7.4, 1.0) },
            new[] { line }, 0.001,
            out Mesh? output, out _, out int outside, out string? error), error);

        Assert.Equal(2, outside);
        Assert.Equal(area, PlanArea(output!), 6);
        Assert.Equal(-1.0, HeightAt(output!, 25.0, 25.0));
        Assert.Equal(-1.0, HeightAt(output!, 7.5, 6.5));
        Assert.Equal(1.0, HeightAt(output!, 2.2, 21.3), 6);
        Assert.Equal(3.0, HeightAt(output!, 15.0, 7.5), 6);
        Assert.Equal(2, output!.GetNakedEdges().Length);
    }

    [RhinoNativeFact]
    public void TryInsert_ClosedBreakline_IsEnforcedOnEverySide()
    {
        var square = new Polyline(new[]
        {
            new Point3d(11.0, 1.0, 4.0), new Point3d(19.0, 1.0, 4.0), new Point3d(19.0, 9.0, 4.0),
            new Point3d(11.0, 9.0, 4.0), new Point3d(11.0, 1.0, 4.0)
        });

        Assert.True(AddGeometryComponent.TryInsert(
            LShapeWithCourtyard(), Array.Empty<Curve>(), Array.Empty<Point3d>(),
            new[] { RhinoGeometryConversions.ToConstraintPolyline(square, isClosed: true) }, 0.001,
            out Mesh? output, out _, out _, out string? error), error);

        Assert.Equal(2, output!.GetNakedEdges().Length);
        foreach (Line side in square.GetSegments())
        {
            for (double t = 0.05; t < 1.0; t += 0.1)
                Assert.Equal(4.0, HeightAt(output!, side.PointAt(t).X, side.PointAt(t).Y), 6);
        }
    }

    /// <summary>A 30 x 30 grid of 5 m cells without its far quarter, and with one cell cut out as a courtyard.</summary>
    private static Mesh LShapeWithCourtyard()
    {
        var mesh = new Mesh();
        for (int y = 0; y <= 6; y++)
        {
            for (int x = 0; x <= 6; x++)
                mesh.Vertices.Add(x * 5.0, y * 5.0, 0.0);
        }

        for (int y = 0; y < 6; y++)
        {
            for (int x = 0; x < 6; x++)
            {
                if ((x >= 3 && y >= 3) || (x == 1 && y == 1))
                    continue;
                int corner = (y * 7) + x;
                mesh.Faces.AddFace(corner, corner + 1, corner + 8);
                mesh.Faces.AddFace(corner, corner + 8, corner + 7);
            }
        }

        mesh.Vertices.CullUnused();
        return mesh;
    }

    private static ConstraintPolyline Line(Point3d from, Point3d to) =>
        RhinoGeometryConversions.ToConstraintPolyline(new Polyline(new[] { from, to }), isClosed: false);

    private static double PlanArea(Mesh mesh)
    {
        double area = 0.0;
        foreach (MeshFace face in mesh.Faces)
        {
            Point3d a = mesh.Vertices.Point3dAt(face.A), b = mesh.Vertices.Point3dAt(face.B), c = mesh.Vertices.Point3dAt(face.C);
            area += Math.Abs(((b.X - a.X) * (c.Y - a.Y)) - ((c.X - a.X) * (b.Y - a.Y))) * 0.5;
        }

        return area;
    }

    /// <summary>Surface height at a plan position, or -1 where there is no terrain. Not a mesh ray: a ray
    /// exactly through an edge or vertex can miss, and that is where breaklines lie.</summary>
    private static double HeightAt(Mesh mesh, double x, double y)
    {
        const double slack = 1e-7;
        foreach (MeshFace face in mesh.Faces)
        {
            Point3d a = mesh.Vertices.Point3dAt(face.A), b = mesh.Vertices.Point3dAt(face.B), c = mesh.Vertices.Point3dAt(face.C);
            double twiceArea = ((b.X - a.X) * (c.Y - a.Y)) - ((c.X - a.X) * (b.Y - a.Y));
            double u = (((x - a.X) * (c.Y - a.Y)) - ((c.X - a.X) * (y - a.Y))) / twiceArea;
            double v = (((b.X - a.X) * (y - a.Y)) - ((x - a.X) * (b.Y - a.Y))) / twiceArea;
            if (u >= -slack && v >= -slack && u + v <= 1.0 + slack)
                return a.Z + (u * (b.Z - a.Z)) + (v * (c.Z - a.Z));
        }

        return -1.0;
    }
}
