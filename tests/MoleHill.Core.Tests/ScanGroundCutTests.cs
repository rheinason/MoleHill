using MoleHill.Core.Scan;
using Xunit;

namespace MoleHill.Core.Tests;

public sealed class ScanGroundCutTests
{
    private const int Size = 161;
    private const double Cell = .25;

    private static bool[] Cut(Func<double, double, double> height, double unit = 1)
    {
        var top = new double[Size * Size];
        for (int node = 0; node < top.Length; node++)
            top[node] = height(node % Size * Cell, node / Size * Cell) * unit;
        return ScanGroundCut.Objects(top, Size, Size, Cell * unit, new ScanGroundCut.Settings { Metre = unit }, default);
    }

    private static bool At(bool[] objects, double x, double y) => objects[(int)(y / Cell) * Size + (int)(x / Cell)];

    [Theory]
    [InlineData(1)]
    [InlineData(1000)]
    public void Objects_RoofRunningIntoTheHillOnOneSide_IsPartedFromIt(double unit)
    {
        // Walls on three sides; on the fourth the scan ran the eave down to the ground over 5 m.
        bool[] objects = Cut((x, y) =>
        {
            if (y is < 14 or > 24 || x < 10) return 0;
            return x <= 24 ? 4 : x < 29 ? 4 * (29 - x) / 5 : 0;
        }, unit);

        Assert.True(At(objects, 17, 19));
        Assert.False(At(objects, 35, 19));
        Assert.False(At(objects, 17, 8));
    }

    [Fact]
    public void Objects_TerraceBehindOneWall_StaysGround()
    {
        bool[] objects = Cut((x, _) => x < 20 ? 3 : 0);

        Assert.DoesNotContain(true, objects);
    }

    [Fact]
    public void Objects_ManyHouses_DoNotTurnTheSiteIntoOneObject()
    {
        bool[] objects = Cut((x, y) => x % 13 is > 3 and < 10 && y % 13 is > 3 and < 10 ? 4 : 0);

        Assert.True(At(objects, 6.5, 6.5));
        Assert.False(At(objects, 1, 1));
        Assert.False(At(objects, 14, 20));
    }

    [Fact]
    public void Lift_TerrainDiffersFromTheTraceAtAnEnd_KeepsTheTracedJoinHeight()
    {
        var raw = Enumerable.Range(0, 21).SelectMany(i => new[] { 10 * Math.Cos(i * .05), 10 * Math.Sin(i * .05), 1.0 }).ToArray();
        Assert.True(ScanAlignmentFitter.TryPlan(raw, 0, 20, .05, out ScanAlignmentFitter.Plan plan, out _));

        ScanCurvePiece[] pieces = ScanAlignmentFitter.Lift(raw, 0, 20, plan, .25, .05, .05, default, (_, _) => 1.4).ToArray();

        Assert.Equal(1.0, pieces[0].Start.Z, 9);
        Assert.Equal(1.0, pieces[^1].End.Z, 9);
    }
}
