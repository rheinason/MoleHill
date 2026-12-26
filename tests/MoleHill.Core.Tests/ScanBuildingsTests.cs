using MoleHill.Core.Analysis;
using MoleHill.Core.Engine;
using MoleHill.Core.Scan;
using Xunit;

namespace MoleHill.Core.Tests;

public sealed class ScanBuildingsTests
{
    private static ScanBuildings.Options Options(double scale = 1) => new()
    {
        MinimumArea = 20 * scale * scale, MinimumHeight = 2 * scale,
        FootprintTolerance = .5 * scale, RoofTolerance = .2 * scale,
    };

    private static (IndexedTriMesh Scan, ScanGround.Result Ground, int[] Colours) Scene(
        Func<double, double, double> roof, Func<double, double, bool>? footprint = null,
        double angle = 0, double scale = 1, double originX = 0, double originY = 0, bool green = false, double step = .25)
    {
        footprint ??= (u, v) => Math.Abs(u) <= 6 && Math.Abs(v) <= 4;
        int size = (int)Math.Round(20 / step) + 1;
        double cell = step * scale, cosine = Math.Cos(angle), sine = Math.Sin(angle);
        var surface = new double[size * size]; var ground = new double[surface.Length];
        var known = new bool[surface.Length]; var colours = new int[surface.Length];
        var xyz = new double[surface.Length * 3]; var faces = new List<int>();
        for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                int node = j * size + i;
                double x = i * step - 10, y = j * step - 10;
                double u = x * cosine + y * sine, v = -x * sine + y * cosine;
                ground[node] = (.02 * y + 1) * scale;
                known[node] = !footprint(u, v);
                surface[node] = known[node] ? ground[node] : roof(u, v) * scale;
                colours[node] = green ? 0x328432 : 0xA06040;
                xyz[node * 3] = originX + (x + 10) * scale;
                xyz[node * 3 + 1] = originY + (y + 10) * scale;
                xyz[node * 3 + 2] = surface[node];
                if (i + 1 < size && j + 1 < size)
                    faces.AddRange(new[] { node, node + 1, node + size + 1, node, node + size + 1, node + size });
            }
        var top = new ScanGrid(originX, originY, cell, size, size, surface);
        return (IndexedTriMesh.FromArrays(xyz, faces.ToArray()), new ScanGround.Result
        {
            Surface = top, Ground = top.WithValues(ground), Domain = Enumerable.Repeat(true, known.Length).ToArray(),
            IsGround = known, ObjectCount = 1, StepCount = 0, DomainArea = 400 * scale * scale,
            FilledArea = known.Count(value => !value) * cell * cell,
        }, colours);
    }

    [Theory]
    [InlineData(false, 1.0, .5)]
    [InlineData(true, 1.0, .5)]
    [InlineData(true, 1000.0, .5)]
    [InlineData(true, 1.0, 1.0)]
    public void Extract_SparsePlanarRoof_UsesTriangleSupportInsteadOfMinimumSampleCount(bool gable, double scale, double slope)
    {
        var scene = Scene((u, v) => gable ? 6 + slope * (4 - Math.Abs(v)) : 6, scale: scale);
        double[] xyz = gable
            ? new double[] { 4, 6, 6, 16, 6, 6, 4, 10, 6 + 4 * slope, 16, 10, 6 + 4 * slope, 4, 14, 6, 16, 14, 6 }
            : new double[] { 4, 6, 6, 16, 6, 6, 4, 14, 6, 16, 14, 6 };
        int[] faces = gable ? new[] { 0, 1, 3, 0, 3, 2, 2, 3, 5, 2, 5, 4 } : new[] { 0, 1, 3, 0, 3, 2 };
        var sparse = IndexedTriMesh.FromArrays(xyz.Select(v => v * scale).ToArray(), faces);
        var building = Assert.Single(ScanBuildings.Extract(sparse, scene.Ground, null, Options(scale)).Buildings);
        Assert.True(building.RoofKind == (gable ? ScanRoofKind.Gable : ScanRoofKind.Flat), building.Diagnostic);
        Assert.False(building.IsFallback);
        Assert.InRange(building.RoofRms / scale, 0, 1e-8);
        AssertWatertight(building.Solid);
    }

    [Fact]
    public void Extract_GableAgainstAFlatRoof_CrossesInAPointWithoutFoldedWalls()
    {
        // Along u = 1 the gable starts below the flat roof, passes it at |v| = 2 and stands over it at the ridge.
        var scene = Scene((u, v) => u < 1 ? 6 + .6 * (4 - Math.Abs(v)) : 7.2);
        var options = new ScanBuildings.Options
        {
            FindRoofs = true, MinimumArea = 20, MinimumHeight = 2, FootprintTolerance = .5, RoofTolerance = .3, MinimumRoofDetail = 2, MaximumRoofFaces = 12,
        };

        ScanBuildings.Building house = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, scene.Colours, options).Buildings);

        double[] xyz = house.Solid.Vertices;
        foreach (double side in new[] { -2.0, 2.0 })
            Assert.Contains(Enumerable.Range(0, house.Solid.VertexCount), i =>
                Math.Abs(xyz[i * 3] - 11) < .4 && Math.Abs(xyz[i * 3 + 1] - 10 - side) < .3 && Math.Abs(xyz[i * 3 + 2] - 7.2) < .1);
        // A folded wall comes out as loose triangles, 18 faces in all.
        Assert.InRange(house.PlanarFaces.Count, 9, 14);
    }

    [Fact]
    public void Coalesce_WallRunningBackOverItself_IsWrittenAsTriangles()
    {
        // Three of the four triangles between two crossing roofs, about their middle: a wall found in a scan.
        double[] xyz = { 1, 0, 0.137, 0, 0, 0.485, 2, 0, -0.047, 2, 0, 0, 0, 0, 0 };
        IndexedTriMesh crossed = IndexedTriMesh.FromArrays(xyz, new[] { 0, 1, 2, 0, 3, 4, 0, 4, 1 });
        IndexedTriMesh plain = IndexedTriMesh.FromArrays(new double[] { 0, 0, 0, 4, 0, 0, 4, 0, 3, 2, 0, 4, 0, 0, 3 }, new[] { 0, 1, 2, 0, 2, 3, 0, 3, 4 });

        Assert.Equal(3, ScanBuildingFaces.Coalesce(crossed, 1e-5).Count);
        Assert.Single(ScanBuildingFaces.Coalesce(plain, 1e-5));
    }

    [Fact]
    public void Extract_RetriangulatedRoof_FitsTheSameAreaInsteadOfDifferentCentroidLocations()
    {
        var scene = Scene((u, v) => 6);
        var xyz = new List<double> { 4, 6, 6, 16, 6, 6, 4, 14, 6, 16, 14, 6.12 };
        int[] faces = { 0, 1, 3, 0, 3, 2 };
        var coarse = Assert.Single(ScanBuildings.Extract(IndexedTriMesh.FromArrays(xyz.ToArray(), faces),
            scene.Ground, null, Options()).Buildings);
        var split = new List<int>();
        // Split only one triangle: changing its sampling density must not move the fitted plane.
        int center = xyz.Count / 3;
        for (int axis = 0; axis < 3; axis++)
            xyz.Add((xyz[axis] + xyz[3 + axis] + xyz[9 + axis]) / 3);
        split.AddRange(new[] { 0, 1, center, 1, 3, center, 3, 0, center, 0, 3, 2 });
        var refined = Assert.Single(ScanBuildings.Extract(IndexedTriMesh.FromArrays(xyz.ToArray(), split.ToArray()),
            scene.Ground, null, Options()).Buildings);
        Assert.False(coarse.IsFallback); Assert.False(refined.IsFallback);
        Assert.Equal(coarse.RoofKind, refined.RoofKind);
        Assert.Equal(coarse.EaveHeight, refined.EaveHeight, 8);
        Assert.Equal(coarse.RidgeHeight, refined.RidgeHeight, 8);
        AssertWatertight(refined.Solid);
    }

    [Theory]
    [InlineData(ScanRoofKind.Flat)]
    [InlineData(ScanRoofKind.Shed)]
    [InlineData(ScanRoofKind.Gable)]
    [InlineData(ScanRoofKind.Hip)]
    [InlineData(ScanRoofKind.HalfHip)]
    public void Extract_CanonicalRoof_RecoversTheRoofAsAWatertightVolume(ScanRoofKind kind)
    {
        double Roof(double u, double v) => kind switch
        {
            ScanRoofKind.Flat => 6,
            ScanRoofKind.Shed => 6 + .2 * v,
            ScanRoofKind.Gable => 6 + .5 * (4 - Math.Abs(v)),
            ScanRoofKind.Hip => 6 + .5 * Math.Min(4 - Math.Abs(v), 6 - Math.Abs(u)),
            _ => 6 + .5 * Math.Min(4 - Math.Abs(v), 2 + 6 - Math.Abs(u)),
        };
        var scene = Scene(Roof);
        ScanBuildings.Result result = ScanBuildings.Extract(scene.Scan, scene.Ground, scene.Colours, Options());
        ScanBuildings.Building building = Assert.Single(result.Buildings);
        Assert.Equal(kind, building.RoofKind);
        Assert.False(building.IsFallback);
        Assert.InRange(building.RoofRms, 0, .05);
        Assert.InRange(building.FootprintArea, 90, 105);
        Assert.InRange(building.GroundHeight, .90, .95);
        AssertWatertight(building.Solid);
        Assert.Equal(kind switch { ScanRoofKind.Flat or ScanRoofKind.Shed => 6, ScanRoofKind.Gable => 7, _ => 9 }, building.PlanarFaces.Count);
        var projector = new MeshHeightProjector(building.Solid.Vertices, building.Solid.VertexCount, building.Solid.Faces, building.Solid.FaceCount);
        for (double v = -3.5; v <= 3.5; v += .5)
            for (double u = -5.5; u <= 5.5; u += .5)
            {
                Assert.True(projector.TryGetHeightExtremes(u + 10, v + 10, .001, out double low, out double high));
                Assert.Equal(building.GroundHeight, low, 6);
                Assert.InRange(Math.Abs(high - Roof(u, v)), 0, .05);
            }
    }

    [Fact]
    public void Extract_CrossGableOnLFootprint_RetainsTheConcavityAndBothRidges()
    {
        bool Footprint(double u, double v) => Math.Abs(u) <= 6 && Math.Abs(v) <= 4 && (u <= -2 || v <= 0);
        double Roof(double u, double v) => 6 + .5 * Math.Max(2 - Math.Abs(u + 4), 2 - Math.Abs(v + 2));
        var scene = Scene(Roof, Footprint);
        var result = ScanBuildings.Extract(scene.Scan, scene.Ground, scene.Colours, Options());
        var building = Assert.Single(result.Buildings);
        Assert.Equal(ScanRoofKind.CrossGable, building.RoofKind);
        Assert.True(building.Footprints[0].Length >= 18);
        Assert.InRange(building.FootprintArea, 60, 72);
        AssertWatertight(building.Solid);
        var projector = new MeshHeightProjector(building.Solid.Vertices, building.Solid.VertexCount, building.Solid.Faces, building.Solid.FaceCount);
        Assert.False(projector.TryGetHeightExtremes(12, 12, .001, out _, out _));
        Assert.True(projector.TryGetHeightExtremes(6, 12, .001, out _, out double ridge));
        Assert.InRange(ridge, 6.99, 7.01);
    }

    [Theory]
    [InlineData(1.0, 0.0, 0.0)]
    [InlineData(1000.0, 0.0, 0.0)]
    [InlineData(1.0, 542000.0, 6789000.0)]
    public void Extract_RotatedGableAtDifferentUnitsAndOrigins_PreservesShape(double scale, double x, double y)
    {
        double angle = 27 * Math.PI / 180;
        var scene = Scene((u, v) => 6 + .5 * (4 - Math.Abs(v)), angle: angle, scale: scale, originX: x, originY: y);
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, Options(scale)).Buildings);
        Assert.Equal(ScanRoofKind.Gable, building.RoofKind);
        Assert.InRange(building.RidgeHeight / scale, 7.9, 8.1);
        Assert.InRange(building.RoofRms / scale, 0, .1);
        Assert.InRange(building.FootprintArea / (scale * scale), 90, 105);
        AssertWatertight(building.Solid);
    }

    [Fact]
    public void Extract_GreenRaisedCanopy_RejectsVegetation()
    {
        var scene = Scene((u, v) => 6 + Math.Sin(u * 4) * Math.Cos(v * 3), green: true);
        ScanBuildings.Result result = ScanBuildings.Extract(scene.Scan, scene.Ground, scene.Colours, Options());
        Assert.Empty(result.Buildings);
        Assert.Equal(1, result.RejectedVegetation);
    }

    [Fact]
    public void Extract_RotatedNoisyLBuilding_RetainsWingAndDominantFacadeDirections()
    {
        double angle = 27 * Math.PI / 180;
        bool Footprint(double u, double v) => Math.Abs(u) <= 6 + .15 * Math.Sin(v * 7) &&
            Math.Abs(v) <= 4 + .15 * Math.Sin(u * 8) && (u <= -2 || v <= 0);
        var scene = Scene((u, v) => 6, Footprint, angle);
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, Options()).Buildings);
        double[] loop = Assert.Single(building.Footprints);
        Assert.InRange(loop.Length / 3, 6, 8);
        Assert.InRange(building.FootprintArea, 60, 72);
        for (int i = 0; i < loop.Length; i += 3)
        {
            int next = (i + 3) % loop.Length;
            double direction = Math.Atan2(loop[next + 1] - loop[i + 1], loop[next] - loop[i]) - angle;
            Assert.InRange(Math.Abs(Math.Sin(2 * direction)), 0, .08);
        }
        AssertWatertight(building.Solid);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1000.0)]
    public void Extract_NoisyRotatedFacade_RecoversFourWallsInsteadOfRasterTeeth(double scale)
    {
        double angle = 27 * Math.PI / 180;
        bool Footprint(double u, double v) => Math.Abs(u) <= 6 + .18 * Math.Sin(v * 8) &&
            Math.Abs(v) <= 4 + .18 * Math.Sin(u * 7);
        var scene = Scene((u, v) => 6 + .5 * (4 - Math.Abs(v)), Footprint, angle, scale);
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, Options(scale)).Buildings);
        double[] loop = Assert.Single(building.Footprints);
        Assert.Equal(12, loop.Length);
        Assert.InRange(building.FootprintArea / (scale * scale), 90, 105);
        Assert.Equal(ScanRoofKind.Gable, building.RoofKind);
        for (int i = 0; i < loop.Length; i += 3)
        {
            int next = (i + 3) % loop.Length;
            double direction = Math.Atan2(loop[next + 1] - loop[i + 1], loop[next] - loop[i]) - angle;
            Assert.InRange(Math.Abs(Math.Sin(2 * direction)), 0, .06);
        }
        AssertWatertight(building.Solid);
    }

    [Fact]
    public void Extract_PlanarGreenTurfRoof_DoesNotRejectABuildingForItsColour()
    {
        var scene = Scene((u, v) => 6 + .5 * (4 - Math.Abs(v)), green: true);
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, scene.Colours, Options()).Buildings);
        Assert.Equal(ScanRoofKind.Gable, building.RoofKind);
        AssertWatertight(building.Solid);
    }

    [Fact]
    public void Extract_SmoothDomeWithoutColour_RejectsACollectionOfSmallTangentPatches()
    {
        var scene = Scene((u, v) => 6 + 3 * Math.Sqrt(Math.Max(0, 1 - (u * u + v * v) / 25)),
            (u, v) => u * u + v * v < 25);
        ScanBuildings.Result result = ScanBuildings.Extract(scene.Scan, scene.Ground, null, Options());
        Assert.Empty(result.Buildings);
    }

    [Fact]
    public void Extract_ConcaveRoofEnvelope_UsesMeasuredPlaneArrangement()
    {
        double Roof(double u, double v) => 6 + Math.Max(.5 * (4 - Math.Abs(v)), 1.5);
        var scene = Scene(Roof);
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, Options()).Buildings);
        Assert.Equal(ScanRoofKind.PlaneArrangement, building.RoofKind);
        Assert.False(building.IsFallback);
        Assert.InRange(building.RoofRms, 0, .05);
        AssertWatertight(building.Solid);
        var projector = new MeshHeightProjector(building.Solid.Vertices, building.Solid.VertexCount, building.Solid.Faces, building.Solid.FaceCount);
        for (double v = -3.5; v <= 3.5; v += .5)
        {
            Assert.True(projector.TryGetHeightExtremes(10, v + 10, .001, out _, out double high));
            Assert.InRange(Math.Abs(high - Roof(0, v)), 0, .05);
        }
    }

    [Fact]
    public void Extract_InsufficientRoofModelBudget_FlagsMedianExtrusionFallback()
    {
        var scene = Scene((u, v) => u < 4 ? 6 : 9 + .4 * v);
        var options = new ScanBuildings.Options
        {
            MinimumArea = 20, MinimumHeight = 2, FootprintTolerance = .5, RoofTolerance = .2, MaximumPlanes = 1,
        };
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, options).Buildings);
        Assert.True(building.IsFallback);
        Assert.Contains("fallback", building.Diagnostic);
        Assert.InRange(building.RidgeHeight, 5.99, 6.01);
        Assert.True(building.RoofRms > .2);
        AssertWatertight(building.Solid);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1000.0)]
    public void Extract_LimitedRoofDetail_KeepsSimplePitchedFallbackAndReportsItsError(double scale)
    {
        var scene = Scene((u, v) => 6 + .5 * (4 - Math.Abs(v)) + (Math.Abs(u) < 1 && Math.Abs(v) < 3 ? 1 : 0), scale: scale);
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, new()
        {
            MinimumArea = 20 * scale * scale, MinimumHeight = 2 * scale,
            FootprintTolerance = .5 * scale, RoofTolerance = .1 * scale,
            MinimumRoofDetail = 2 * scale, MaximumRoofFaces = 2,
        }).Buildings);
        Assert.Equal(ScanRoofKind.Gable, building.RoofKind);
        Assert.True(building.IsFallback);
        Assert.True(building.IsApproximateRoof);
        Assert.Equal(7, building.PlanarFaces.Count);
        Assert.InRange(building.RidgeHeight / scale, 7.8, 8.2);
        Assert.True(building.RoofWithinToleranceShare < .9);
        Assert.Contains("approximate", building.Diagnostic);
        AssertWatertight(building.Solid);
    }

    [Fact]
    public void Extract_TwoRoofLevels_ReconstructsTheirStepAsTwoClosedParts()
    {
        var scene = Scene((u, v) => u < 4 ? 6 : 9 + .4 * v);
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, Options()).Buildings);
        Assert.Equal(ScanRoofKind.Composite, building.RoofKind);
        Assert.InRange(building.RoofRms, 0, .05);
        AssertWatertight(building.Solid);
        var projector = new MeshHeightProjector(building.Solid.Vertices, building.Solid.VertexCount, building.Solid.Faces, building.Solid.FaceCount);
        Assert.True(projector.TryGetHeightExtremes(10, 10, .001, out _, out double lowRoof));
        Assert.Equal(6, lowRoof, 6);
        Assert.True(projector.TryGetHeightExtremes(15, 10, .001, out _, out double highRoof));
        Assert.Equal(9, highRoof, 6);
    }

    private static ScanBuildings.Options NativeOptions() => new()
    {
        MinimumArea = 20, MinimumHeight = 2, FootprintTolerance = .5, RoofTolerance = .2,
        MinimumRoofDetail = 2, MaximumRoofFaces = 12,
    };

    private static void AssertRoof(ScanBuildings.Building building, Func<double, double, double> roof, Func<double, double, bool> footprint)
    {
        var projector = new MeshHeightProjector(building.Solid.Vertices, building.Solid.VertexCount, building.Solid.Faces, building.Solid.FaceCount);
        var bad = new List<string>();
        for (double u = -5.75; u <= 5.75; u += .5)
            for (double v = -3.75; v <= 3.75; v += .5)
                // Where the roof steps, the scan's own triangles straddle the step; probe either side of it.
                if (footprint(u, v) && new[] { (.3, 0.0), (-.3, 0.0), (0.0, .3), (0.0, -.3) }.All(d => Math.Abs(roof(u + d.Item1, v + d.Item2) - roof(u, v)) < .3))
                {
                    Assert.True(projector.TryGetHeightExtremes(u + 10, v + 10, .001, out _, out double high));
                    if (Math.Abs(high - roof(u, v)) > .05) bad.Add($"({u}, {v}) {high:F2}/{roof(u, v):F2}");
                }
        Assert.True(bad.Count == 0, building.Diagnostic + " Wrong heights at " + string.Join(", ", bad));
    }

    [Fact]
    public void Extract_GableHouseWithLowerFlatAnnex_GivesEachPartItsOwnRoof()
    {
        // The main roof used to run on over the annex: one simple roof per building, flagged approximate.
        double Roof(double u, double v) => u < 2 ? 6 + .5 * (4 - Math.Abs(v)) : 4.5;
        bool Footprint(double u, double v) => Math.Abs(u) <= 6 && Math.Abs(v) <= 4;
        var scene = Scene(Roof, Footprint);
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, NativeOptions()).Buildings);
        Assert.Equal(ScanRoofKind.Composite, building.RoofKind);
        Assert.False(building.IsFallback, building.Diagnostic);
        Assert.InRange(building.RoofRms, 0, .05);
        AssertWatertight(building.Solid);
        AssertRoof(building, Roof, Footprint);
    }

    [Fact]
    public void Extract_LShapedHippedHouseAroundALowerFlatBlock_JoinsTheWingsInValleys()
    {
        // The leg's roof reaches into the main wing up to its ridge, where the higher roof wins; the flat
        // block in the inner corner is what no single arrangement of the measured planes explains.
        double Main(double u, double v) => 6 + .5 * Math.Min(2 - Math.Abs(v + 2), 6 - Math.Abs(u));
        double Leg(double u, double v) => 6 + .5 * Math.Min(2 - Math.Abs(u - 4), 4 - v);
        double Roof(double u, double v) => v > 0 && u < 2 ? 4.5 :
            Math.Max(v <= 0 ? Main(u, v) : double.NegativeInfinity, u >= 2 && v >= -2 ? Leg(u, v) : double.NegativeInfinity);
        bool Footprint(double u, double v) => Math.Abs(u) <= 6 && Math.Abs(v) <= 4;
        var scene = Scene(Roof, Footprint);
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, NativeOptions()).Buildings);
        Assert.Equal(ScanRoofKind.Composite, building.RoofKind);
        Assert.False(building.IsFallback, building.Diagnostic);
        AssertRoof(building, Roof, Footprint);
        Assert.InRange(building.RoofRms, 0, .05);
        AssertWatertight(building.Solid);
        // Valleys, not walls: a step between the wings would be a face without plan area standing on the eaves.
        var walls = building.PlanarFaces.Where(face => face.Loops[0].Where((_, k) => k % 3 == 2).Min() > 5.5 &&
            Math.Abs(Enumerable.Range(0, face.Loops[0].Length / 3).Sum(i =>
            {
                double[] loop = face.Loops[0];
                int a = i * 3, b = (a + 3) % loop.Length;
                return loop[a] * loop[b + 1] - loop[b] * loop[a + 1];
            })) <= 1e-6).ToArray();
        Assert.True(walls.Length == 0, building.Diagnostic + " Steps: " + string.Join(" / ", walls.Select(face =>
            string.Join(" ", Enumerable.Range(0, face.Loops[0].Length / 3).Select(i => $"({face.Loops[0][i * 3] - 10:F2},{face.Loops[0][i * 3 + 1] - 10:F2},{face.Loops[0][i * 3 + 2]:F2})")))));
    }

    [Theory]
    [InlineData(0.0, 1, 1)]
    [InlineData(2.0, 1, 1)]
    [InlineData(0.0, 2, 2)]
    [InlineData(2.0, 2, 2)]
    [InlineData(0.0, 0, 2)]
    public void Extract_RoofFaceBudget_IsIndependentOfDetailSuppression(double detail, int budget, int expectedFaces)
    {
        var scene = Scene((u, v) => 6 + .5 * (4 - Math.Abs(v)));
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, new()
        {
            MinimumArea = 20, MinimumHeight = 2, FootprintTolerance = .5, RoofTolerance = .2,
            MinimumRoofDetail = detail, MaximumRoofFaces = budget,
        }).Buildings);
        int upward = building.PlanarFaces.Count(face => face.Loops.Sum(loop =>
            Enumerable.Range(0, loop.Length / 3).Sum(i =>
            {
                int a = i * 3, b = (a + 3) % loop.Length;
                return (loop[a] - loop[0]) * (loop[b + 1] - loop[1]) -
                    (loop[b] - loop[0]) * (loop[a + 1] - loop[1]);
            })) > 1e-8);
        Assert.Equal(expectedFaces, upward);
        Assert.Equal(budget == 1, building.IsFallback);
        AssertWatertight(building.Solid);
    }

    [Fact]
    public void Extract_ApproximateRoof_ExplainsMajorityAndReportsSelectedShellFit()
    {
        var scene = Scene((u, v) => 6 + .5 * (4 - Math.Abs(v)) + (Math.Abs(u) < 1 && Math.Abs(v) < 3 ? 1 : 0));
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, new()
        {
            MinimumArea = 20, MinimumHeight = 2, FootprintTolerance = .5, RoofTolerance = .1,
            MinimumRoofDetail = 2, MaximumRoofFaces = 2,
        }).Buildings);
        Assert.True(building.IsApproximateRoof);
        Assert.InRange(building.RoofWithinToleranceShare, .5, .9);
        Assert.Contains("Selected shell:", building.Diagnostic);
        Assert.Contains("coverage", building.Diagnostic);
        Assert.InRange(building.RoofRms, .1, .5);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public void Extract_RoofFaceBudget_CountsVerticalRoofSteps(int budget, bool fallback)
    {
        var scene = Scene((u, v) => u < 4 ? 6 : 9 + .4 * v);
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, new()
        {
            MinimumArea = 20, MinimumHeight = 2, FootprintTolerance = .5, RoofTolerance = .2,
            MaximumRoofFaces = budget,
        }).Buildings);
        Assert.Equal(fallback, building.IsFallback);
        if (!fallback) Assert.Equal(ScanRoofKind.Composite, building.RoofKind);
        AssertWatertight(building.Solid);
    }

    [Fact]
    public void Extract_CourtyardBuilding_RetainsTheHoleInTheClosedSolid()
    {
        var scene = Scene((u, v) => 6,
            (u, v) => Math.Abs(u) <= 6 && Math.Abs(v) <= 4 && (Math.Abs(u) >= 1.5 || Math.Abs(v) >= 1.5));
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, Options()).Buildings);
        Assert.Equal(2, building.Footprints.Count);
        AssertWatertight(building.Solid);
        var projector = new MeshHeightProjector(building.Solid.Vertices, building.Solid.VertexCount, building.Solid.Faces, building.Solid.FaceCount);
        Assert.False(projector.TryGetHeightExtremes(10, 10, .001, out _, out _));
        Assert.True(projector.TryGetHeightExtremes(6, 10, .001, out _, out double high));
        Assert.Equal(6, high, 6);
    }

    [Fact]
    public void Extract_DiagonallyTouchingCourtyards_ClosesTheNonManifoldContact()
    {
        bool Footprint(double u, double v) => Math.Abs(u) <= 6 && Math.Abs(v) <= 4 &&
            !(u >= -2 && u <= 0 && v >= -2 && v <= 0) && !(u >= .25 && u <= 2.25 && v >= .25 && v <= 2.25);
        var scene = Scene((u, v) => 6, Footprint);
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, Options()).Buildings);
        Assert.Equal(ScanRoofKind.Flat, building.RoofKind);
        AssertWatertight(building.Solid);
    }

    [Fact]
    public void Extract_NoisyGable_RecoversTheMeasuredPlanes()
    {
        var scene = Scene((u, v) => 6 + .5 * (4 - Math.Abs(v)) + .025 * Math.Sin(u * 2.3) * Math.Cos(v * 3.1));
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, Options()).Buildings);
        Assert.Equal(ScanRoofKind.Gable, building.RoofKind);
        Assert.InRange(building.PlanarShare, .9, 1.000001);
        Assert.InRange(building.RoofRms, 0, .05);
        AssertWatertight(building.Solid);
    }

    [Fact]
    public void Extract_FlatRoofWithDrainageFallAndNoise_RetainsTheFlatRoofKind()
    {
        var scene = Scene((u, v) => 6 + .01 * u + .025 * Math.Sin(u * 2.3) * Math.Cos(v * 3.1));
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, Options()).Buildings);
        Assert.Equal(ScanRoofKind.Flat, building.RoofKind);
        Assert.InRange(building.RoofRms, 0, .05);
        Assert.Equal(6, building.PlanarFaces.Count);
        AssertWatertight(building.Solid);
    }

    [Fact]
    public void Extract_RoughCanopyWithoutColour_RejectsNonPlanarGeometry()
    {
        var scene = Scene((u, v) => 6 + Math.Sin(u * 4) * Math.Cos(v * 3));
        ScanBuildings.Result result = ScanBuildings.Extract(scene.Scan, scene.Ground, null, Options());
        Assert.Empty(result.Buildings);
        Assert.Equal(1, result.RejectedGeometry);
    }

    [Fact]
    public void Build_BuildingsEnabled_ProducesContextWithoutChangingTerrainInputs()
    {
        var scene = Scene((u, v) => 6 + .5 * (4 - Math.Abs(v)));
        ScanTerrainPipeline.Options Pipeline(bool buildings) => new()
        {
            Ground = new() { CellSize = .25, SmallestObject = 2, LargestObject = 48, InitialThreshold = .3, MaximumThreshold = 4, Margin = .5, MinimumObjectArea = 20 },
            GroundSpacing = 1, PlanTolerance = .5, Buildings = buildings ? Options() : null,
        };
        ScanTerrainPipeline.Result with = ScanTerrainPipeline.Build(scene.Scan, null, Pipeline(true));
        ScanTerrainPipeline.Result without = ScanTerrainPipeline.Build(scene.Scan, null, Pipeline(false));
        var building = Assert.Single(with.Buildings!.Buildings);
        Assert.Equal(ScanRoofKind.Gable, building.RoofKind);
        Assert.Equal(without.Reference.Vertices, with.Reference.Vertices);
        Assert.Equal(without.Reference.Faces, with.Reference.Faces);
        Assert.Empty(with.FixedBreaklines);
        AssertWatertight(building.Solid);
    }

    [Theory]
    [InlineData(ScanRoofKind.Hip)]
    [InlineData(ScanRoofKind.HalfHip)]
    public void Build_CoarseRoofAndInferredGround_RecoversBothEndFacets(ScanRoofKind kind)
    {
        double Roof(double u, double v) => 6 + .5 * Math.Min(4 - Math.Abs(v), (kind == ScanRoofKind.HalfHip ? 2 : 0) + 6 - Math.Abs(u));
        var scene = Scene(Roof, step: .5);
        var result = ScanTerrainPipeline.Build(scene.Scan, null, new()
        {
            Ground = new() { CellSize = .5, SmallestObject = 2, LargestObject = 48, InitialThreshold = .3, MaximumThreshold = 4, Margin = .5, MinimumObjectArea = 20 },
            GroundSpacing = 1, PlanTolerance = .5,
            Buildings = new() { MinimumArea = 20, MinimumHeight = 2, FootprintTolerance = .5, RoofTolerance = .3 },
        });
        var building = Assert.Single(result.Buildings!.Buildings);
        Assert.Equal(kind, building.RoofKind);
        var projector = new MeshHeightProjector(building.Solid.Vertices, building.Solid.VertexCount, building.Solid.Faces, building.Solid.FaceCount);
        foreach (double u in new[] { -5.0, 5.0 })
        {
            Assert.True(projector.TryGetHeightExtremes(u + 10, 10, .001, out _, out double high));
            Assert.InRange(Math.Abs(high - Roof(u, 0)), 0, .05);
        }
        AssertWatertight(building.Solid);
    }

    [Fact]
    public void Extract_RoofStepWithVerticalFaces_PreservesAttachedWings()
    {
        var scene = Scene((u, v) => u < 0 ? 5 : 8, angle: .31);
        var building = Assert.Single(ScanBuildings.Extract(scene.Scan, scene.Ground, null, Options()).Buildings);
        Assert.False(building.Separated);
        Assert.True(building.HasFacadeSupport);
        AssertWatertight(building.Solid);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(1000, .39)]
    public void Extract_RoughBridgeBetweenRotatedNeighbours_SeparatesTwoClosedHousesWithoutHints(double scale, double angle)
    {
        var scene = Scene((u, v) => Math.Abs(u) >= 2 ? 7 - .3 * Math.Abs(v) : 6 + Math.Sin(u * 6) * Math.Cos(v * 5),
            (u, v) => Math.Abs(u) <= 8 && Math.Abs(v) <= (Math.Abs(u) >= 2 ? 4 : 1),
            angle: angle, scale: scale, originX: 520000 * scale, originY: 6800000 * scale);
        var result = ScanBuildings.Extract(scene.Scan, scene.Ground, null, Options(scale));
        Assert.Equal(2, result.Buildings.Count);
        Assert.Equal(2, result.CandidateCount);
        Assert.All(result.Buildings, house =>
        {
            Assert.True(house.Separated);
            Assert.True(house.HasFacadeSupport);
            Assert.False(house.HasFootprintHint);
            Assert.InRange(house.FootprintArea / (scale * scale), 37, 56);
            AssertWatertight(house.Solid);
        });
    }

    [Fact]
    public void Extract_CloudWithOnlyTopReturns_UsesHintsOnlyWhereTwoMeasuredRoofsAgree()
    {
        var scene = Scene((u, v) => Math.Abs(u) >= 2 ? 7 : 6 + Math.Sin(u * 6) * Math.Cos(v * 5),
            (u, v) => Math.Abs(u) <= 8 && Math.Abs(v) <= (Math.Abs(u) >= 2 ? 4 : 1));
        var cloud = new ScanPointCloud(scene.Scan.Vertices);
        ScanBuildings.Result Run(params double[][] hints) => ScanBuildings.Extract(scene.Scan, scene.Ground, null,
            new ScanBuildings.Options
            {
                MinimumArea = 20, MinimumHeight = 2, FootprintTolerance = .5, RoofTolerance = .2,
                FootprintHints = hints
            }, cloud: cloud);
        double[] left = { 2, 6, 8, 6, 8, 14, 2, 14 };
        double[] right = { 12, 6, 18, 6, 18, 14, 12, 14 };
        var plain = Assert.Single(Run().Buildings);
        Assert.False(plain.HasFacadeSupport);
        var stale = Assert.Single(Run(left, right.Select(v => v + 20).ToArray(), new[] { 1d, 2, 3 }).Buildings);
        Assert.Equal(plain.Solid.Vertices, stale.Solid.Vertices);
        var matched = Run(left, right);
        Assert.Equal(2, matched.Buildings.Count);
        Assert.All(matched.Buildings, house =>
        {
            Assert.True(house.HasFootprintHint);
            Assert.False(house.HasFacadeSupport);
            Assert.True(house.Separated);
            Assert.InRange(house.RidgeHeight, 6.98, 7.02);
        });
    }

    [Fact]
    public void Extract_CloudWithIntermediateWallReturns_CorroboratesRoof()
    {
        var scene = Scene((u, v) => 7);
        var points = scene.Scan.Vertices.ToList();
        for (double x = 4; x <= 16; x += .25)
            for (double z = 2; z <= 6; z += .5)
            {
                points.AddRange(new[] { x, 6, z });
                points.AddRange(new[] { x, 14, z });
            }
        var result = ScanBuildings.Extract(scene.Scan, scene.Ground, null, Options(), cloud: new ScanPointCloud(points.ToArray()));
        Assert.True(Assert.Single(result.Buildings).HasFacadeSupport);
    }

    [Fact]
    public void Extract_CancelledBeforeWork_ThrowsWithoutReturningPartialBuildings()
    {
        var scene = Scene((u, v) => 6);
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        Assert.Throws<OperationCanceledException>(() => ScanBuildings.Extract(scene.Scan, scene.Ground, null, new()
        {
            MinimumArea = 20, MinimumHeight = 2, FootprintTolerance = .5, RoofTolerance = .2,
            CancellationToken = cancellation.Token,
        }));
    }

    private static void AssertWatertight(IndexedTriMesh mesh)
    {
        var edges = IndexedMeshTools.CreateEdgeKeyMap<(int Uses, int Direction)>();
        for (int f = 0; f < mesh.FaceCount; f++)
            for (int k = 0; k < 3; k++)
            {
                int a = mesh.Faces[f * 3 + k], b = mesh.Faces[f * 3 + (k + 1) % 3];
                Assert.NotEqual(a, b);
                long key = ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
                edges.TryGetValue(key, out var entry);
                edges[key] = (entry.Uses + 1, entry.Direction + (a < b ? 1 : -1));
            }
        Assert.NotEmpty(edges);
        Assert.All(edges.Values, edge => { Assert.Equal(2, edge.Uses); Assert.Equal(0, edge.Direction); });
    }
}
