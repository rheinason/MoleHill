using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using MoleHill.Rhino.Services;
using Rhino.Geometry;
using Xunit;

namespace MoleHill.Rhino.Tests;

/// <summary>
/// Build-ups (backlog B35 step 4): a document library of layered build-ups that zones reference, measured
/// straight down in Z, with formation meshes, per-layer quantities, Earthworks to formation and section bands.
/// </summary>
public sealed class BuildUpTests
{
    private const int Sand = unchecked((int)0xFFD8B865);
    private const int Stone = unchecked((int)0xFF808080);

    private static BuildUpDefinition Paving() => new()
    {
        Id = Guid.Parse("b0b0b0b0-0000-0000-0000-000000000001"),
        Name = "Paving",
        Layers =
        {
            new BuildUpLayer { Name = "Setts", Thickness = 0.1, MaterialName = "Granite", SectionColorArgb = Stone },
            new BuildUpLayer { Name = "Bedding", Thickness = 0.2, SectionColorArgb = Sand },
        }
    };

    // ---- Model and library ----

    [Fact]
    public void TotalThickness_IgnoresNegativeAndNonFiniteLayers()
    {
        BuildUpDefinition buildUp = Paving();
        buildUp.Layers.Add(new BuildUpLayer { Thickness = -1.0 });
        buildUp.Layers.Add(new BuildUpLayer { Thickness = double.NaN });

        Assert.Equal(0.3, buildUp.TotalThickness, 9);
    }

    [Fact]
    public void Library_RoundTripsThroughJson()
    {
        string json = BuildUpLibrarySerializer.Serialize(new[] { Paving() });
        BuildUpDefinition read = Assert.Single(BuildUpLibrarySerializer.Deserialize(json));

        Assert.Equal(Paving().Id, read.Id);
        Assert.Equal(new[] { "Setts", "Bedding" }, read.Layers.Select(layer => layer.Name));
        Assert.Equal(0.2, read.Layers[1].Thickness);
        Assert.Equal("Granite", read.Layers[0].MaterialName);
        Assert.Equal(Sand, read.Layers[1].SectionColorArgb);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Library_Missing_IsEmpty(string? json) =>
        Assert.Empty(BuildUpLibrarySerializer.Deserialize(json));

    [Fact]
    public void Library_FromANewerBuild_IsRefusedRatherThanRead()
    {
        string current = $"\"schemaVersion\": {BuildUpLibrarySerializer.SchemaVersion}";
        string json = BuildUpLibrarySerializer.Serialize(new[] { Paving() });
        Assert.Contains(current, json);
        json = json.Replace(current, $"\"schemaVersion\": {BuildUpLibrarySerializer.SchemaVersion + 1}");

        Assert.Throws<NotSupportedException>(() => BuildUpLibrarySerializer.Deserialize(json));
    }

    [Fact]
    public void UnitScaling_ScalesLayerThickness()
    {
        BuildUpDefinition buildUp = Paving();

        TerrainUnitScaler.Scale(new[] { buildUp }, 1000.0);

        Assert.Equal(100.0, buildUp.Layers[0].Thickness, 9);
        Assert.Equal(300.0, buildUp.TotalThickness, 9);
    }

    [Fact]
    public void UndoSnapshot_SeesALibraryOnlyEdit()
    {
        var before = new TerrainUndoSnapshot { Json = "[]", BuildUpsJson = "a" };
        var after = before with { BuildUpsJson = "b" };

        Assert.False(before.HasSameState(after));
    }

    [Fact]
    public void CaptureUsedBuildUps_CopiesOnlyWhatEnabledZonesUse()
    {
        BuildUpDefinition used = Paving();
        var unused = new BuildUpDefinition { Name = "Unused" };
        var disabledOnly = new BuildUpDefinition { Name = "Disabled" };
        var terrain = new TerrainDefinition
        {
            Zones =
            {
                new CollageZoneDefinition { BuildUpId = used.Id },
                new CollageZoneDefinition { BuildUpId = disabledOnly.Id, IsEnabled = false },
                new CollageZoneDefinition { BuildUpId = Guid.NewGuid() },
            }
        };

        Dictionary<Guid, BuildUpDefinition> captured =
            TerrainBuildSnapshotBuilder.CaptureUsedBuildUps(terrain, new[] { used, unused, disabledOnly });
        used.Layers[0].Thickness = 5.0;

        BuildUpDefinition copy = Assert.Single(captured.Values);
        Assert.Equal(0.1, copy.Layers[0].Thickness);
    }

    [Fact]
    public void BuildUpOptions_ListNoneThenNames_AndKeepADeletedOne_ThenNew()
    {
        var missing = Guid.NewGuid();
        IReadOnlyList<(string Key, string Label)> options = ZoneParameterCatalog.BuildUpOptions(new[] { Paving() }, missing);

        Assert.Equal(new[] { "None", "Paving", "Deleted build-up (missing)", "New build-up…" }, options.Select(option => option.Label));
        Assert.Equal(ZoneParameterCatalog.DefaultKey, options[0].Key);
        Assert.Equal(ZoneParameterCatalog.NewBuildUpKey, options[^1].Key);
    }

    [Fact]
    public void BuildUpRow_NewBuildUpChoice_LeavesTheZoneForThePanelToAssign()
    {
        ParameterDescriptor<CollageZoneDefinition> row = ZoneParameterCatalog.Rows.Single(item => item.Key == "buildUp");
        var zone = new CollageZoneDefinition { BuildUpId = Paving().Id };

        row.SetText!.Invoke(zone, ZoneParameterCatalog.NewBuildUpKey);

        Assert.Equal(Paving().Id, zone.BuildUpId);
    }

    [Fact]
    public void LayerRows_AreTheLineThenTheDetails()
    {
        Assert.Equal(new[] { "name", "thickness", "sectionColor" }, BuildUpParameterCatalog.LineRows.Select(row => row.Key));
        Assert.Equal(new[] { "material", "sectionPattern" }, BuildUpParameterCatalog.DetailRows.Select(row => row.Key));
        Assert.Equal(5, BuildUpParameterCatalog.LayerRows.Count);
    }

    [Fact]
    public void BuildUpRow_SetsAndClearsTheZonesReference()
    {
        ParameterDescriptor<CollageZoneDefinition> row = ZoneParameterCatalog.Rows.Single(item => item.Key == "buildUp");
        var zone = new CollageZoneDefinition();

        row.SetText!.Invoke(zone, Paving().Id.ToString());
        Assert.Equal(Paving().Id, zone.BuildUpId);
        row.SetText!.Invoke(zone, ZoneParameterCatalog.DefaultKey);
        Assert.Null(zone.BuildUpId);
    }

    [Fact]
    public void LayerRows_DeclareThicknessAsAModelLength() =>
        Assert.Equal(
            ParameterUnit.ModelLength,
            BuildUpParameterCatalog.LayerRows.Single(row => row.Key == "thickness").Unit);

    // ---- Build ----

    [RhinoNativeFact]
    public void Build_FormationIsTheZoneMovedStraightDown_OnItsOwnLayer()
    {
        ZoneOutputTests.Fixture fixture = ZoneOutputTests.CreateFixture(zone => zone.BuildUpId = Paving().Id, new[] { Paving() });

        TerrainBuildResult build = new TerrainBuildService().Build(fixture.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);
        GeneratedRhinoObject formation = Assert.Single(build.ZoneObjects, item => item.Role == LayerRole.ZoneFormation);
        BoundingBox zoneBox = BoundingBox.Empty;
        foreach (GeneratedRhinoObject zoneMesh in build.ZoneObjects.Where(item => item.Role == LayerRole.Zones))
            zoneBox.Union(zoneMesh.Geometry!.GetBoundingBox(true));
        BoundingBox formationBox = formation.Geometry!.GetBoundingBox(true);

        Assert.EndsWith("::Zones::Formation::Site::Lawn", formation.LayerPath);
        Assert.Equal(zoneBox.Min.Z - 0.3, formationBox.Min.Z, 6);
        Assert.Equal(zoneBox.Max.Z - 0.3, formationBox.Max.Z, 6);
        Assert.Equal(zoneBox.Min.X, formationBox.Min.X, 6);
        Assert.Equal(zoneBox.Max.X, formationBox.Max.X, 6);
    }

    [RhinoNativeFact]
    public void Build_LayerQuantities_ArePlanAreaTimesThickness()
    {
        ZoneOutputTests.Fixture fixture = ZoneOutputTests.CreateFixture(zone => zone.BuildUpId = Paving().Id, new[] { Paving() });

        TerrainBuildResult build = new TerrainBuildService().Build(fixture.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);
        ZoneAnalysisSummary summary = Assert.Single(build.ZoneAnalysisResults);

        Assert.Equal("Paving", summary.BuildUpName);
        Assert.Equal(0.3, summary.FormationDepth, 9);
        Assert.Equal(8.0, summary.PlanArea, 3);
        Assert.Equal(new[] { 0.8, 1.6 }, summary.BuildUpLayers.Select(layer => Math.Round(layer.Volume, 3)));
        Assert.Equal("Granite", summary.BuildUpLayers[0].MaterialName);
    }

    [RhinoNativeFact]
    public void Build_MissingBuildUp_IsReported_AndBuildsWithoutOne()
    {
        ZoneOutputTests.Fixture fixture = ZoneOutputTests.CreateFixture(zone => zone.BuildUpId = Guid.NewGuid());

        TerrainBuildResult build = new TerrainBuildService().Build(fixture.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);

        Assert.DoesNotContain(build.ZoneObjects, item => item.Role == LayerRole.ZoneFormation);
        Assert.Contains(build.Diagnostics, message => message.Contains("no longer has", StringComparison.Ordinal));
    }

    [RhinoNativeFact]
    public void Build_Earthworks_MeasureToFormation_DigsOutTheBuildUp()
    {
        // No reference: Earthworks estimates against the terrain's own base triangulation, which with no
        // modifier moving ground is the finished surface. So the finished figure is zero, and the formation
        // figure is exactly the build-up's volume: 8 m2 x 0.3 m.
        ZoneOutputTests.Fixture formation = ZoneOutputTests.CreateFixture(
            zone => zone.BuildUpId = Paving().Id,
            new[] { Paving() },
            (terrain, sources) => { if (sources.Snapshot == null) terrain.Analyses.Add(new EarthworkAnalysisDefinition()); });
        ZoneOutputTests.Fixture finished = ZoneOutputTests.CreateFixture(
            zone => zone.BuildUpId = Paving().Id,
            new[] { Paving() },
            (terrain, sources) => { if (sources.Snapshot == null) terrain.Analyses.Add(new EarthworkAnalysisDefinition { MeasureTo = EarthworkSurface.Finished }); });

        TerrainAnalysisSummary toFormation = Earthworks(formation);
        TerrainAnalysisSummary toFinished = Earthworks(finished);

        Assert.True(toFormation.EarthworkMeasuredToFormation);
        Assert.Equal(2.4, toFormation.CutVolume, 3);
        Assert.Equal(0.0, toFormation.FillVolume, 6);
        Assert.Null(toFinished.EarthworkMeasuredToFormation);
        Assert.Equal(0.0, toFinished.CutVolume, 6);
    }

    [RhinoNativeFact]
    public void Build_ZoneEarthworks_FollowTheCard()
    {
        ZoneOutputTests.Fixture fixture = ZoneOutputTests.CreateFixture(
            zone => zone.BuildUpId = Paving().Id,
            new[] { Paving() },
            (terrain, sources) => { if (sources.Snapshot == null) terrain.Analyses.Add(new EarthworkAnalysisDefinition()); });

        TerrainBuildResult build = new TerrainBuildService().Build(fixture.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);
        ZoneAnalysisSummary zone = Assert.Single(build.ZoneAnalysisResults);

        Assert.True(zone.EarthworkMeasuredToFormation);
        Assert.Equal(2.4, zone.CutVolume, 3);

        // Measuring to formation must not lower the zone mesh's cached arrays: sections and everything else
        // that reads them would then see the formation where the finished surface is (found live).
        foreach (GeneratedRhinoObject output in build.ZoneObjects.Where(item => item.Role == LayerRole.Zones))
        {
            var zoneMesh = (Mesh)output.Geometry!;
            Assert.True(MoleHill.Shared.RhinoGeometryConversions.TryExtractMeshData(zoneMesh, out double[] vertices, out _, out _, out _, out _));
            double maxZ = Enumerable.Range(0, vertices.Length / 3).Max(i => vertices[i * 3 + 2]);
            Assert.Equal(zoneMesh.GetBoundingBox(true).Max.Z, maxZ, 6);
        }
    }

    [RhinoNativeFact]
    public void Build_EditingTheBuildUp_RebuildsTheCachedZones()
    {
        ZoneOutputTests.Fixture fixture = ZoneOutputTests.CreateFixture(zone => zone.BuildUpId = Paving().Id, new[] { Paving() });
        var cache = new TerrainRuntimeCache();
        new TerrainBuildService().Build(fixture.Snapshot, cache, TerrainBuildMode.Final);

        fixture.Snapshot.BuildUps[Paving().Id].Layers[1].Thickness = 0.4;
        TerrainBuildResult rebuilt = new TerrainBuildService().Build(fixture.Snapshot, cache, TerrainBuildMode.Final);

        Assert.Equal(0.5, Assert.Single(rebuilt.ZoneAnalysisResults).FormationDepth, 9);
    }

    [RhinoNativeFact]
    public void Build_Section_DrawsABandPerLayerUnderEachZonePiece()
    {
        ZoneOutputTests.Fixture fixture = ZoneOutputTests.CreateFixture(
            zone => zone.BuildUpId = Paving().Id,
            new[] { Paving() },
            (terrain, sources) =>
            {
                if (sources.Snapshot == null)
                {
                    terrain.Annotations.Add(new TerrainSectionAnnotationDefinition { ShowCutFillRegions = false });
                    return;
                }

                var section = (TerrainSectionAnnotationDefinition)terrain.Annotations.Single();
                sources.Add(section.Sources, new LineCurve(new Point3d(-3.5, 0.0, 0.0), new Point3d(3.5, 0.0, 0.0)));
            });

        TerrainBuildResult build = new TerrainBuildService().Build(fixture.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);
        List<GeneratedRhinoObject> bands = build.AuxiliaryObjects.Where(item => item.Role == LayerRole.SectionsBuildUps).ToList();

        // Two zone pieces (Mesh per boundary is on) x two layers, each a hatch in its layer's colour.
        Assert.True(bands.Count >= 4, $"Expected at least 4 bands, found {bands.Count}.");
        Assert.All(bands, band => Assert.IsType<Hatch>(band.Geometry));
        Assert.Equal(new[] { Stone, Sand }.OrderBy(value => value), bands.Select(band => band.ColorArgb!.Value).Distinct().OrderBy(value => value));
    }

    private static TerrainAnalysisSummary Earthworks(ZoneOutputTests.Fixture fixture)
    {
        TerrainBuildResult build = new TerrainBuildService().Build(fixture.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);
        Guid id = fixture.Terrain.Analyses.Single().Id;
        return build.AnalysisResults.Single(summary => summary.AnalysisId == id);
    }
}
