using MoleHill.Core.Interop;
using MoleHill.Rhino.Model;
using MoleHill.Shared;
using Rhino;
using Rhino.Commands;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

/// <summary>
/// mhImportLandXml / mhExportLandXml. A surface that lists its breaklines is rebuilt from them; otherwise its
/// visible faces are kept as an exact TIN, with the lines its point order reveals added as curves.
/// </summary>
internal static class LandXmlSurfaceService
{
    public static Result ImportAsTerrains(
        RhinoDoc doc,
        string path,
        out IReadOnlyList<TerrainDefinition> importedTerrains)
    {
        importedTerrains = Array.Empty<TerrainDefinition>();
        if (!ModelUnitGuard.TryGet(doc, out ModelUnitContext documentUnits))
            return Result.Failure;

        IReadOnlyList<TinSurfaceData> surfaces;
        try
        {
            using var reader = File.OpenText(path);
            surfaces = LandXmlCodec.ReadAll(reader);
        }
        catch (Exception ex)
        {
            RhinoApp.WriteLine($"MoleHill: could not read LandXML: {ex.Message}");
            return Result.Failure;
        }

        // Placement follows survey import: a file far from the origin is mapped through the project base, or the
        // user is asked to create one. At real-world coordinates a road file sits hundreds of kilometres out,
        // where Rhino's display and some of its mesh tools round to about 0.1 m.
        var placementPoints = new List<SurveyPoint>();
        foreach (TinSurfaceData surface in surfaces)
        {
            double scale = LandXmlLinearUnits.MetersPerUnit(surface.LinearUnit) / documentUnits.MetersPerModelUnit;
            foreach (TinSurfacePoint point in surface.Points)
                placementPoints.Add(new SurveyPoint(point.Id, point.X * scale, point.Y * scale, point.Z * scale, string.Empty, 0));
        }
        Result placement = SurveyPlacement.Resolve(
            doc, placementPoints, documentUnits, out Transform toProject, out SurveyPlacementChoice choice, "LandXML surface");
        if (placement != Result.Success)
            return placement;

        uint undoRecord = doc.BeginUndoRecord("Import LandXML terrains");
        var createdObjectIds = new List<Guid>();
        var createdTerrains = new List<TerrainDefinition>();
        bool success = false;
        try
        {
            foreach (TinSurfaceData surface in surfaces)
            {
                double coordinateScale = LandXmlLinearUnits.MetersPerUnit(surface.LinearUnit) /
                    documentUnits.MetersPerModelUnit;
                TerrainDefinition? terrain = ImportSurface(doc, path, surface, coordinateScale, toProject, createdObjectIds);
                if (terrain == null)
                {
                    RhinoApp.WriteLine($"MoleHill: could not create a terrain for '{surface.Name}'; the import was undone.");
                    return Result.Failure;
                }
                createdTerrains.Add(terrain);
            }

            importedTerrains = createdTerrains;
            if (choice == SurveyPlacementChoice.ProjectBaseCreated)
                SurveyPlacement.RegisterCreatedProjectBaseUndo(doc);
            success = true;
            int pointCount = surfaces.Sum(surface => surface.Points.Count);
            int faceCount = surfaces.Sum(surface => surface.Triangles.Count);
            int hiddenCount = surfaces.Sum(surface => surface.HiddenTriangleCount);
            RhinoApp.WriteLine(
                $"MoleHill: imported {surfaces.Count:N0} LandXML surface(s) " +
                $"({pointCount:N0} points, {faceCount:N0} preserved faces" +
                (hiddenCount > 0 ? $", {hiddenCount:N0} invisible faces left out" : string.Empty) + ").");
            return Result.Success;
        }
        catch (Exception ex)
        {
            RhinoApp.WriteLine($"MoleHill: LandXML import failed and was undone: {ex.Message}");
            return Result.Failure;
        }
        finally
        {
            if (!success)
            {
                foreach (TerrainDefinition terrain in createdTerrains)
                    TerrainController.Instance.DeleteTerrain(doc, terrain.TerrainId);
                RhinoDocumentHelpers.DeleteObjects(doc, createdObjectIds);
                if (choice == SurveyPlacementChoice.ProjectBaseCreated)
                {
                    SurveyPlacement.RevertCreatedProjectBase(doc);
                    RhinoApp.WriteLine("MoleHill: the project base created for this import was removed again.");
                }
            }
            doc.EndUndoRecord(undoRecord);
        }
    }

    public static bool TryExport(TinSurfaceData surface, string path, out string? error)
    {
        error = null;
        try
        {
            string temporary = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, Path.GetRandomFileName());
            try
            {
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
                    LandXmlCodec.Write(surface, stream);
                File.Move(temporary, path, overwrite: true);
            }
            finally
            {
                File.Delete(temporary);
            }
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return false;
        }
    }

    /// <summary>
    /// A surface whose file lists its breaklines is rebuilt from them. Otherwise the terrain is the exact TIN, and the
    /// lines its point order reveals (<see cref="LandXmlSourceRecovery"/>) come in beside it as curves. A surface of
    /// points alone is triangulated from them.
    /// </summary>
    private static TerrainDefinition? ImportSurface(
        RhinoDoc doc,
        string path,
        TinSurfaceData surface,
        double coordinateScale,
        Transform toProject,
        ICollection<Guid> createdObjectIds)
    {
        if (surface.Triangles.Count == 0)
            return ImportPointSurface(doc, surface, coordinateScale, toProject, createdObjectIds);
        // A 2D breakline (or a contour without its elevation) has no heights to give the terrain: as an input it
        // would pull the surface down to zero along its length. Leave it out and say so.
        List<TinSurfaceSourceLine> listedBreaklines = surface.Breaklines.Where(line => line.HasElevation).ToList();
        List<TinSurfaceSourceLine> listedContours = surface.Contours.Where(line => line.HasElevation).ToList();
        int flatLines = surface.Breaklines.Count + surface.Contours.Count - listedBreaklines.Count - listedContours.Count;
        if (flatLines > 0)
            RhinoApp.WriteLine(
                $"MoleHill: '{surface.Name}' lists {flatLines:N0} breakline(s) or contour(s) without elevations; they are left out.");
        // Exported constraints describe only part of a finished modifier stack. Rebuilding
        // from them would discard edits such as grading, sculpting and smoothing.
        if (surface.IsMoleHillExport)
        {
            string layerRoot = SurfaceLayerRoot(path, surface);
            bool Draw(List<TinSurfaceSourceLine> lines, string leaf, FieldCodeRole role) =>
                AddLines(doc, lines, layerRoot, leaf, role, coordinateScale, toProject, createdObjectIds) != null;
            if (!Draw(listedBreaklines, "Breaklines", FieldCodeRole.Breakline) ||
                !Draw(listedContours, "Contours", FieldCodeRole.Contour) ||
                !Draw(surface.Boundaries, "Boundary", FieldCodeRole.Boundary) ||
                !Draw(surface.Zones, "Zones", FieldCodeRole.Boundary))
                return null;
            return ImportExactTin(doc, surface, coordinateScale, toProject, createdObjectIds);
        }
        if (listedBreaklines.Count > 0 || listedContours.Count > 0)
            return ImportFromSources(doc, path, surface, listedBreaklines, listedContours,
                coordinateScale, toProject, createdObjectIds);

        LandXmlRecoveredSources recovered = LandXmlSourceRecovery.Recover(surface);
        if (recovered.IsEmpty)
        {
            RhinoApp.WriteLine(
                $"MoleHill: '{surface.Name}' lists no breaklines and its point order shows none " +
                $"({recovered.OrderedShare:P0} of consecutive points share an edge); it is kept as an exact TIN.");
            return ImportExactTin(doc, surface, coordinateScale, toProject, createdObjectIds);
        }

        // Recovered lines are drawing, not the terrain's definition: re-triangulating them does not reproduce the
        // surface (a TIN built from contours is not their Delaunay triangulation, and a corridor's kerb top and
        // bottom lines share a plan position at two heights). Measured on Civil 3D files: contours re-triangulated
        // missed by up to 3 m and corridors could not be trimmed. So the terrain stays the exact TIN and the lines
        // come in beside it, ready to be assigned to a terrain or edited.
        string root = SurfaceLayerRoot(path, surface);
        double metersPerUnit = LandXmlLinearUnits.MetersPerUnit(surface.LinearUnit);
        LandXmlBreaklineJoinResult joined = LandXmlBreaklineJoiner.Join(
            recovered.Breaklines, JoinMergeMeters / metersPerUnit, JoinGapMeters / metersPerUnit);
        if (AddLines(doc, joined.Lines, root, "Breaklines", FieldCodeRole.Breakline, coordinateScale, toProject, createdObjectIds) == null ||
            AddLines(doc, recovered.Contours, root, "Contours", FieldCodeRole.Contour, coordinateScale, toProject, createdObjectIds) == null)
            return null;

        RhinoApp.WriteLine(
            $"MoleHill: '{surface.Name}' lists no breaklines; recovered from its point order " +
            (recovered.Contours.Count > 0 ? $"{recovered.Contours.Count:N0} contours and " : string.Empty) +
            $"{joined.Lines.Count:N0} breaklines" +
            (recovered.SectionCount > 0
                ? $" ({recovered.FeatureLineCount:N0} feature lines from {recovered.SectionCount:N0} corridor sections)"
                : string.Empty) +
            $" under \"{root}\". The terrain keeps the exact TIN.");
        return ImportExactTin(doc, surface, coordinateScale, toProject, createdObjectIds);
    }

    private static string SurfaceLayerRoot(string path, TinSurfaceData surface) =>
        SurveyLayerNaming.FullPath(
            SurveyLayerNaming.RootName(path),
            TerrainLayerNaming.CleanSegment(surface.Name) is { Length: > 0 } name ? name : "Surface");

    /// <summary>Adds lines as polylines on <c>root::leaf</c>, leaving out (and counting) any that have no length.</summary>
    private static List<Guid>? AddLines(
        RhinoDoc doc,
        IReadOnlyList<TinSurfaceSourceLine> lines,
        string root,
        string leaf,
        FieldCodeRole role,
        double coordinateScale,
        Transform toProject,
        ICollection<Guid> createdObjectIds)
    {
        var ids = new List<Guid>(lines.Count);
        if (lines.Count == 0)
            return ids;
        int layer = SurveyImportCommandService.EnsureSurveyLayerPath(doc, SurveyLayerNaming.FullPath(root, leaf), role);
        int skipped = 0;
        foreach (TinSurfaceSourceLine line in lines)
        {
            Guid id = AddPolyline(doc, line.Vertices, coordinateScale, toProject, layer,
                line.Description ?? line.Name, planOnly: !line.HasElevation);
            if (id == Guid.Empty)
            {
                skipped++;
                continue;
            }
            createdObjectIds.Add(id);
            ids.Add(id);
        }
        if (skipped > 0)
            RhinoApp.WriteLine($"MoleHill: {skipped:N0} of {lines.Count:N0} {leaf.ToLowerInvariant()} under \"{root}\" " +
                "have no length and were left out.");
        return ids;
    }

    /// <summary>Vertices closer than this (in metres) are one vertex when breaklines are joined.</summary>
    private const double JoinMergeMeters = 1e-4;

    /// <summary>The widest gap (in metres) an end-to-end breakline join may close.</summary>
    private const double JoinGapMeters = 0.2;

    /// <summary>
    /// Rebuilds the surface from what its file lists it was built from: its breaklines, joined (a line written twice
    /// counts once, pieces heading at each other are one line), the closed border of the faces the producer kept
    /// visible, and every remaining TIN vertex as a spot point. The objects go on a layer tree named after the file,
    /// like a survey import, so they stay ordinary editable Rhino geometry; the exact TIN is kept hidden beside them
    /// for comparison.
    /// </summary>
    private static TerrainDefinition? ImportFromSources(
        RhinoDoc doc,
        string path,
        TinSurfaceData surface,
        IReadOnlyList<TinSurfaceSourceLine> breaklines,
        IReadOnlyList<TinSurfaceSourceLine> contours,
        double coordinateScale,
        Transform toProject,
        ICollection<Guid> createdObjectIds)
    {
        double metersPerUnit = LandXmlLinearUnits.MetersPerUnit(surface.LinearUnit);
        LandXmlBreaklineJoinResult joined = LandXmlBreaklineJoiner.Join(
            breaklines, JoinMergeMeters / metersPerUnit, JoinGapMeters / metersPerUnit);
        IReadOnlyList<TinSurfaceBorderLoop> border = TinSurfaceBorder.Loops(surface);

        string surfaceRoot = SurfaceLayerRoot(path, surface);
        int boundaryLayer = SurveyImportCommandService.EnsureSurveyLayerPath(
            doc, SurveyLayerNaming.FullPath(surfaceRoot, "Boundary"), FieldCodeRole.Boundary);
        int spotLayer = SurveyImportCommandService.EnsureSurveyLayerPath(
            doc, SurveyLayerNaming.FullPath(surfaceRoot, "Spot Heights"), FieldCodeRole.Spot);

        List<Guid>? breaklineIds = AddLines(doc, joined.Lines, surfaceRoot, "Breaklines", FieldCodeRole.Breakline,
            coordinateScale, toProject, createdObjectIds);
        List<Guid>? contourIds = AddLines(doc, contours, surfaceRoot, "Contours", FieldCodeRole.Contour,
            coordinateScale, toProject, createdObjectIds);
        if (breaklineIds == null || contourIds == null)
            return null;

        // An outline is an Outer and a hole a Hide. An island of surface inside a hole is an outer loop enclosed by
        // the hole, which Hide would remove, so it is also a Show: the trimmer keeps what a Show restores.
        var outerIds = new List<Guid>();
        var holeIds = new List<Guid>();
        var islandIds = new List<Guid>();
        foreach (TinSurfaceBorderLoop loop in border)
        {
            Guid id = AddPolyline(doc, loop.Vertices, coordinateScale, toProject, boundaryLayer,
                loop.IsHole ? "Hole" : loop.Depth > 0 ? "Island" : "Outer");
            if (id == Guid.Empty)
                return null;
            createdObjectIds.Add(id);
            (loop.IsHole ? holeIds : outerIds).Add(id);
            if (!loop.IsHole && loop.Depth > 0)
                islandIds.Add(id);
        }

        // Every visible TIN vertex that no breakline or border passes through is a spot height.
        double quantum = JoinMergeMeters / metersPerUnit;
        (long, long, long) Key(double x, double y, double z) =>
            ((long)Math.Round(x / quantum), (long)Math.Round(y / quantum), (long)Math.Round(z / quantum));
        var onLines = new HashSet<(long, long, long)>();
        foreach (TinSurfaceSourceLine line in joined.Lines)
            foreach (TinSurfaceVertex v in line.Vertices)
                onLines.Add(Key(v.X, v.Y, v.Z));
        foreach (TinSurfaceSourceLine line in contours)
            foreach (TinSurfaceVertex v in line.Vertices)
                onLines.Add(Key(v.X, v.Y, v.Z));
        foreach (TinSurfaceBorderLoop loop in border)
            foreach (TinSurfaceVertex v in loop.Vertices)
                onLines.Add(Key(v.X, v.Y, v.Z));
        var visible = new HashSet<int>();
        foreach (TinSurfaceTriangle face in surface.Triangles)
        {
            visible.Add(face.A);
            visible.Add(face.B);
            visible.Add(face.C);
        }

        var spotIds = new List<Guid>();
        var spotAttributes = new ObjectAttributes { LayerIndex = spotLayer };
        foreach (TinSurfacePoint point in surface.Points)
        {
            if (!visible.Contains(point.Id) || onLines.Contains(Key(point.X, point.Y, point.Z)))
                continue;
            Guid id = doc.Objects.AddPoint(TransformPoint(point, coordinateScale, toProject), spotAttributes);
            if (id == Guid.Empty)
                return null;
            createdObjectIds.Add(id);
            spotIds.Add(id);
        }

        // The exact TIN, hidden on its own layer: what the rebuilt terrain is checked against.
        int tinLayer = SurveyImportCommandService.EnsureSurveyLayerPath(
            doc, SurveyLayerNaming.FullPath(surfaceRoot, "Source TIN"), FieldCodeRole.Spot);
        bool tinValid = TryBuildTinMesh(surface, coordinateScale, toProject, out Mesh tin);
        using (tin)
        {
            Guid tinId = tinValid ? doc.Objects.AddMesh(tin, new ObjectAttributes { LayerIndex = tinLayer }) : Guid.Empty;
            if (tinId != Guid.Empty)
            {
                createdObjectIds.Add(tinId);
                doc.Objects.Hide(tinId, ignoreLayerMode: true);
            }
        }

        RhinoApp.WriteLine(
            $"MoleHill: '{surface.Name}' rebuilt from its listed sources: " +
            (contourIds.Count > 0 ? $"{contourIds.Count:N0} contours, " : string.Empty) +
            $"{breaklines.Count:N0} breaklines joined into " +
            $"{joined.Lines.Count:N0} ({joined.InputSegmentCount - joined.UniqueSegmentCount:N0} duplicate segments dropped, " +
            $"{joined.GapJoinCount:N0} gaps closed), {outerIds.Count:N0} outline(s), {holeIds.Count:N0} hole(s), " +
            $"{spotIds.Count:N0} spot heights.");
        return TerrainController.Instance.CreateTerrainFromSources(
            doc, spotIds, breaklineIds, contourIds, outerIds, holeIds, islandIds, surface.Name);
    }

    private static Guid AddPolyline(
        RhinoDoc doc,
        IReadOnlyList<TinSurfaceVertex> vertices,
        double scale,
        Transform transform,
        int layerIndex,
        string? name,
        bool planOnly = false)
    {
        // Repeated vertices (a source contour may list one twice) are dropped: Rhino refuses a zero-length segment.
        var polyline = new Polyline(vertices.Count);
        foreach (TinSurfaceVertex v in vertices)
        {
            var point = new Point3d(v.X * scale, v.Y * scale, v.Z * scale);
            point.Transform(transform);
            if (planOnly)
                point.Z = 0;
            if (polyline.Count == 0 || polyline[^1].DistanceTo(point) > RhinoMath.ZeroTolerance)
                polyline.Add(point);
        }
        if (polyline.Count < 2)
            return Guid.Empty;
        var attributes = new ObjectAttributes { LayerIndex = layerIndex };
        if (!string.IsNullOrWhiteSpace(name))
            attributes.Name = name;
        return doc.Objects.AddPolyline(polyline, attributes);
    }

    private static bool TryBuildTinMesh(
        TinSurfaceData surface,
        double coordinateScale,
        Transform toProject,
        out Mesh mesh)
    {
        var pointIndexes = new Dictionary<int, int>(surface.Points.Count);
        mesh = new Mesh();
        mesh.Vertices.UseDoublePrecisionVertices = true;
        foreach (TinSurfacePoint point in surface.Points)
        {
            pointIndexes.Add(point.Id, mesh.Vertices.Count);
            mesh.Vertices.Add(TransformPoint(point, coordinateScale, toProject));
        }
        foreach (TinSurfaceTriangle face in surface.Triangles)
            mesh.Faces.AddFace(pointIndexes[face.A], pointIndexes[face.B], pointIndexes[face.C]);
        MeshNormalOrientation.UnifyAndComputeNormals(mesh);
        mesh.Compact();
        return mesh.IsValid;
    }

    private static TerrainDefinition? ImportExactTin(
        RhinoDoc doc,
        TinSurfaceData surface,
        double coordinateScale,
        Transform toProject,
        ICollection<Guid> createdObjectIds)
    {
        if (!TryBuildTinMesh(surface, coordinateScale, toProject, out Mesh mesh))
        {
            mesh.Dispose();
            RhinoApp.WriteLine($"MoleHill: LandXML surface '{surface.Name}' produced an invalid TIN mesh.");
            return null;
        }

        Guid meshId;
        using (mesh)
            meshId = doc.Objects.AddMesh(mesh);
        if (meshId == Guid.Empty)
            return null;
        createdObjectIds.Add(meshId);
        doc.Objects.Hide(meshId, ignoreLayerMode: true);
        return TerrainController.Instance.CreateTerrainFromTinMeshId(doc, meshId, surface.Name);
    }

    private static TerrainDefinition? ImportPointSurface(
        RhinoDoc doc,
        TinSurfaceData surface,
        double coordinateScale,
        Transform toProject,
        ICollection<Guid> createdObjectIds)
    {
        var pointIds = new List<Guid>(surface.Points.Count);
        foreach (TinSurfacePoint point in surface.Points)
        {
            Guid id = doc.Objects.AddPoint(TransformPoint(point, coordinateScale, toProject));
            if (id == Guid.Empty)
                return null;
            pointIds.Add(id);
            createdObjectIds.Add(id);
            doc.Objects.Hide(id, ignoreLayerMode: true);
        }

        return TerrainController.Instance.CreateTerrainFromPointIds(doc, pointIds, surface.Name);
    }

    private static Point3d TransformPoint(TinSurfacePoint point, double scale, Transform transform)
    {
        var result = new Point3d(point.X * scale, point.Y * scale, point.Z * scale);
        result.Transform(transform);
        return result;
    }

}
