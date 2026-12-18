using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using MoleHill.Rhino.Services;
using Rhino;
using Rhino.Geometry;
using Xunit;
using RhinoPoint = Rhino.Geometry.Point;

namespace MoleHill.Rhino.Tests;

/// <summary>
/// The zones pass (backlog B35): a usable colour for every new zone, material and output layer, one mesh or
/// one per boundary, and outline and hatch output.
/// </summary>
public sealed class ZoneOutputTests
{
    private const int Black = unchecked((int)0xFF000000);
    private const int Red = unchecked((int)0xFFC83232);

    // ---- Colour (H18) ----

    [Fact]
    public void CreateZone_OnABlackLayer_TakesAPaletteColour()
    {
        CollageZoneDefinition zone = ZoneColorPalette.CreateZone("Paving", Array.Empty<CollageZoneDefinition>(), "Default", Black);

        Assert.True(zone.UseColorOverride);
        Assert.False(ZoneColorPalette.IsUnusableLayerColor(zone.ColorArgb));
        Assert.Equal(new[] { "Default" }, zone.Boundaries.LayerPaths);
    }

    [Fact]
    public void CreateZone_OnAColouredLayer_FollowsTheLayer()
    {
        CollageZoneDefinition zone = ZoneColorPalette.CreateZone("Lawn", Array.Empty<CollageZoneDefinition>(), "Site::Lawn", Red);

        Assert.False(zone.UseColorOverride);
    }

    [Fact]
    public void CreateZone_WithoutALayer_TakesAPaletteColour()
    {
        CollageZoneDefinition zone = ZoneColorPalette.CreateZone("Zone", Array.Empty<CollageZoneDefinition>());

        Assert.True(zone.UseColorOverride);
        Assert.Empty(zone.Boundaries.LayerPaths);
    }

    [Fact]
    public void Next_SkipsColoursOtherZonesAlreadyUse()
    {
        var zones = new List<CollageZoneDefinition>();
        for (int i = 0; i < 4; i++)
            zones.Add(ZoneColorPalette.CreateZone($"Zone {i}", zones));

        Assert.Equal(4, zones.Select(zone => zone.ColorArgb).Distinct().Count());
    }

    [Theory]
    [InlineData(unchecked((int)0xFF000000), true)]
    [InlineData(unchecked((int)0xFF101418), true)]
    [InlineData(unchecked((int)0xFF78B464), false)]
    [InlineData(unchecked((int)0xFFFFFFFF), false)]
    public void IsUnusableLayerColor_IsTrueOnlyForNearBlack(int argb, bool unusable) =>
        Assert.Equal(unusable, ZoneColorPalette.IsUnusableLayerColor(argb));

    // ---- Card rows ----

    [Fact]
    public void Rows_DeclareTheZoneArea_AndHideHatchSettingsUntilHatchIsOn()
    {
        var zone = new CollageZoneDefinition();
        ParameterDescriptor<CollageZoneDefinition> pattern = ZoneParameterCatalog.Rows.Single(row => row.Key == "hatchPattern");

        Assert.Equal(ParameterKind.Sources, ZoneParameterCatalog.Rows[0].Kind);
        Assert.False(pattern.VisibleWhen!(zone));
        zone.DrawHatch = true;
        Assert.True(pattern.VisibleWhen!(zone));
    }

    [Fact]
    public void LayerRow_ClearsToTheDefault_AndKeepsAMissingLayerListed()
    {
        var zone = new CollageZoneDefinition();
        ParameterDescriptor<CollageZoneDefinition> layer = ZoneParameterCatalog.Rows.Single(row => row.Key == "outputLayer");

        layer.SetText!(zone, "Site::Paving");
        Assert.Equal("Site::Paving", zone.LayerName);
        layer.SetText!(zone, ZoneParameterCatalog.DefaultKey);
        Assert.Null(zone.LayerName);

        IReadOnlyList<(string Key, string Label)> options = ZoneParameterCatalog.LayerOptions(new[] { "Site", "Site::Lawn" }, "Gone::Layer");
        Assert.Equal(ZoneParameterCatalog.DefaultKey, options[0].Key);
        Assert.Contains(options, option => option.Key == "Site::Lawn");
        Assert.Contains(options, option => option.Key == "Gone::Layer" && option.Label.Contains("missing"));
    }

    [Fact]
    public void MaterialOptions_LeaveOutMoleHillsOwnDisplayMaterials()
    {
        IReadOnlyList<(string Key, string Label)> options = ZoneParameterCatalog.MaterialOptions(
            new[] { "Granite", "__MoleHillDisplay__color:FF00FF00", "Bark" }, null);

        Assert.Equal(new[] { ZoneParameterCatalog.DefaultKey, "Bark", "Granite" }, options.Select(option => option.Key));
    }

    [Fact]
    public void HatchPatternOptions_OfferTheBuiltInPatterns()
    {
        IReadOnlyList<(string Key, string Label)> options = ZoneParameterCatalog.HatchPatternOptions(new[] { "Brick" }, null);

        Assert.Contains(options, option => option.Key == HatchPatternService.SolidPatternName);
        Assert.Contains(options, option => option.Key == "Grid");
        Assert.Contains(options, option => option.Key == "Brick");
    }

    [Fact]
    public void ZoneDrawingRoles_SitUnderTheZonesLayer()
    {
        LayerRoleTable table = LayerRoleTable.Build(null, "Site");

        string zones = table.Path(LayerRole.Zones);
        Assert.StartsWith(zones + "::", table.Path(LayerRole.ZoneOutlines));
        Assert.StartsWith(zones + "::", table.Path(LayerRole.ZoneHatches));
    }

    // ---- Display ----

    [Fact]
    public void IsZoneOutputShown_TheViewSwitchHidesMeshesOnly()
    {
        var terrain = new TerrainDefinition { ShowZoneMeshes = false };
        var drawing = new GeneratedRhinoObject { Role = LayerRole.ZoneOutlines, Name = "Lawn outline" };

        Assert.True(TerrainDisplayState.IsZoneOutputShown(terrain, drawing));
    }

    // ---- Build (native) ----

    [RhinoNativeFact]
    public void Build_PickedLayerAndMaterial_GoOnTheMeshes()
    {
        Fixture fixture = CreateFixture(zone =>
        {
            zone.LayerName = "Site::Paving";
            zone.MaterialName = "Granite";
        });

        TerrainBuildResult build = new TerrainBuildService().Build(fixture.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);
        GeneratedRhinoObject[] meshes = build.ZoneObjects.Where(item => item.Geometry is Mesh).ToArray();

        Assert.NotEmpty(meshes);
        Assert.All(meshes, mesh =>
        {
            Assert.Equal("Site::Paving", mesh.LayerPath);
            Assert.Equal("Site::Paving", mesh.SourceLayerPath);
            Assert.Equal("Granite", mesh.MaterialName);
        });
    }

    [RhinoNativeFact]
    public void Build_WithoutAPickedLayer_MirrorsTheInputLayer()
    {
        Fixture fixture = CreateFixture(_ => { });

        TerrainBuildResult build = new TerrainBuildService().Build(fixture.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);
        GeneratedRhinoObject mesh = build.ZoneObjects.First(item => item.Geometry is Mesh);

        Assert.EndsWith("::Zones::Site::Lawn", mesh.LayerPath);
        Assert.Equal("Site::Lawn", mesh.SourceLayerPath);
        Assert.Null(mesh.MaterialName);
    }

    [RhinoNativeFact]
    public void Build_MeshPerBoundary_SplitsOrJoinsTouchingBoundaries()
    {
        Fixture split = CreateFixture(zone => zone.SplitToSeparateMesh = true);
        Fixture joined = CreateFixture(zone => zone.SplitToSeparateMesh = false);

        TerrainBuildResult splitBuild = new TerrainBuildService().Build(split.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);
        TerrainBuildResult joinedBuild = new TerrainBuildService().Build(joined.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);

        Assert.Equal(2, splitBuild.ZoneObjects.Count(item => item.Geometry is Mesh));
        Assert.Equal(1, joinedBuild.ZoneObjects.Count(item => item.Geometry is Mesh));
        Assert.Equal(
            splitBuild.ZoneAnalysisResults.Single().PlanArea,
            joinedBuild.ZoneAnalysisResults.Single().PlanArea,
            6);
    }

    [RhinoNativeFact]
    public void Build_Outline_IsOneLoopAroundTouchingBoundaries()
    {
        Fixture fixture = CreateFixture(zone => zone.DrawOutline = true);

        TerrainBuildResult build = new TerrainBuildService().Build(fixture.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);
        GeneratedRhinoObject outline = Assert.Single(build.ZoneObjects, item => item.Role == LayerRole.ZoneOutlines);
        var curve = Assert.IsAssignableFrom<Curve>(outline.Geometry);

        Assert.True(curve.IsClosed);
        // The union of the two 2 x 2 squares is a 4 x 2 rectangle, draped on a 1:4 slope along X: its two
        // 4 m sides are sloped, its two 2 m sides level.
        Assert.Equal((2 * 4.0 * Math.Sqrt(1.0 + (0.25 * 0.25))) + 4.0, curve.GetLength(), 3);
        Assert.Equal(GeneratedAppearanceSource.Layer, outline.AppearanceSource);
    }

    [RhinoNativeFact]
    public void Build_Hatch_IsFlatJustAboveTheZone_InTheZoneColour()
    {
        Fixture fixture = CreateFixture(zone =>
        {
            zone.DrawHatch = true;
            zone.UseColorOverride = true;
            zone.ColorArgb = Red;
        });

        TerrainBuildResult build = new TerrainBuildService().Build(fixture.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);
        GeneratedRhinoObject hatch = Assert.Single(build.ZoneObjects, item => item.Role == LayerRole.ZoneHatches);
        BoundingBox box = hatch.Geometry!.GetBoundingBox(true);

        Assert.IsType<Hatch>(hatch.Geometry);
        Assert.Equal(Red, hatch.ColorArgb);
        // The zone spans x = -2..2 on a slope of Z = x / 4, so its top is Z = 0.5; the hatch lies just above.
        Assert.Equal(box.Min.Z, box.Max.Z, 9);
        Assert.InRange(box.Min.Z, 0.5 + 1e-6, 0.5 + 0.05);
        Assert.Equal(8.0, AreaMassProperties.Compute(hatch.Geometry as Hatch)!.Area, 3);
    }

    [RhinoNativeFact]
    public void Build_HatchesSwitchedOff_BuildsNoHatch_AndSwitchingOnRebuildsThem()
    {
        Fixture fixture = CreateFixture(zone =>
        {
            zone.DrawHatch = true;
            zone.DrawOutline = true;
        });
        fixture.Terrain.ShowZoneHatches = false;
        var cache = new TerrainRuntimeCache();

        TerrainBuildResult off = new TerrainBuildService().Build(fixture.Snapshot, cache, TerrainBuildMode.Final);

        Assert.DoesNotContain(off.ZoneObjects, item => item.Role == LayerRole.ZoneHatches);
        Assert.Contains(off.ZoneObjects, item => item.Role == LayerRole.ZoneOutlines);

        // The switch is a build input: with the same cache, turning it on must not serve the cached zones.
        fixture.Terrain.ShowZoneHatches = true;
        TerrainBuildResult on = new TerrainBuildService().Build(fixture.Snapshot, cache, TerrainBuildMode.Final);

        Assert.Single(on.ZoneObjects, item => item.Role == LayerRole.ZoneHatches);
    }

    [RhinoNativeFact]
    public void Build_ViewSwitch_HidesZoneMeshesButNotTheirDrawing()
    {
        Fixture fixture = CreateFixture(zone => zone.DrawOutline = true);
        fixture.Terrain.ShowZoneMeshes = false;

        TerrainBuildResult build = new TerrainBuildService().Build(fixture.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);

        Assert.All(build.ZoneObjects.Where(item => item.Geometry is Mesh),
            mesh => Assert.False(TerrainDisplayState.IsZoneOutputShown(fixture.Terrain, mesh)));
        Assert.All(build.ZoneObjects.Where(item => item.Geometry is Curve),
            curve => Assert.True(TerrainDisplayState.IsZoneOutputShown(fixture.Terrain, curve)));
    }

    internal sealed record Fixture(TerrainDefinition Terrain, TerrainBuildSnapshot Snapshot);

    /// <summary>
    /// A 0.5-spaced point grid over [-4, 4]², sloping in X from Z = -1 to Z = 1, and one zone made of two
    /// touching 2 x 2 squares on layer Site::Lawn: [-2, 0] x [-1, 1] and [0, 2] x [-1, 1].
    /// </summary>
    /// <summary>A 0.5 grid over [-4, 4] sloping Z = x / 8, with one zone of two touching 2x2 squares on
    /// "Site::Lawn". <paramref name="library"/> is the document's build-up library.</summary>
    internal static Fixture CreateFixture(
        Action<CollageZoneDefinition> configure,
        IReadOnlyList<BuildUpDefinition>? library = null,
        Action<TerrainDefinition, TerrainBuildSnapshotSources>? configureTerrain = null)
    {
        var triangulate = new TriangulateModifierDefinition
        {
            Id = Guid.Parse("33333333-3333-3333-3333-333333333333"),
            PeelBoundaryTriangles = false,
            Tolerance = 0.01,
        };
        var zone = new CollageZoneDefinition { Name = "Lawn" };
        configure(zone);

        var terrain = new TerrainDefinition
        {
            TerrainId = Guid.Parse("dddddddd-dddd-dddd-dddd-dddddddddddd"),
            Name = "Zone Test",
            GlobalTolerance = 0.01,
            Modifiers = new List<ModifierDefinition> { triangulate },
            Zones = new List<CollageZoneDefinition> { zone },
        };
        configureTerrain?.Invoke(terrain, new TerrainBuildSnapshotSources());
        var snapshot = new TerrainBuildSnapshot
        {
            Terrain = terrain,
            ModelAbsoluteTolerance = 0.001,
            ModelUnitSystem = UnitSystem.Meters,
            BuildUps = TerrainBuildSnapshotBuilder.CaptureUsedBuildUps(terrain, library ?? Array.Empty<BuildUpDefinition>()),
        };

        var points = new List<ResolvedSourceObject>();
        ulong pointFingerprint = 17;
        for (int i = -8; i <= 8; i++)
        {
            for (int j = -8; j <= 8; j++)
                points.Add(Resolve(triangulate.Points, new RhinoPoint(new Point3d(i * 0.5, j * 0.5, i / 8.0)), null, ref pointFingerprint));
        }

        snapshot.SourceObjects[triangulate.Points] = points;
        snapshot.SourceFingerprints[triangulate.Points] = pointFingerprint;

        ulong zoneFingerprint = 29;
        snapshot.SourceObjects[zone.Boundaries] = new List<ResolvedSourceObject>
        {
            Resolve(zone.Boundaries, Square(-2.0, 0.0), "Site::Lawn", ref zoneFingerprint),
            Resolve(zone.Boundaries, Square(0.0, 2.0), "Site::Lawn", ref zoneFingerprint),
        };
        snapshot.SourceFingerprints[zone.Boundaries] = zoneFingerprint;
        configureTerrain?.Invoke(terrain, new TerrainBuildSnapshotSources(snapshot));

        return new Fixture(terrain, snapshot);
    }

    private static Curve Square(double minX, double maxX) => new PolylineCurve(new[]
    {
        new Point3d(minX, -1.0, 0.0), new Point3d(maxX, -1.0, 0.0), new Point3d(maxX, 1.0, 0.0),
        new Point3d(minX, 1.0, 0.0), new Point3d(minX, -1.0, 0.0),
    });

    /// <summary>Lets a test add source geometry for its own cards: null on the first call (before the
    /// snapshot exists, to add cards), the snapshot on the second (to resolve their sources).</summary>
    internal sealed record TerrainBuildSnapshotSources(TerrainBuildSnapshot? Snapshot = null)
    {
        public void Add(SourceReferenceSet set, GeometryBase geometry)
        {
            ulong fingerprint = 41;
            Snapshot!.SourceObjects[set] = new List<ResolvedSourceObject> { Resolve(set, geometry, null, ref fingerprint) };
            Snapshot.SourceFingerprints[set] = fingerprint;
        }
    }

    internal static ResolvedSourceObject Resolve(SourceReferenceSet set, GeometryBase geometry, string? layerPath, ref ulong fingerprint)
    {
        Guid id = Guid.NewGuid();
        set.ObjectIds.Add(id);
        BoundingBox bbox = geometry.GetBoundingBox(true);
        fingerprint = unchecked((fingerprint * 397) ^ geometry.DataCRC(0));
        return new ResolvedSourceObject
        {
            ObjectId = id,
            LayerPath = layerPath,
            Geometry = geometry,
            LocalBoundingBox = bbox,
            WorldBoundingBox = bbox,
            GeometryDataCrc = geometry.DataCRC(0),
        };
    }
}
