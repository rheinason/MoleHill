using MoleHill.Core.Tests;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Services;
using Rhino;
using Rhino.Geometry;
using Xunit;

namespace MoleHill.Rhino.Tests;

public class LiveDragTests
{
    private static readonly Guid PadId = Guid.Parse("0a000000-0000-0000-0000-000000000001");

    [Theory]
    [InlineData("Drag", true)]
    [InlineData("Move", true)]
    [InlineData("ScaleNU", true)]
    [InlineData("Copy", true)]
    [InlineData("ArrayLinear", false)]
    [InlineData(null, false)]
    public void Follows_OnlyCommandsWithOneMovingPose(string? command, bool expected) =>
        Assert.Equal(expected, LiveDragCommands.Follows(command));

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void FollowsDrags_NeedsBothLiveAndItsOwnSetting(bool live, bool whileDragging, bool expected) =>
        Assert.Equal(expected, new TerrainDefinition { LiveUpdateEnabled = live, UpdateWhileDragging = whileDragging }.FollowsDrags);

    [Fact]
    public void UpdateWhileDragging_IsOnInADocumentSavedBeforeItAndStaysOffOnceTurnedOff()
    {
        Assert.True(System.Text.Json.JsonSerializer.Deserialize<TerrainDefinition>("{}")!.UpdateWhileDragging);

        string saved = System.Text.Json.JsonSerializer.Serialize(new TerrainDefinition { UpdateWhileDragging = false });
        Assert.False(System.Text.Json.JsonSerializer.Deserialize<TerrainDefinition>(saved)!.UpdateWhileDragging);
    }

    /// <summary>
    /// A drag frame must grade as the release will. Grade Path once chose its method by "is this Final?", so a
    /// path crossing a pad's slope was drawn up to 2.4 m off until the mouse was let go.
    /// </summary>
    [Fact]
    public void ModifierStages_AskWhetherABuildIsPreview_NeverWhetherItIsFinal()
    {
        string build = Path.Combine(RepositoryPaths.FindRoot(), "src", "MoleHill.Rhino", "Services", "Build");
        string[] offenders = Directory.GetFiles(Path.Combine(build, "Stages"), "*.cs")
            .Append(Path.Combine(build, "TerrainBuildHeuristics.cs"))
            .Append(Path.Combine(build, "TerrainBuildService.Grading.cs"))
            .Where(file => System.Text.RegularExpressions.Regex.IsMatch(File.ReadAllText(file), @"[=!]=\s*TerrainBuildMode\.Final"))
            .Select(Path.GetFileName).ToArray()!;

        Assert.Empty(offenders);
        Assert.True(TerrainBuildHeuristics.ShouldPreferSplitKeepGradePath(TerrainBuildMode.Drag, true, 20_000));
    }

    [Theory]
    [InlineData("Rotate", "Second reference point <50.7832> ( Copy=Yes )", true)]
    [InlineData("Rotate", "Second reference point <50.7832> ( Copy=No )", false)]
    [InlineData("Copy", "Point to copy to", true)]
    [InlineData("Drag", "Drag objects, tap Alt to make a duplicate", false)]
    [InlineData("Move", null, false)]
    public void LeavesOriginals_ReadsTheCopyOptionInThePrompt(string command, string? prompt, bool expected) =>
        Assert.Equal(expected, LiveDragCommands.LeavesOriginals(command, prompt));

    [RhinoNativeFact]
    public void WithMovedSources_CopyOfAnObjectTakenByLayer_KeepsTheOriginalAndAddsTheCopy()
    {
        TerrainBuildSnapshot snapshot = CreateSnapshot(edgeLength: 0);
        SourceReferenceSet set = snapshot.SourceObjects.First(entry => entry.Value.Any(source => source.ObjectId == PadId)).Key;
        ResolvedSourceObject original = snapshot.SourceObjects[set].Single(source => source.ObjectId == PadId);
        var copy = new LiveDragPose
        {
            ObjectIds = new HashSet<Guid> { PadId }, Transform = Transform.Translation(6, 3, 1), LeavesOriginals = true,
            Grips = Array.Empty<DraggedGrip>(), GripLocations = Array.Empty<Point3d>()
        };

        Assert.Null(snapshot.WithMovedSources(copy));

        snapshot.SourceObjects[set] = new List<ResolvedSourceObject> { original.Again(original.Geometry, "Site::Pads") };
        set.LayerPaths.Add("site::pads");
        List<ResolvedSourceObject> posed = snapshot.WithMovedSources(copy)!.SourceObjects[set];

        Assert.Equal(2, posed.Count);
        Assert.Equal(original.GeometryDataCrc, posed[1].GeometryDataCrc);
        Assert.NotEqual(PadId, posed[0].ObjectId);
        Assert.Equal(original.WorldBoundingBox.Min + new Vector3d(6, 3, 1), posed[0].WorldBoundingBox.Min);
    }

    [Fact]
    public void SamePlaceAs_ComparesTransformAndControlPoints()
    {
        LiveDragPose pose = Pose(Transform.Identity, (PadId, 1, new Point3d(1, 2, 3)));

        Assert.True(pose.SamePlaceAs(Pose(Transform.Identity, (PadId, 1, new Point3d(1, 2, 3)))));
        Assert.False(pose.SamePlaceAs(Pose(Transform.Identity, (PadId, 1, new Point3d(1, 2, 4)))));
        Assert.False(pose.SamePlaceAs(null));
    }

    [RhinoNativeFact]
    public void Apply_SeamControlPointOfAClosedPolyline_KeepsItClosed()
    {
        ResolvedSourceObject source = Source(PadId, PadCurve(10, 10, 3));

        ResolvedSourceObject? moved = Pose(Transform.Identity, (PadId, 0, new Point3d(8, 8, 3))).Apply(source);

        var curve = Assert.IsType<PolylineCurve>(moved!.Geometry);
        Assert.True(curve.IsClosed);
        Assert.Equal(new Point3d(8, 8, 3), curve.PointAtStart);
        Assert.NotEqual(source.GeometryDataCrc, moved.GeometryDataCrc);
        Assert.Equal(new Point3d(10, 10, 3), ((Curve)source.Geometry).PointAtStart);
    }

    [RhinoNativeFact]
    public void IsControlPoint_LocationOffTheControlPolygon_IsRefused()
    {
        PolylineCurve curve = PadCurve(10, 10, 3);

        Assert.True(LiveDragPose.IsControlPoint(curve, 1, curve.Point(1), 0.001));
        Assert.False(LiveDragPose.IsControlPoint(curve, 1, new Point3d(12, 10, 3), 0.001));
        Assert.False(LiveDragPose.IsControlPoint(new Point(Point3d.Origin), 0, Point3d.Origin, 0.001));
    }

    [RhinoNativeFact]
    public void WithMovedSources_PoseOfAnUnrelatedObject_IsNull() =>
        Assert.Null(CreateSnapshot(edgeLength: 0).WithMovedSources(Move(Guid.NewGuid(), 1, 0, 0)));

    [RhinoNativeFact]
    public void DragBuild_WithoutARefinementCard_IsTheFinalSurface()
    {
        TerrainBuildSnapshot snapshot = CreateSnapshot(edgeLength: 0);
        var cache = new TerrainRuntimeCache();
        var service = new TerrainBuildService();
        service.Build(snapshot, cache, TerrainBuildMode.Final);
        TerrainBuildSnapshot posed = snapshot.WithMovedSources(Move(PadId, 6, 3, 1))!;

        TerrainBuildResult drag = service.Build(posed, cache.CreateWorkerCopy(), TerrainBuildMode.Drag);
        TerrainBuildResult final = service.Build(posed, new TerrainRuntimeCache(), TerrainBuildMode.Final);

        Assert.True(drag.HasDeferredOutputs);
        Assert.Equal(final.PrimaryMesh!.Vertices.ToPoint3dArray(), drag.PrimaryMesh!.Vertices.ToPoint3dArray());
        Assert.Equal(final.PrimaryMesh.Faces.Count, drag.PrimaryMesh.Faces.Count);
    }

    [RhinoNativeFact]
    public void DragBuild_AboveALargeRemesh_CarriesThePadOntoTheFinishedMesh() => CarriesThePad(0, 0, flatness: 0);

    /// <summary>
    /// Survey coordinates, where single precision is half a metre. The pad is only flat to 0.2 here because the
    /// stages exchange single-precision arrays, so the settled Remesh is itself that far off the graded ground.
    /// </summary>
    [RhinoNativeFact]
    public void DragBuild_AboveALargeRemeshFarFromTheOrigin_KeepsEveryPlanPosition() => CarriesThePad(350_000, 7_100_000, 0.2);

    private static void CarriesThePad(double originX, double originY, double flatness)
    {
        TerrainBuildSnapshot snapshot = CreateSnapshot(edgeLength: 0.4, originX, originY);
        var cache = new TerrainRuntimeCache();
        var service = new TerrainBuildService();
        TerrainBuildResult settled = service.Build(snapshot, cache, TerrainBuildMode.Final);
        int settledFaces = settled.PrimaryMesh!.Faces.Count;
        Assert.True(settledFaces > TerrainBuildService.DragRefinementFaceLimit, $"fixture has only {settledFaces} faces");
        ulong[] before = cache.StageEntries.Values.Select(entry => entry.OutputFingerprint).ToArray();

        TerrainBuildSnapshot posed = snapshot.WithMovedSources(Move(PadId, 6, 3, 1))!;
        Mesh drag = service.Build(posed, cache.CreateWorkerCopy(), TerrainBuildMode.Drag).PrimaryMesh!;

        Assert.Equal(settledFaces, drag.Faces.Count);
        Assert.Equal(before, cache.StageEntries.Values.Select(entry => entry.OutputFingerprint).ToArray());
        int onPad = 0, untouched = 0;
        Point3d[] was = settled.PrimaryMesh.Vertices.ToPoint3dArray(), now = drag.Vertices.ToPoint3dArray();
        for (int i = 0; i < now.Length; i++)
        {
            Assert.True(was[i].X == now[i].X && was[i].Y == now[i].Y);
            double x = now[i].X - originX, y = now[i].Y - originY;
            if (x is > 24.5 and < 33.5 && y is > 21.5 and < 28.5)
            {
                // Exactly flat, so no contour at the pad's own height scribbles across it.
                Assert.True(Math.Abs(now[i].Z - 4.0) <= flatness, $"pad vertex at {now[i].Z}");
                onPad++;
            }

            if (x < 5)
            {
                Assert.Equal(was[i], now[i]);
                untouched++;
            }
        }

        Assert.True(onPad > 50 && untouched > 50);
    }

    [RhinoNativeFact]
    public void ShowDragFrame_NullRestoresThePublishedObjects()
    {
        var wall = new GeneratedRhinoObject { Name = "test", Role = LayerRole.Walls, Geometry = new Point(Point3d.Origin) };
        var contour = new GeneratedRhinoObject { Name = "test", Role = LayerRole.Walls, Geometry = new Point(Point3d.Origin), AnalysisId = Guid.NewGuid() };
        var moved = new GeneratedRhinoObject { Name = "test", Role = LayerRole.Walls, Geometry = new Point(new Point3d(1, 0, 0)) };
        var state = new TerrainDisplayState();
        state.AuxiliaryObjects.AddRange(new[] { wall, contour });
        GeneratedRhinoObject surface = Zone(LayerRole.Zones), formation = Zone(LayerRole.ZoneFormation), solid = Zone(LayerRole.ZoneLayerSolids);
        state.ZoneObjects.AddRange(new[] { surface, formation, solid });
        var mesh = new Mesh();
        mesh.Vertices.Add(0, 0, 0);

        Assert.True(state.ShowDragFrame(new LiveDragFrame
        {
            TerrainMesh = mesh,
            ShadedMesh = mesh,
            CardObjects = new[] { moved },
            ZoneMeshes = new Dictionary<Mesh, Mesh>(),
            ContourAnnotationIds = new HashSet<Guid>(),
            ContourLines = Array.Empty<(System.Drawing.Color, int, List<Line>)>(),
            Bounds = new BoundingBox(new Point3d(50, 50, 50), new Point3d(60, 60, 60))
        }));
        Assert.Equal(new[] { contour, moved }, state.DrawnAuxiliaryObjects);
        Assert.Equal(new[] { surface, formation }, state.DrawnZoneObjects);
        Assert.Equal(state.DrawnZoneObjects, state.ZoneObjects.Where(LiveDragDressing.FollowsGround));

        Assert.True(state.ShowDragFrame(null));
        Assert.False(state.ShowDragFrame(null));
        Assert.Equal(new[] { wall, contour }, state.DrawnAuxiliaryObjects);
        Assert.Equal(new[] { surface, formation, solid }, state.DrawnZoneObjects);

        static GeneratedRhinoObject Zone(LayerRole role) => new() { Name = "test", Role = role, Geometry = new Mesh() };
    }

    private static LiveDragPose Move(Guid id, double x, double y, double z) => new()
    {
        ObjectIds = new HashSet<Guid> { id },
        Transform = Transform.Translation(x, y, z),
        Grips = Array.Empty<DraggedGrip>(),
        GripLocations = Array.Empty<Point3d>()
    };

    private static LiveDragPose Pose(Transform transform, params (Guid Owner, int Index, Point3d At)[] grips) => new()
    {
        ObjectIds = new HashSet<Guid>(),
        Transform = transform,
        Grips = grips.Select(grip => new DraggedGrip(grip.Owner, grip.Index)).ToArray(),
        GripLocations = grips.Select(grip => grip.At).ToArray()
    };

    private static PolylineCurve PadCurve(double x, double y, double z) => new(new[]
    {
        new Point3d(x, y, z), new Point3d(x + 10, y, z), new Point3d(x + 10, y + 8, z), new Point3d(x, y + 8, z), new Point3d(x, y, z)
    });

    private static ResolvedSourceObject Source(Guid id, GeometryBase geometry)
    {
        BoundingBox bounds = geometry.GetBoundingBox(true);
        return new ResolvedSourceObject
        {
            ObjectId = id, Geometry = geometry, LocalBoundingBox = bounds, WorldBoundingBox = bounds, GeometryDataCrc = geometry.DataCRC(0u)
        };
    }

    /// <summary>A gently waving 60 m site with a pad at z = 3, and a Remesh below it when an edge length is given.</summary>
    private static TerrainBuildSnapshot CreateSnapshot(double edgeLength, double originX = 0, double originY = 0)
    {
        var triangulate = new TriangulateModifierDefinition { PeelBoundaryTriangles = false, Tolerance = 0.001 };
        var pad = new GradePadModifierDefinition();
        pad.Boundaries.ObjectIds.Add(PadId);
        var terrain = new TerrainDefinition
        {
            GlobalTolerance = 0.001,
            Modifiers = new List<ModifierDefinition> { triangulate, pad }
        };
        if (edgeLength > 0)
            terrain.Modifiers.Add(new RemeshModifierDefinition { EdgeLength = edgeLength });

        var snapshot = new TerrainBuildSnapshot { Terrain = terrain, ModelAbsoluteTolerance = 0.001, ModelUnitSystem = UnitSystem.Meters };
        var points = new List<ResolvedSourceObject>();
        for (int x = 0; x <= 60; x += 2)
        for (int y = 0; y <= 60; y += 2)
        {
            var id = Guid.NewGuid();
            triangulate.Points.ObjectIds.Add(id);
            points.Add(Source(id, new Point(new Point3d(originX + x, originY + y, Math.Sin(x / 9.0) + Math.Cos(y / 11.0)))));
        }

        Add(triangulate.Points, points);
        Add(pad.Boundaries, new List<ResolvedSourceObject> { Source(PadId, PadCurve(originX + 18, originY + 18, 3)) });
        return snapshot;

        void Add(SourceReferenceSet set, List<ResolvedSourceObject> objects)
        {
            snapshot.SourceObjects[set] = objects;
            snapshot.SourceFingerprints[set] = TerrainBuildSnapshotBuilder.ComputeSourceSetFingerprint(set, objects);
        }
    }
}
