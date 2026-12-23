using System.Drawing;
using MoleHill.Core.Scan;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

/// <summary>Converts validated Core shells before document mutation; writes building context and evidence.</summary>
internal static partial class ScanToTerrainCommandService
{
    private static IReadOnlyList<double[]> ReadFootprintHints(RhinoDoc doc, Guid layerId)
    {
        var outlines = new List<double[]>();
        Layer? layer = doc.Layers.FindId(layerId);
        if (layer == null || layer.IsDeleted) return outlines;
        foreach (RhinoObject obj in doc.Objects.FindByLayer(layer) ?? Array.Empty<RhinoObject>())
        {
            if (obj.Geometry is not Curve curve || !curve.TryGetPolyline(out Polyline loop) ||
                !loop.IsClosed || loop.Count < 4) continue;
            var xy = new double[(loop.Count - 1) * 2];
            for (int i = 0; i < loop.Count - 1; i++)
            {
                xy[2 * i] = loop[i].X;
                xy[2 * i + 1] = loop[i].Y;
            }
            outlines.Add(xy);
        }
        return outlines;
    }

    /// <summary>One closed solid per building, in order; null where Rhino could not close one, which is then kept as its mesh.</summary>
    private static List<Brep?> BuildBuildingSolids(RhinoDoc doc, ScanBuildings.Result? buildings)
    {
        var result = new List<Brep?>();
        bool cancelled = false;
        void OnEscape(object? sender, EventArgs args) => cancelled = true;
        RhinoApp.EscapeKeyPressed += OnEscape;
        try
        {
            if (buildings == null)
                return result;
            foreach (ScanBuildings.Building building in buildings.Buildings)
            {
                RhinoApp.SetCommandPrompt($"Preparing building {result.Count + 1} of {buildings.Buildings.Count}. Press Esc to cancel");
                RhinoApp.Wait();
                if (cancelled)
                    throw new OperationCanceledException();
                var patches = new List<Brep>();
                Brep? brep = null;
                try
                {
                    foreach (ScanBuildingFaces.Face face in building.PlanarFaces)
                    {
                        if ((patches.Count & 31) == 0)
                        {
                            RhinoApp.Wait();
                            if (cancelled)
                                throw new OperationCanceledException();
                        }
                        var curves = new List<Curve>();
                        try
                        {
                            foreach (double[] loop in face.Loops)
                            {
                                var points = new List<Point3d>();
                                for (int i = 0; i < loop.Length; i += 3)
                                    points.Add(new Point3d(loop[i], loop[i + 1], loop[i + 2]));
                                points.Add(points[0]);
                                curves.Add(new PolylineCurve(points));
                            }
                            Brep[]? planar = null;
                            // A valid trim at document tolerance can still move short arrangement
                            // edges and leave gaps at its neighbours. Preserve the shared coordinates
                            // by starting precisely; relax only if native planar construction fails.
                            for (int attempt = 0; attempt < 7; attempt++)
                            {
                                planar = Brep.CreatePlanarBreps(curves, doc.ModelAbsoluteTolerance * Math.Pow(.1, 6 - attempt));
                                if (planar is { Length: > 0 } && planar.All(item => item.IsValid))
                                    break;
                                if (planar != null)
                                    foreach (Brep item in planar)
                                        item.Dispose();
                                planar = null;
                            }
                            if (planar != null)
                                patches.AddRange(planar);
                        }
                        finally
                        {
                            foreach (Curve curve in curves)
                                curve.Dispose();
                        }
                    }
                    for (int attempt = 0; attempt < 7; attempt++)
                    {
                        Brep[]? joined = Brep.JoinBreps(patches, doc.ModelAbsoluteTolerance * Math.Pow(.1, attempt));
                        if (joined is { Length: 1 } && joined[0].IsValid && joined[0].IsSolid)
                        {
                            brep = joined[0];
                            break;
                        }
                        if (joined != null)
                            foreach (Brep item in joined)
                                item.Dispose();
                    }
                    // Details finer than the join tolerance: the shell's own triangles still close.
                    brep ??= ClosedFromTriangles(building, doc.ModelAbsoluteTolerance);
                }
                finally
                {
                    foreach (Brep patch in patches)
                        patch.Dispose();
                }
                if (brep?.SolidOrientation == BrepSolidOrientation.Inward)
                    brep.Flip();
                result.Add(brep);
            }
            return result;
        }
        catch
        {
            foreach (Brep? brep in result)
                brep?.Dispose();
            throw;
        }
        finally
        {
            RhinoApp.EscapeKeyPressed -= OnEscape;
        }
    }

    private static Brep? ClosedFromTriangles(ScanBuildings.Building building, double tolerance)
    {
        using Mesh mesh = TerrainCurveExtractionPreview.MeshOf(building.Solid);
        Brep? brep = Brep.CreateFromMesh(mesh, true);
        if (brep is { IsValid: true, IsSolid: true })
        {
            using Brep triangles = brep.DuplicateBrep();
            if (brep.MergeCoplanarFaces(tolerance) && brep.IsValid && brep.IsSolid)
                return brep;
            brep.Dispose();
            return triangles.DuplicateBrep();
        }
        brep?.Dispose();
        return null;
    }

    private static IEnumerable<Guid> AddBuildingOutput(RhinoDoc doc, ScanBuildings.Result? result,
        IReadOnlyList<Brep?> solids, Func<TerrainCurveExtractionStyle.Style, string, ObjectAttributes> onLayer)
    {
        if (result == null)
            yield break;
        for (int i = 0; i < result.Buildings.Count; i++)
        {
            ScanBuildings.Building building = result.Buildings[i];
            ObjectAttributes attributes = onLayer(building.NeedsReview ? TerrainCurveExtractionStyle.DoubtfulBuildings
                : TerrainCurveExtractionStyle.Buildings, $"Building {building.RoofKind}");
            attributes.SetUserString("MoleHill.Scan.NeedsReview", building.NeedsReview ? "Yes" : "No");
            attributes.SetUserString("MoleHill.Scan.RoofKind", building.RoofKind.ToString());
            attributes.SetUserString("MoleHill.Scan.FacadeSupport", building.HasFacadeSupport ? "Yes" : "No");
            attributes.SetUserString("MoleHill.Scan.FootprintHint", building.HasFootprintHint ? "Yes" : "No");
            attributes.SetUserString("MoleHill.Scan.Separated", building.Separated ? "Yes" : "No");
            attributes.SetUserString("MoleHill.Scan.RoofFallback", building.IsFallback ? "Yes" : "No");
            attributes.SetUserString("MoleHill.Scan.GroundHeight", Format(building.GroundHeight));
            attributes.SetUserString("MoleHill.Scan.EaveHeight", Format(building.EaveHeight));
            attributes.SetUserString("MoleHill.Scan.RidgeHeight", Format(building.RidgeHeight));
            attributes.SetUserString("MoleHill.Scan.RoofRms", Format(building.RoofRms));
            attributes.SetUserString("MoleHill.Scan.RoofWithinToleranceShare", Format(building.RoofWithinToleranceShare));
            attributes.SetUserString("MoleHill.Scan.RoofSampleCoverage", Format(building.RoofSampleCoverage));
            attributes.SetUserString("MoleHill.Scan.PlanarShare", Format(building.PlanarShare));
            attributes.SetUserString("MoleHill.Scan.RoofPlanes", building.RoofPlaneCount.ToString(System.Globalization.CultureInfo.InvariantCulture));
            attributes.SetUserString("MoleHill.Scan.PlanarFaces", building.PlanarFaces.Count.ToString(System.Globalization.CultureInfo.InvariantCulture));
            attributes.SetUserString("MoleHill.Scan.FootprintArea", Format(building.FootprintArea));
            attributes.SetUserString("MoleHill.Scan.Diagnostic", building.Diagnostic);
            if (solids[i] is Brep solid)
            {
                yield return doc.Objects.AddBrep(solid, attributes);
                continue;
            }
            using Mesh mesh = TerrainCurveExtractionPreview.MeshOf(building.Solid);
            yield return doc.Objects.AddMesh(mesh, attributes);
        }
    }
}
