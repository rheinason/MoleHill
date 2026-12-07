using MoleHill.Core.Engine;
using MoleHill.Core.Retopo;
using MoleHill.Grasshopper.Registry;
using MoleHill.Shared;
using Rhino.Geometry;

namespace MoleHill.Grasshopper.Components;

/// <summary>Field-guided quad retopology. This is a deliberate terminal Mesh route because its output is quad-dominant.</summary>
public sealed class RetopoComponent : RegistryTerrainComponent
{
    private static readonly GhComponentSpec ComponentSpec = BuildSpec();

    public RetopoComponent() : base(ComponentSpec) { }
    protected override GhComponentSpec Spec => ComponentSpec;
    protected override System.Drawing.Bitmap? Icon => MoleHillInfo.LoadIcon("MoleHill.Grasshopper.Resources.Retopo.png");
    public override Guid ComponentGuid => new("B8C9D0E1-F234-5678-9ABC-DEF012345678");

    private static GhComponentSpec BuildSpec() => new()
    {
        Name = "Retopo", Nick = "Retopo",
        Description = "Generate a field-guided quad-dominant mesh. Terminal output; it does not produce typed Terrain.",
        SubCategory = "Surface",
        Inputs = new[]
        {
            GhPort.Mesh("Mesh", "M", "Triangle mesh to retopologize."),
            GhPort.Curve("Constraints", "C", "Breaklines and boundaries to preserve."),
            GhPort.Number("Edge Length", "E", "Target quad edge length. 0 = automatic."),
            GhPort.Number("Crease Angle", "A", "Crease detection angle in degrees.", @default: 30.0),
            GhPort.Number("Wall Face Slope", "W", "Slope threshold for frozen wall faces in degrees.", @default: 70.0),
        },
        Outputs = new[]
        {
            GhPort.Mesh("Mesh", "M", "Quad-dominant retopologized mesh (terminal)."),
            GhPort.Integer("Quad Count", "Q", "Number of generated quads."),
            GhPort.Integer("Triangle Count", "T", "Number of remaining triangles."),
            GhPort.Text("Warning", "W", "Retopology warning text."),
        },
        Solve = Solve,
    };

    private static void Solve(GhSolveContext ctx)
    {
        if (!ctx.TryGetMesh(0, out var mesh)) return;
        if (!ctx.TryExtractMesh(mesh, out var extracted)) return;
        int[] faces = extracted.Faces;
        double[] vertices = extracted.Vertices;
        double edgeLength = ctx.GetNumber(2, 0.0);
        var constraints = new List<ConstraintPolyline>();
        foreach (var curve in ctx.GetCurves(1))
        {
            // Discretise like Remesh does: TryGetPolyline alone fails on any smooth curve, which dropped it unannounced.
            if (curve == null || !AdaptivePolylineBuilder.TryGetPolyline(curve, ctx.Tolerance, requireClosed: false, edgeLength, 0.0, out var polyline) || polyline.Count < 2)
            {
                ctx.Warn("Could not discretise a constraint curve. Skipping.");
                continue;
            }
            constraints.Add(RhinoGeometryConversions.ToConstraintPolyline(polyline, curve.IsClosed));
        }

        var result = QuadRemesher.Remesh(vertices, faces, constraints, new QuadRemesher.Options
        {
            EdgeLength = edgeLength,
            CreaseAngleDeg = ctx.GetNumber(3, 30.0),
            WallFaceMinSlopeDeg = ctx.GetNumber(4, 70.0),
            Tolerance = ctx.Tolerance,
            Iterations = 5,
        });
        if (!result.Success)
        {
            ctx.Warn(result.Warning ?? "Retopology failed. Output equals input mesh.");
            ctx.SetData(0, mesh); ctx.SetData(1, 0); ctx.SetData(2, mesh.Faces.Count);
            ctx.SetData(3, result.Warning ?? "Retopology failed.");
            return;
        }

        var output = new Mesh();
        for (int i = 0; i < result.Vertices.Length; i += 3)
            output.Vertices.Add(result.Vertices[i], result.Vertices[i + 1], result.Vertices[i + 2]);
        for (int i = 0; i < result.Quads.Length; i += 4)
            output.Faces.AddFace(result.Quads[i], result.Quads[i + 1], result.Quads[i + 2], result.Quads[i + 3]);
        for (int i = 0; i < result.Tris.Length; i += 3)
            output.Faces.AddFace(result.Tris[i], result.Tris[i + 1], result.Tris[i + 2]);
        MeshNormalOrientation.UnifyAndComputeNormals(output); output.Compact();
        ctx.SetData(0, output); ctx.SetData(1, result.QuadCount); ctx.SetData(2, result.TriangleCount);
        ctx.SetData(3, result.Warning ?? string.Empty);
        if (!string.IsNullOrWhiteSpace(result.Warning)) ctx.Warn(result.Warning);
    }
}
