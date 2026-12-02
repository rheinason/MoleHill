using MoleHill.Core.Interop;
using Xunit;

namespace MoleHill.Core.Tests;

public sealed class LandXmlSourceRecoveryTests
{
    /// <summary>
    /// A grid surface with columns x = 0..columns and rows y = 0..rows, triangulated cell by cell. Point ids are given
    /// in the order <paramref name="order"/> lists the (column, row) nodes, as a producer would number them.
    /// </summary>
    private static TinSurfaceData Grid(int columns, int rows, Func<int, int, double> height,
        IEnumerable<(int Column, int Row)> order)
    {
        var surface = new TinSurfaceData();
        var ids = new Dictionary<(int, int), int>();
        int next = 1;
        foreach ((int c, int r) in order)
        {
            ids[(c, r)] = next;
            surface.Points.Add(new TinSurfacePoint(next++, c, r, height(c, r)));
        }
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < columns; c++)
            {
                surface.Triangles.Add(new TinSurfaceTriangle(ids[(c, r)], ids[(c + 1, r)], ids[(c + 1, r + 1)]));
                surface.Triangles.Add(new TinSurfaceTriangle(ids[(c, r)], ids[(c + 1, r + 1)], ids[(c, r + 1)]));
            }
        return surface;
    }

    private static IEnumerable<(int, int)> RowByRow(int columns, int rows)
    {
        for (int r = 0; r <= rows; r++)
            for (int c = 0; c <= columns; c++)
                yield return (c, r);
    }

    /// <summary>Cross-sections along x, written back and forth: the order a corridor surface's points come in.</summary>
    private static IEnumerable<(int, int)> Boustrophedon(int stations, int offsets)
    {
        for (int s = 0; s <= stations; s++)
            for (int o = 0; o <= offsets; o++)
                yield return (s, s % 2 == 0 ? o : offsets - o);
    }

    [Fact]
    public void Recover_SurfaceBuiltFromContours_ReturnsOneContourPerLevel()
    {
        // Rows are level (z = row), numbered row by row: each row is a contour.
        TinSurfaceData surface = Grid(8, 4, (_, r) => r, RowByRow(8, 4));

        LandXmlRecoveredSources result = LandXmlSourceRecovery.Recover(surface);

        Assert.Equal(5, result.Contours.Count);
        Assert.All(result.Contours, contour =>
        {
            Assert.Equal(9, contour.Vertices.Count);
            Assert.All(contour.Vertices, v => Assert.Equal(contour.Vertices[0].Z, v.Z));
        });
        Assert.Empty(result.Breaklines);
    }

    [Fact]
    public void Recover_CorridorSections_ReturnsLongitudinalFeatureLines()
    {
        // 20 stations along x, 4 offsets across y, a crowned road: sections are written back and forth.
        TinSurfaceData surface = Grid(20, 4, (s, o) => 10 + 0.02 * s - 0.05 * Math.Abs(o - 2), Boustrophedon(20, 4));

        LandXmlRecoveredSources result = LandXmlSourceRecovery.Recover(surface);

        Assert.Empty(result.Contours);
        Assert.Equal(5, result.FeatureLineCount);
        Assert.Equal(21, result.SectionCount);
        Assert.Equal(5, result.Breaklines.Count);
        Assert.All(result.Breaklines, line =>
        {
            Assert.Equal(21, line.Vertices.Count);
            Assert.All(line.Vertices, v => Assert.Equal(line.Vertices[0].Y, v.Y)); // runs along the road, at one offset
        });
    }

    [Fact]
    public void Recover_LongParallelLinesWrittenOneAfterAnother_StayAsTheyAre()
    {
        // A road's edges written as whole lines (Asfalt's shape): few lines, each with many points. Not sections.
        TinSurfaceData surface = Grid(40, 3, (c, r) => 5 + 0.03 * c + 0.1 * r, Boustrophedon(3, 40).Select(p => (p.Item2, p.Item1)));

        LandXmlRecoveredSources result = LandXmlSourceRecovery.Recover(surface);

        Assert.Equal(0, result.FeatureLineCount);
        Assert.Equal(4, result.Breaklines.Count);
        Assert.All(result.Breaklines, line => Assert.Equal(41, line.Vertices.Count));
    }

    [Fact]
    public void Recover_DesignedSurfaceWithAFewLevelStretches_ReturnsNoContours()
    {
        // Rising lines with one level stretch each: the stretch stays part of its line.
        TinSurfaceData surface = Grid(40, 3, (c, r) => c is >= 10 and <= 13 ? 2 + r : 0.1 * c + r,
            Boustrophedon(3, 40).Select(p => (p.Item2, p.Item1)));

        LandXmlRecoveredSources result = LandXmlSourceRecovery.Recover(surface);

        Assert.Empty(result.Contours);
        Assert.Equal(4, result.Breaklines.Count);
    }

    [Fact]
    public void Recover_PointsInNoParticularOrder_ReturnsNothing()
    {
        var random = new Random(7);
        TinSurfaceData surface = Grid(12, 12, (c, r) => c * 0.3 + r, RowByRow(12, 12).OrderBy(_ => random.Next()));

        LandXmlRecoveredSources result = LandXmlSourceRecovery.Recover(surface);

        Assert.True(result.IsEmpty);
        Assert.True(result.OrderedShare < LandXmlSourceRecovery.MinimumOrderedShare);
    }

    [Fact]
    public void Recover_FlatSurface_ReturnsNoContours()
    {
        // A pad at one level: every run is level, but one level is not a contour map.
        TinSurfaceData surface = Grid(8, 4, (_, _) => 3.0, RowByRow(8, 4));

        Assert.Empty(LandXmlSourceRecovery.Recover(surface).Contours);
    }
}
