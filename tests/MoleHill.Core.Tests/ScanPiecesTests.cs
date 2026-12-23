using MoleHill.Core.Scan;
using Xunit;

namespace MoleHill.Core.Tests;

public class ScanPiecesTests
{
    private const int Size = 161;
    private const double Cell = 0.25;

    /// <summary>A site 40 m square with a little grain, as every scan has; what stands on it is taken off the ground.</summary>
    private static (ScanGrid Surface, double[] Ground, bool[] Objects, int[] Colours) Site(Func<double, double, (double Height, int Colour)?> standing, Func<double, double, bool>? stretched = null)
    {
        var random = new Random(3);
        double[] top = new double[Size * Size], ground = new double[top.Length];
        var objects = new bool[top.Length];
        var colours = new int[top.Length];
        for (int node = 0; node < top.Length; node++)
        {
            double x = node % Size * Cell, y = node / Size * Cell;
            (double Height, int Colour)? here = standing(x, y);
            ground[node] = 50;
            objects[node] = here != null;
            top[node] = 50 + (here?.Height ?? 0) + (stretched?.Invoke(x, y) == true ? 0 : random.NextDouble() * .02);
            colours[node] = here?.Colour ?? 0x5F7A45;
        }
        return (new ScanGrid(0, 0, Cell, Size, Size, top), ground, objects, colours);
    }

    private static bool House(double x, double y) => x is > 12 and < 22 && y is > 14 and < 21;

    private static IReadOnlyList<ScanPieceInfo> Sorted((ScanGrid Surface, double[] Ground, bool[] Objects, int[] Colours) site, out bool[] objects)
    {
        objects = ScanPieces.Objects(site.Surface, site.Ground, site.Objects, site.Colours, 1, default, out _, out IReadOnlyList<ScanPieceInfo> pieces);
        return pieces;
    }

    [Fact]
    public void Objects_PlainHouse_IsSurelyABuilding()
    {
        ScanPieceInfo piece = Assert.Single(Sorted(Site((x, y) => House(x, y) ? (4 + .5 * (3.5 - Math.Abs(y - 17.5)), 0x2E3034) : null), out bool[] objects));

        Assert.Equal(ScanPieceKind.Building, piece.Kind);
        Assert.InRange(piece.Area, 60, 75);
        Assert.InRange(piece.X, 16.5, 17.5);
        Assert.Contains(true, objects);
    }

    [Fact]
    public void Measure_BushGrownOntoAShed_GivesTwoPieces()
    {
        var site = Site((x, y) => House(x, y) ? (2.6, 0x9A9DA0)
            : x is >= 22 and < 30 && y is > 14 and < 21 ? (2.6 + .5 * Math.Sin(3.1 * x) * Math.Sin(2.7 * y), 0x3C5A28) : null);

        ScanPieces.Set set = ScanPieces.Measure(site.Surface, site.Ground, site.Objects, site.Colours, 1, default);

        Assert.Equal(2, set.Pieces.Count(piece => piece.Area > 20));
    }

    [Fact]
    public void Objects_OneStretchedTriangle_IsUnseen()
    {
        ScanPieceInfo piece = Assert.Single(Sorted(Site((x, y) => House(x, y) ? (4, 0x2E3034) : null, House), out _));

        Assert.Equal(ScanPieceKind.Unseen, piece.Kind);
    }

    [Fact]
    public void Objects_Car_StaysOffTheGround()
    {
        var site = Site((x, y) => Math.Abs(x - 20) < .9 && Math.Abs(y - 20) < 2.2 ? (1.5, 0x30507A) : null);

        IReadOnlyList<ScanPieceInfo> pieces = Sorted(site, out bool[] objects);

        Assert.DoesNotContain(pieces, piece => piece.Kind == ScanPieceKind.Ground);
        Assert.Equal(site.Objects, objects);
    }

    [Fact]
    public void FromSurface_SortingWithoutColours_IsTheCutAlone()
    {
        var site = Site((x, y) => House(x, y) ? (4, 0x2E3034) : null);
        static ScanGround.Options Options(bool sort) => new() { SmallestObject = 2, LargestObject = 48, InitialThreshold = .3, MaximumThreshold = 4, Margin = .5, CutMetre = 1, SortPieces = sort };

        ScanGround.Result cut = ScanGround.FromSurface(site.Surface, Options(false)), sorted = ScanGround.FromSurface(site.Surface, Options(true));

        Assert.Null(sorted.Pieces);
        Assert.Equal(cut.IsGround, sorted.IsGround);
    }
}
