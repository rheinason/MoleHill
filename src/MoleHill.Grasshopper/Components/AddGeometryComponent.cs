using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using MoleHill.Core.Engine;
using MoleHill.Core.Grading;
using MoleHill.Core.Processing;
using MoleHill.Grasshopper.Utilities;
using MoleHill.Grasshopper.Registry;
using MoleHill.Shared;
using MoleHill.Grasshopper.Types;
using Rhino.Geometry;

namespace MoleHill.Grasshopper.Components;

/// <summary>
/// Adds points and breaklines to an existing mesh in GH. A Terrain without a Boundary is edited in place,
/// as Rhino's Add Geometry card does, so its breaklines, outline and holes survive. A Boundary, or a bare
/// mesh, rebuilds one constrained TIN.
/// </summary>
public sealed class AddGeometryComponent : GH_Component
{
    /// <summary>Faces this steep are walls, whose vertices keep their elevation (the Rhino card's value).</summary>
    private const double WallFaceMinSlopeDeg = 70.0;

    private readonly TinEngine _engine = new();
    public AddGeometryComponent() : base("Add Geometry", "AddGeometry", "Add points and breaklines to an existing MoleHill mesh without baking.", "MoleHill", "Terrain") { }
    public override Guid ComponentGuid => new("F9012345-6789-ABCD-EF01-23456789ABCD");
    protected override System.Drawing.Bitmap? Icon => MoleHillInfo.LoadIcon("MoleHill.Grasshopper.Resources.AddGeometry.png");

    protected override void RegisterInputParams(GH_InputParamManager p)
    {
        p.AddMeshParameter("Mesh", "M", "Existing 2.5D triangle mesh. Optional when a Terrain is supplied.", GH_ParamAccess.item); p[0].Optional = true;
        p.AddPointParameter("Points", "P", "Additional survey points.", GH_ParamAccess.list); p[1].Optional = true;
        p.AddCurveParameter("Breaklines", "B", "Additional hard breakline or contour curves.", GH_ParamAccess.list); p[2].Optional = true;
        p.AddNumberParameter("Tolerance", "T", "XY tolerance; zero uses the document tolerance.", GH_ParamAccess.item, 0.0); p[3].Optional = true;
        p.AddGenericParameter("Terrain", "Tn", "Optional typed Terrain. Its breaklines, outline and holes are kept, and its metadata is carried to the Terrain output.", GH_ParamAccess.item); p[4].Optional = true;
        p.AddCurveParameter("Boundary", "D", "Optional closed boundary curves. The mesh is rebuilt to this footprint; use one to extend a Terrain.", GH_ParamAccess.list); p[5].Optional = true;
    }
    protected override void RegisterOutputParams(GH_OutputParamManager p)
    {
        p.AddMeshParameter("Mesh", "M", "Mesh including the added geometry.", GH_ParamAccess.item);
        p.AddIntegerParameter("Added Vertices", "V", "Number of unique added points and breakline stations.", GH_ParamAccess.item);
        p.AddGenericParameter("Terrain", "Tn", "Terrain-aware output when a Terrain input was supplied.", GH_ParamAccess.item);
    }

    protected override void SolveInstance(IGH_DataAccess da)
    {
        MoleHillTerrainData? sourceTerrain = null;
        IGH_Goo? terrainGoo = null;
        if (da.GetData(4, ref terrainGoo) && terrainGoo is MoleHillTerrainGoo goo && goo.Value != null)
            sourceTerrain = goo.Value;
        Mesh? mesh = null; bool hasMesh = da.GetData(0, ref mesh) && mesh != null;
        if (!hasMesh && sourceTerrain == null)
        {
            AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "Supply a Mesh or a Terrain.");
            return;
        }
        mesh ??= sourceTerrain!.Mesh.DuplicateMesh();
        var points = new List<Point3d>(); da.GetDataList(1, points);
        var curves = new List<Curve>(); da.GetDataList(2, curves);
        var boundaries = new List<Curve>(); da.GetDataList(5, boundaries);
        double tolerance = 0.0; da.GetData(3, ref tolerance);
        ModelUnitContext units = ModelUnitContext.FromDocument(Rhino.RhinoDoc.ActiveDoc);
        if (!units.IsSupported) { AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "MoleHill requires model units."); return; }
        if (tolerance <= 0) tolerance = units.AbsoluteTolerance;

        if (sourceTerrain != null && !boundaries.Any(curve => curve != null))
        {
            InsertIntoTerrain(da, sourceTerrain, mesh, points, curves, tolerance);
            return;
        }

        var allPoints = new List<Point3d>(mesh.Vertices.Count + points.Count);
        for (int i = 0; i < mesh.Vertices.Count; i++) allPoints.Add(mesh.Vertices.Point3dAt(i));
        allPoints.AddRange(points);
        var polylines = new List<double[]>();
        bool hasBoundary = false;
        int geometryIndex = 0;
        // The Terrain's own breaklines are enforced again, not only listed on the output.
        var outputBreaklines = new List<Curve>();
        foreach (Curve curve in boundaries.Concat(sourceTerrain?.Breaklines ?? Array.Empty<Curve>()).Concat(curves))
        {
            int currentIndex = geometryIndex++;
            if (curve == null) continue;
            if (!TryTessellate(curve, tolerance, out Polyline polyline))
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, TessellationWarning);
                continue;
            }
            if (currentIndex >= boundaries.Count) outputBreaklines.Add(curve.DuplicateCurve());
            var flat = new double[polyline.Count * 3];
            for (int i = 0; i < polyline.Count; i++) { flat[i * 3] = polyline[i].X; flat[i * 3 + 1] = polyline[i].Y; flat[i * 3 + 2] = polyline[i].Z; }
            if (currentIndex < boundaries.Count && curve.IsClosed) hasBoundary = true;
            polylines.Add(flat);
        }
        double[] xyz = new double[allPoints.Count * 3];
        for (int i = 0; i < allPoints.Count; i++) { xyz[i * 3] = allPoints[i].X; xyz[i * 3 + 1] = allPoints[i].Y; xyz[i * 3 + 2] = allPoints[i].Z; }
        PointCloudProcessor.MergedData merged = PointCloudProcessor.Merge(xyz, allPoints.Count, BreaklineDiscretizer.Process(polylines), tolerance);
        if (merged.VertexCount < 3) { AddRuntimeMessage(GH_RuntimeMessageLevel.Error, "Added geometry leaves fewer than three unique points."); return; }
        TinResult? result = _engine.Build(merged.XyCoords, merged.ZValues, merged.Segments, QualitySettings.None, out string? error, useConvexHull: !hasBoundary, boundaryPeelSettings: BoundaryTrianglePeelSettings.Disabled);
        if (result == null) { AddRuntimeMessage(GH_RuntimeMessageLevel.Error, error ?? "Add Geometry triangulation failed."); return; }
        Mesh output = RhinoGeometryConversions.ToRhinoMesh(result);
        da.SetData(0, output);
        da.SetData(1, Math.Max(0, merged.VertexCount - mesh.Vertices.Count));
        if (sourceTerrain != null)
        {
            da.SetData(2, new MoleHillTerrainGoo(WithGeometry(sourceTerrain, output, outputBreaklines)));
        }
    }

    private const string TessellationWarning = "Could not tessellate a breakline; skipped.";

    private void InsertIntoTerrain(
        IGH_DataAccess da, MoleHillTerrainData terrain, Mesh mesh, List<Point3d> points, List<Curve> curves, double tolerance)
    {
        var added = new List<Curve>();
        var lines = new List<ConstraintPolyline>();
        foreach (Curve curve in curves.Where(curve => curve != null))
        {
            if (!TryTessellate(curve, tolerance, out Polyline polyline))
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, TessellationWarning);
                continue;
            }

            lines.Add(RhinoGeometryConversions.ToConstraintPolyline(polyline, curve.IsClosed));
            added.Add(curve.DuplicateCurve());
        }

        if (!TryInsert(mesh, terrain.Breaklines, points, lines, tolerance, out Mesh? output, out int addedVertices, out int outside, out string? error))
        {
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error,
                $"Could not add the geometry to this Terrain: {error}. Supply a Boundary to rebuild the terrain instead.");
            return;
        }

        if (outside > 0)
        {
            AddRuntimeMessage(GH_RuntimeMessageLevel.Warning,
                $"{outside} added point(s) lie outside the Terrain and were ignored. Supply a Boundary to extend it.");
        }

        da.SetData(0, output);
        da.SetData(1, addedVertices);
        da.SetData(2, new MoleHillTerrainGoo(WithGeometry(terrain, output!, terrain.Breaklines.Concat(added))));
    }

    /// <summary>Inserts points and lines into the faces they land in; every other face is left as it was.</summary>
    internal static bool TryInsert(
        Mesh mesh,
        IReadOnlyList<Curve> existingBreaklines,
        IReadOnlyList<Point3d> points,
        IReadOnlyList<ConstraintPolyline> lines,
        double tolerance,
        out Mesh? output,
        out int addedVertices,
        out int pointsOutside,
        out string? error)
    {
        output = null;
        addedVertices = 0;
        pointsOutside = 0;
        if (!RhinoGeometryConversions.TryExtractMeshData(
                mesh, out double[] vertices, out int vertexCount, out int[] faces, out int faceCount, out error))
        {
            return false;
        }

        var existing = new List<ConstraintPolyline>();
        foreach (Curve curve in existingBreaklines)
        {
            if (TryTessellate(curve, tolerance, out Polyline polyline))
                existing.Add(RhinoGeometryConversions.ToConstraintPolyline(polyline, curve.IsClosed));
        }

        double[] pointXyz = points.SelectMany(point => new[] { point.X, point.Y, point.Z }).ToArray();
        if (!TerrainDetailInserter.TryInsert(
                vertices, vertexCount, faces, faceCount, pointXyz, lines, existing, Array.Empty<ConstraintPolyline>(),
                tolerance, tolerance, WallFaceMinSlopeDeg, out TerrainDetailInserter.Result? inserted, out error))
        {
            return false;
        }

        output = RhinoGeometryConversions.BuildMesh(inserted!.Vertices, inserted.VertexCount, inserted.Faces, inserted.FaceCount);
        addedVertices = Math.Max(0, inserted.VertexCount - vertexCount);
        pointsOutside = inserted.PointsOutsideTerrain;
        return true;
    }

    private static bool TryTessellate(Curve curve, double tolerance, out Polyline polyline)
    {
        if (curve.TryGetPolyline(out polyline))
            return polyline.Count >= 2;

        using Curve? tessellated = curve.ToPolyline(tolerance, Math.PI / 36.0, 0.0, 0.0);
        return tessellated != null && tessellated.TryGetPolyline(out polyline) && polyline.Count >= 2;
    }

    private static MoleHillTerrainData WithGeometry(MoleHillTerrainData source, Mesh mesh, IEnumerable<Curve> breaklines) =>
        new(mesh, breaklines, source.Regions, source.Name, source.Key, source.Revision, source.Diagnostics,
            source.UnitSystem, source.MetersPerModelUnit, source.LocalToWorld, source.HasProjectBaseTransform);
}
