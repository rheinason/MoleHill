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
    public void BuildUpOptions_ListNoneThenNames_AndKeepADeletedOne()
    {
        var missing = Guid.NewGuid();
        IReadOnlyList<(string Key, string Label)> options = ZoneParameterCatalog.BuildUpOptions(new[] { Paving() }, missing);

        // New and Copy are the picker's buttons, so the list holds only build-ups to pick.
        Assert.Equal(new[] { "None", "Paving", "Deleted build-up (missing)" }, options.Select(option => option.Label));
        Assert.Equal(ZoneParameterCatalog.DefaultKey, options[0].Key);
    }

    [Fact]
    public void LayerDetails_ArePickers()
    {
        Assert.All(BuildUpParameterCatalog.DetailRows, row => Assert.NotEqual(ChoicePicker.None, row.Picker));
        Assert.Equal(ChoicePicker.MaterialSwatch, BuildUpParameterCatalog.DetailRows.Single(row => row.Key == "material").Picker);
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

    [Fact]
    public void Describe_SaysHowManyZonesAnEditReaches()
    {
        string Text(int users) => BuildUpParameterCatalog.Describe(Paving(), users, value => FormattableString.Invariant($"{value:0.0} m"));

        Assert.Equal(SummaryText.Join("0.3 m", "2 layers", "Not used"), Text(0));
        Assert.Equal(SummaryText.Join("0.3 m", "2 layers", "1 zone"), Text(1));
        Assert.Equal(SummaryText.Join("0.3 m", "2 layers", "3 zones"), Text(3));
    }

    [Fact]
    public void LayerPalette_GivesEachNewLayerAColourTheOthersDoNotHave()
    {
        var layers = new List<BuildUpLayer>();
        for (int i = 0; i < 6; i++)
            layers.Add(new BuildUpLayer { SectionColorArgb = BuildUpLayerPalette.Next(layers) });

        Assert.Equal(6, layers.Select(layer => layer.SectionColorArgb).Distinct().Count());
        BuildUpLayerPalette.Next(layers);
    }

    [Fact]
    public void BandHeights_AreToScale_ButKeepThinLayersVisible()
    {
        IReadOnlyList<float> heights = BuildUpBandHeights.Fit(new[] { 0.001, 0.3, 0.0, 0.6 }, 92f, 2f);

        Assert.Equal(new[] { 2f, 30f, 0f, 60f }, heights);
    }

    [Theory]
    [InlineData(new double[0])]
    [InlineData(new[] { 0.0, 0.0 })]
    public void BandHeights_WithoutAnyThickness_AreZero(double[] thicknesses) =>
        Assert.All(BuildUpBandHeights.Fit(thicknesses, 50f, 2f), height => Assert.Equal(0f, height));

    [Fact]
    public void BandHeights_MoreLayersThanFit_StillFillTheColumn() =>
        Assert.Equal(10f, BuildUpBandHeights.Fit(Enumerable.Repeat(0.1, 20).ToList(), 10f, 2f).Sum(), 3);

    [Fact]
    public void SectionKey_NamesALayerTwoBuildUpsShareOnce()
    {
        BuildUpLayer Layer(string name, int color, string? pattern = null, double thickness = 0.1) =>
            new() { Name = name, SectionColorArgb = color, SectionHatchPatternName = pattern, Thickness = thickness };

        IReadOnlyList<BuildUpLayer> key = TerrainAnalysisAnnotationBuilder.DescribeBuildUpKey(new[]
        {
            Layer("Setts", Stone),
            Layer("Sub-base", Sand, "Grid", 0.3),
            Layer("sub-base ", Sand, "grid", 0.2),
            Layer("Sub-base", Sand),
            Layer("Setts", Stone, "Solid"),
        });

        Assert.Equal(new[] { "Setts", "Sub-base", "Sub-base" }, key.Select(layer => layer.Name));
    }

    [Fact]
    public void KeyLayout_WideSection_SetsTheLayersInColumnsBesideTheLineSamples()
    {
        // Lines: 2.5 + 0.75 x 8 = 8.5 wide, then a gap of 1.5. Each layer column: 2.5 + 0.75 x 6 = 7.
        var (places, rows) = SectionKeyLayout.Arrange(new[] { "Proposed", "Existing" }, Enumerable.Repeat("Gravel", 3).ToList(), 30.0);

        Assert.Equal(2, rows);
        Assert.Equal(new SectionKeyLayout.Place[] { new(0, 10.0), new(1, 10.0), new(0, 18.5) }, places);
    }

    [Fact]
    public void KeyLayout_NarrowerSection_UsesMoreRowsBeforeItStacks()
    {
        var layers = Enumerable.Repeat("Gravel", 3).ToList();

        Assert.Equal(3, SectionKeyLayout.Arrange(new[] { "Proposed", "Existing" }, layers, 18.0).Rows);
        var (places, rows) = SectionKeyLayout.Arrange(new[] { "Proposed", "Existing" }, layers, 10.0);
        Assert.Equal(5, rows);
        Assert.Equal(new SectionKeyLayout.Place[] { new(2, 0.0), new(3, 0.0), new(4, 0.0) }, places);
    }

    [Fact]
    public void KeyLayout_WithoutBuildUps_KeepsTheLineRows() =>
        Assert.Equal(2, SectionKeyLayout.Arrange(new[] { "A", "B" }, Array.Empty<string>(), 5.0).Rows);

    [Theory]
    [InlineData(6.0, 0.8)]   // deep: the usual text-height spacing
    [InlineData(0.6, 0.2)]    // a layer: three spacings across it
    [InlineData(1200.0, 120.0)] // text far too small for the drawing: ten at most
    [InlineData(0.03, 0.1)]   // very thin: no finer than a tenth of the text height
    public void PatternScale_FitsTheLayersDepth(double depth, double spacing)
    {
        var patterns = new HatchPatternSnapshot(new Dictionary<string, HatchPatternEntry>
        {
            ["Grid"] = new(1, 0.5),
            ["Solid"] = new(0, 0.0),
        });

        Assert.Equal(spacing / 0.5, patterns.ResolveScaleForDepth("Grid", "Solid", 1.0, depth), 9);
        Assert.Equal(1.0, patterns.ResolveScaleForDepth("Solid", "Solid", 1.0, depth), 9);
    }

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

    [Theory]
    [InlineData(0.3)]
    [InlineData(300.0)] // the same layer in a millimetre document
    public void LayerSolidPattern_KeepsThreeSpacingsPerLayer_InAnyUnit(double thickness)
    {
        var patterns = new HatchPatternSnapshot(new Dictionary<string, HatchPatternEntry> { ["Grid"] = new(1, 0.5), ["Solid"] = new(0, 0.0) });

        Assert.Equal(3.0, thickness / (0.5 * patterns.ResolveScaleForLayer("Grid", "Solid", thickness)), 9);
        Assert.Equal(1.0, patterns.ResolveScaleForLayer(null, "Solid", thickness));
    }

    [Theory]
    [InlineData("Road", "Base", "Road::Base")]
    [InlineData("A::B", " Sub:::base ", "A:B::Sub:base")]
    [InlineData("", "::", "Build-up::Layer")]
    public void LayerSolidPath_IsAlwaysTwoLayersDeep(string buildUp, string layer, string path) =>
        Assert.Equal(path, TerrainBuildService.LayerSolidPath(new BuildUpDefinition { Name = buildUp }, new BuildUpLayer { Name = layer }));

    [Fact]
    public void LayerSolids_AreOffForANewTerrain() => Assert.False(new TerrainDefinition().ShowLayerSolids);

    [RhinoNativeFact]
    public void Build_LayerSolids_AreClosedAndHoldTheLayersVolume_OnlyWhenAskedFor()
    {
        ZoneOutputTests.Fixture fixture = ZoneOutputTests.CreateFixture(zone => zone.BuildUpId = Paving().Id, new[] { Paving() });
        var cache = new TerrainRuntimeCache();
        TerrainBuildResult without = new TerrainBuildService().Build(fixture.Snapshot, cache, TerrainBuildMode.Final);
        fixture.Terrain.ShowLayerSolids = true;
        TerrainBuildResult with = new TerrainBuildService().Build(fixture.Snapshot, cache, TerrainBuildMode.Final);

        Assert.DoesNotContain(without.ZoneObjects, item => item.Role == LayerRole.ZoneLayerSolids);
        List<GeneratedRhinoObject> solids = with.ZoneObjects.Where(item => item.Role == LayerRole.ZoneLayerSolids).ToList();
        Assert.Equal(new[] { "Lawn Setts", "Lawn Bedding" }, solids.Select(item => item.Name));
        Assert.EndsWith("::Zones::Build-ups::Paving::Setts", solids[0].LayerPath);
        Assert.Equal("Granite", solids[0].MaterialName);
        Assert.Equal(new[] { 0.8, 1.6 }, solids.Select(item => Math.Round(((Mesh)item.Geometry!).Volume(), 6)));
        Assert.All(solids, item =>
        {
            Assert.True(((Mesh)item.Geometry!).IsClosed);
            Assert.NotNull(TerrainRuntimeCacheCloner.CloneGeneratedObject(item).SectionFill);
        });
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
    public void Build_SeveralEarthworksCards_EachMeasureToTheirOwnSurface()
    {
        ZoneOutputTests.Fixture fixture = ZoneOutputTests.CreateFixture(
            zone => zone.BuildUpId = Paving().Id,
            new[] { Paving() },
            (terrain, sources) =>
            {
                if (sources.Snapshot != null)
                    return;
                terrain.Analyses.Add(new EarthworkAnalysisDefinition { MeasureTo = EarthworkSurface.Finished });
                terrain.Analyses.Add(new EarthworkAnalysisDefinition());
            });

        TerrainBuildResult build = new TerrainBuildService().Build(fixture.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);
        double CutOf(int card) =>
            build.AnalysisResults.Single(summary => summary.AnalysisId == fixture.Terrain.Analyses[card].Id).CutVolume;

        Assert.Equal(0.0, CutOf(0), 6);
        Assert.Equal(2.4, CutOf(1), 3);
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

        // Two zone pieces (Mesh per boundary is on) x two layers, plus a key box per layer: each a hatch in
        // its layer's colour with a closed outline drawn by layer.
        List<GeneratedRhinoObject> hatches = bands.Where(band => band.Geometry is Hatch).ToList();
        List<GeneratedRhinoObject> outlines = bands.Where(band => band.Geometry is Curve).ToList();
        Assert.True(hatches.Count >= 6, $"Expected at least 6 hatches, found {hatches.Count}.");
        Assert.Equal(hatches.Count, outlines.Count);
        Assert.All(outlines, outline => Assert.True(((Curve)outline.Geometry!).IsClosed));
        Assert.All(outlines, outline => Assert.Equal(GeneratedAppearanceSource.Layer, outline.AppearanceSource));
        Assert.Equal(new[] { Stone, Sand }.OrderBy(value => value), hatches.Select(band => band.ColorArgb!.Value).Distinct().OrderBy(value => value));
        Assert.Equal(
            new[] { "Setts", "Bedding" },
            build.AuxiliaryObjects.Select(item => item.Geometry).OfType<TextEntity>().Select(text => text.PlainText).Where(text => text is "Setts" or "Bedding"));
    }

    private static TerrainAnalysisSummary Earthworks(ZoneOutputTests.Fixture fixture)
    {
        TerrainBuildResult build = new TerrainBuildService().Build(fixture.Snapshot, new TerrainRuntimeCache(), TerrainBuildMode.Final);
        Guid id = fixture.Terrain.Analyses.Single().Id;
        return build.AnalysisResults.Single(summary => summary.AnalysisId == id);
    }
}
