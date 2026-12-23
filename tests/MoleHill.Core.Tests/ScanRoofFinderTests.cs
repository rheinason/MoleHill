using MoleHill.Core.Engine;
using MoleHill.Core.Processing;
using MoleHill.Core.Scan;
using Xunit;

namespace MoleHill.Core.Tests;

/// <summary>Finding roofs by shape and colour, and fitting them from few straight lines.</summary>
public sealed class ScanRoofFinderTests
{
    private const int Tiles = 0xA06040, Leaves = 0x3C6E28, Lawn = 0x5A7846;

    /// <summary>A lawn 40 x 30 at height 1 with <paramref name="raised"/> standing on it; NaN where nothing does.</summary>
    private static ScanBuildings.Result Extract(Func<double, double, (double Height, int Colour)> raised, double scale = 1, double originX = 0, bool part = false, double? chance = null)
    {
        const double Cell = 0.25;
        const int Columns = 161, Rows = 121;
        int count = Columns * Rows;
        double[] top = new double[count], xyz = new double[count * 3];
        var ground = Enumerable.Repeat(scale, count).ToArray();
        var colours = new int[count];
        var known = new bool[count];
        var faces = new List<int>();
        for (int row = 0; row < Rows; row++)
            for (int column = 0; column < Columns; column++)
            {
                int node = row * Columns + column;
                (double height, int colour) = raised(column * Cell, row * Cell);
                known[node] = double.IsNaN(height);
                top[node] = known[node] ? scale : height * scale;
                colours[node] = known[node] ? Lawn : colour;
                xyz[node * 3] = originX + column * Cell * scale;
                xyz[node * 3 + 1] = row * Cell * scale;
                xyz[node * 3 + 2] = top[node];
                if (column + 1 < Columns && row + 1 < Rows)
                    faces.AddRange(new[] { node, node + 1, node + Columns + 1, node, node + Columns + 1, node + Columns });
            }
        var surface = new ScanGrid(originX, 0, Cell * scale, Columns, Rows, top);
        return ScanBuildings.Extract(IndexedTriMesh.FromArrays(xyz, faces.ToArray()), new ScanGround.Result
        {
            Surface = surface, Ground = surface.WithValues(ground), Domain = Enumerable.Repeat(true, count).ToArray(), IsGround = known,
            ObjectCount = 1, StepCount = 0, DomainArea = 1200 * scale * scale, FilledArea = 0,
            Pieces = chance is double c ? new[] { new ScanPieceInfo(ScanPieceKind.Unsure, 1, 0, 0, c, 0) } : null,
            PieceOf = chance.HasValue ? known.Select(bare => bare ? -1 : 0).ToArray() : null,
        }, colours, new ScanBuildings.Options
        {
            FindRoofs = true, PartAtSteps = part, Metre = scale, MinimumArea = 20 * scale * scale, MinimumHeight = 2 * scale,
            FootprintTolerance = 0.5 * scale, RoofTolerance = 0.3 * scale, MaximumRoofFaces = 12,
        });
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1000.0)]
    public void Extract_HousesTouchingAtAStep_ArePartedOnlyWhenAsked(double scale)
    {
        static (double, int) Raised(double x, double y) => In(x, y, 8, 8, 18, 16) ? (6.2, 0x2E3034) : In(x, y, 18.1, 8, 28, 16) ? (4, 0x2E3034) : (double.NaN, Lawn);

        Assert.Single(Extract(Raised, scale, 0).Buildings);
        ScanBuildings.Result parted = Extract(Raised, scale, 0, part: true);

        Assert.Equal(2, parted.Buildings.Count);
        Assert.All(parted.Buildings, building => Assert.InRange(building.FootprintArea / (scale * scale), 60, 85));
    }

    private static bool In(double x, double y, double x0, double y0, double x1, double y1) => x >= x0 && x <= x1 && y >= y0 && y <= y1;

    /// <summary>A rough round crown, never the same slope for long.</summary>
    private static double Crown(double x, double y, double cx, double cy, double radius)
    {
        double away = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy));
        return away > radius ? double.NaN : 5 + 2 * Math.Cos(away / radius * 1.4) + 0.35 * (Math.Sin(4.1 * x + 1.3 * y) + Math.Sin(2.2 * y - 3.7 * x) + Math.Sin(4.6 * y + 0.9 * x));
    }

    private static void AssertWatertight(IndexedTriMesh mesh)
    {
        var edges = IndexedMeshTools.CreateEdgeKeyMap<int>();
        for (int f = 0; f < mesh.FaceCount; f++)
            for (int k = 0; k < 3; k++)
            {
                int a = mesh.Faces[f * 3 + k], b = mesh.Faces[f * 3 + (k + 1) % 3];
                long key = ((long)Math.Min(a, b) << 32) | (uint)Math.Max(a, b);
                edges[key] = edges.GetValueOrDefault(key) + 1;
            }
        Assert.NotEmpty(edges);
        Assert.All(edges.Values, uses => Assert.Equal(2, uses));
    }

    [Theory]
    [InlineData(1.0, 0.0)]
    [InlineData(1000.0, 0.0)]
    [InlineData(1.0, 500000.0)]
    public void Extract_LowHip_IsNotTakenForAGable(double scale, double originX)
    {
        // 0.2 rise over run: every point lies within tolerance of a gable, so only the slope tells them apart.
        ScanBuildings.Building house = Assert.Single(Extract((x, y) => In(x, y, 12, 10, 26, 20)
            ? (4 + 0.2 * Math.Min(Math.Min(x - 12, 26 - x), Math.Min(y - 10, 20 - y)), Tiles) : (double.NaN, 0), scale, originX).Buildings);
        Assert.Equal(ScanRoofKind.Hip, house.RoofKind);
        Assert.False(house.IsFallback);
        Assert.False(house.NeedsReview);
        AssertWatertight(house.Solid);
    }

    [Fact]
    public void Extract_Gable_KeepsOneRidge()
    {
        ScanBuildings.Building house = Assert.Single(Extract((x, y) =>
            In(x, y, 12, 10, 26, 20) ? (7 - 0.5 * Math.Abs(y - 15), Tiles) : (double.NaN, 0)).Buildings);
        Assert.Equal(ScanRoofKind.Gable, house.RoofKind);
        Assert.Equal(2, house.RoofPlaneCount);
        Assert.InRange(house.FootprintArea, 130, 155);
        AssertWatertight(house.Solid);
    }

    [Fact]
    public void Extract_GreenPaintedRoof_IsABuilding()
    {
        Assert.False(Assert.Single(Extract((x, y) =>
            In(x, y, 12, 10, 26, 20) ? (7 - 0.5 * Math.Abs(y - 15), Leaves) : (double.NaN, 0)).Buildings).NeedsReview);
    }

    [Fact]
    public void Extract_LoneTree_IsNeverACertainBuilding()
    {
        Assert.DoesNotContain(Extract((x, y) => (Crown(x, y, 20, 15, 5), Leaves)).Buildings, building => !building.NeedsReview);
    }

    [Fact]
    public void Extract_DoubtfulRoof_IsDroppedOnlyWhereThePieceIsUnlikelyToo()
    {
        // A dome of rock: smooth enough to be asked about, no roof.
        static (double, int) Rock(double x, double y)
        {
            double away = ((x - 20) * (x - 20) + (y - 15) * (y - 15)) / 36;
            return away < 1 ? (1 + 3.5 * Math.Pow(1 - away, .35) + .12 * Math.Sin(2.3 * x) * Math.Sin(1.9 * y), 0x7A7A78) : (double.NaN, Lawn);
        }

        Assert.True(Assert.Single(Extract(Rock).Buildings).NeedsReview);
        Assert.True(Assert.Single(Extract(Rock, chance: .8).Buildings).NeedsReview);
        ScanBuildings.Result dropped = Extract(Rock, chance: .02);
        Assert.Empty(dropped.Buildings);
        Assert.Contains("looks like a building", Assert.Single(dropped.Rejections).Reason);
    }

    [Fact]
    public void Extract_ClearRoof_IsKeptHoweverUnlikelyThePiece()
    {
        ScanBuildings.Result result = Extract((x, y) => In(x, y, 10, 10, 22, 18) ? (4 + .5 * (4 - Math.Abs(y - 14)), Tiles) : (double.NaN, Lawn), chance: 0);

        Assert.False(Assert.Single(result.Buildings).NeedsReview);
    }

    [Fact]
    public void Extract_TreeAgainstTheWall_IsTrimmedOffTheFootprint()
    {
        ScanBuildings.Building house = Extract((x, y) =>
        {
            if (In(x, y, 10, 10, 24, 20))
                return (7 - 0.5 * Math.Abs(y - 15), Tiles);
            return (Crown(x, y, 26.5, 15, 3.5), Tiles); // bare branches: colour does not give it away
        }).Buildings.MaxBy(building => building.FootprintArea)!;
        Assert.InRange(house.FootprintArea, 125, 158);
        Assert.True(house.Footprints[0].Where((_, i) => i % 3 == 0).Max() < 26);
    }

    [Fact]
    public void Extract_HousesJoinedByANarrowContact_AreSeparateBuildings()
    {
        ScanBuildings.Result result = Extract((x, y) =>
            In(x, y, 4, 8, 16, 18) ? (7 - 0.5 * Math.Abs(y - 13), Tiles) :
            In(x, y, 20, 12, 34, 22) ? (8 - 0.5 * Math.Abs(y - 17), Tiles) :
            In(x, y, 16, 14, 20, 15.25) ? (5, Tiles) : (double.NaN, 0));
        Assert.Equal(2, result.Buildings.Count);
        Assert.All(result.Buildings, building => Assert.Equal(ScanRoofKind.Gable, building.RoofKind));
    }

    [Fact]
    public void Extract_RaisedBankOfGrass_IsNeverACertainBuilding()
    {
        Assert.DoesNotContain(Extract((x, y) => In(x, y, 0, 0, 40, 9)
            ? (1 + 0.45 * (9 - y) + 0.15 * Math.Sin(1.7 * x) * Math.Cos(2.3 * y), Lawn) : (double.NaN, 0)).Buildings, building => !building.NeedsReview);
    }
}
