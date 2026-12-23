using MoleHill.Core.Scan;
using Xunit;

namespace MoleHill.Core.Tests;

public class ScanWallTracerTests
{
    private const int Size = 121;
    private const double Cell = 0.25;

    private static readonly ScanWalls.Options Options = new()
    {
        MinimumHeight = .6, MinimumLength = 3, PlanTolerance = .25, VerticalTolerance = .1, SeePast = true,
    };

    /// <summary>A surface from a height at each place, all of it ground but where <paramref name="hidden"/> says otherwise.</summary>
    private static ScanGround.Result Ground(Func<double, double, double> height, Func<double, double, bool>? hidden = null, int size = Size, double cell = Cell)
    {
        var values = new double[size * size];
        var isGround = new bool[values.Length];
        for (int node = 0; node < values.Length; node++)
        {
            double x = node % size * cell, y = node / size * cell;
            values[node] = height(x, y);
            isGround[node] = hidden == null || !hidden(x, y);
        }
        var surface = new ScanGrid(0, 0, cell, size, size, values);
        return new ScanGround.Result
        {
            Surface = surface, Ground = surface, Domain = Enumerable.Repeat(true, values.Length).ToArray(), IsGround = isGround,
            ObjectCount = 0, StepCount = 0, DomainArea = values.Length * cell * cell, FilledArea = 0,
        };
    }

    /// <summary>One metre up to the left of x = 15, blurred over about a metre as a scan does it.</summary>
    private static double Step(double x) => 1 / (1 + Math.Exp((x - 15) * 5));

    [Fact]
    public void Trace_BlurredStep_GivesOneWallWithBothLevels()
    {
        ScanWalls.Wall wall = Assert.Single(ScanWalls.Trace(Ground((x, _) => 100 + Step(x)), Options));

        Assert.InRange(wall.Length, 26, 30);
        for (int i = 0; i < wall.Top.Length; i += 3)
        {
            Assert.InRange(wall.Top[i], 14, 15.05);
            Assert.InRange(wall.Top[i + 2], 100.9, 101.1);
        }
        for (int i = 0; i < wall.Toe.Length; i += 3)
        {
            Assert.InRange(wall.Toe[i], 14.95, 16);
            Assert.InRange(wall.Toe[i + 2], 99.9, 100.1);
        }
    }

    /// <summary>Ground lying about <paramref name="size"/> off a plane, too gently for one profile across a line to notice.</summary>
    private static double Broken(double x, double y, double size) => size * 2 * Math.Sin(x * 1.1) * Math.Sin(y * 2.4);

    [Fact]
    public void Trace_ShortLedgeInBrokenGround_IsNotAWall()
    {
        // Five metres of ledge: a wall on a lawn, rock where the ground beside it is broken.
        double Ledge(double x, double y) => y > 12 && y < 17 ? Step(x) : 0;

        Assert.Single(ScanWalls.Trace(Ground((x, y) => 100 + Ledge(x, y)), Options));
        Assert.Empty(ScanWalls.Trace(Ground((x, y) => 100 + Ledge(x, y) + Broken(x, y, .09)), Options));
    }

    [Fact]
    public void Trace_LongStraightStepInBrokenGround_IsStillAWall()
    {
        Assert.NotEmpty(ScanWalls.Trace(Ground((x, y) => 100 + Step(x) + Broken(x, y, .09)), Options));
    }

    [Fact]
    public void Trace_HedgeOnTop_KeepsTheWallAtTheGroundsOwnLevel()
    {
        ScanGround.Result ground = Ground((x, _) => x > 13.2 && x < 14.8 ? 102.4 : 100 + (x < 14.9 ? 1 : 0), (x, _) => x > 12.7 && x < 15.3);

        ScanWalls.Wall wall = Assert.Single(ScanWalls.Trace(ground, Options));

        Assert.InRange(wall.MeanHeight, .85, 1.15);
        Assert.Empty(ScanWalls.Trace(ground, Options with { SeePast = false }));
    }

    [Fact]
    public void Trace_GardenCorner_GivesOneLineAroundIt()
    {
        ScanGround.Result ground = Ground((x, y) => 100 + Step(x) * Step(y));

        ScanWalls.Wall wall = Assert.Single(ScanWalls.Trace(ground, Options));

        Assert.InRange(wall.Length, 24, 30);
    }

    [Fact]
    public void Trace_SteadySlope_GivesNothing() =>
        Assert.Empty(ScanWalls.Trace(Ground((x, y) => 100 - .9 * x + .1 * y), Options));

    [Fact]
    public void Trace_CarLeftAsGround_GivesNothing() =>
        Assert.Empty(ScanWalls.Trace(Ground((x, y) => 100 + (Math.Abs(x - 15) < .9 && Math.Abs(y - 15) < 2.2 ? 1.5 : 0)), Options));

    [Fact]
    public void Trace_RoughRockLedge_GivesNothing()
    {
        // Broken rock, on both sides of the ledge. Gentler rock (20 cm swells two metres long) still passes for ground.
        static double Rock(double x, double y) => .3 * Math.Sin(4.6 * x + y) * Math.Sin(4.1 * y - .8 * x);

        Assert.Empty(ScanWalls.Trace(Ground((x, y) => 100 + Step(x) + Rock(x, y)), Options));
    }

    [Fact]
    public void Trace_FinerScan_GivesTheSameWall()
    {
        ScanWalls.Wall coarse = Assert.Single(ScanWalls.Trace(Ground((x, _) => 100 + Step(x)), Options));
        ScanWalls.Wall fine = Assert.Single(ScanWalls.Trace(Ground((x, _) => 100 + Step(x), size: 241, cell: .125), Options));

        Assert.Equal(coarse.MeanHeight, fine.MeanHeight, 1);
        Assert.Equal(coarse.Top[0], fine.Top[0], 0);
    }
}
