using MoleHill.Core.Interop;
using Xunit;

namespace MoleHill.Core.Tests;

public sealed class LandXmlBreaklineJoinerTests
{
    private static TinSurfaceSourceLine Line(string description, params (double X, double Y, double Z)[] points) =>
        new(null, description, "standard", true, points.Select(p => new TinSurfaceVertex(p.X, p.Y, p.Z)).ToList());

    private static LandXmlBreaklineJoinResult Join(params TinSurfaceSourceLine[] lines) =>
        LandXmlBreaklineJoiner.Join(lines, mergeTolerance: 1e-4, gapTolerance: 0.2);

    [Fact]
    public void Join_SameLineWrittenTwice_KeepsOneLine()
    {
        var a = Line("set A", (0, 0, 0), (1, 0, 0), (2, 0, 0));
        var b = Line("set B", (2, 0, 0), (1, 0, 0), (0, 0, 0));

        LandXmlBreaklineJoinResult result = Join(a, b);

        TinSurfaceSourceLine line = Assert.Single(result.Lines);
        Assert.Equal(3, line.Vertices.Count);
        Assert.Equal(4, result.InputSegmentCount);
        Assert.Equal(2, result.UniqueSegmentCount);
    }

    [Fact]
    public void Join_LineSharingAStretchThenSplittingOff_CarriesStraightOnAndLeavesTheBranch()
    {
        var main = Line("main", (0, 0, 0), (1, 0, 0), (2, 0, 0), (3, 0, 0));
        var branch = Line("branch", (0, 0, 0), (1, 0, 0), (2, 0, 0), (2.5, 1, 0), (3, 2, 0));

        LandXmlBreaklineJoinResult result = Join(main, branch);

        Assert.Equal(2, result.Lines.Count);
        TinSurfaceSourceLine through = result.Lines.Single(l => l.Vertices.Count == 4);
        Assert.All(through.Vertices, v => Assert.Equal(0, v.Y));
        TinSurfaceSourceLine spur = result.Lines.Single(l => l.Vertices.Count == 3);
        Assert.Contains(new TinSurfaceVertex(2, 0, 0), spur.Vertices);
        Assert.Contains(new TinSurfaceVertex(3, 2, 0), spur.Vertices);
    }

    [Fact]
    public void Join_PiecesHeadingAtEachOtherAcrossASmallGap_BecomeOneLine()
    {
        var first = Line("a", (0, 0, 0), (1, 0, 0));
        var second = Line("b", (1.1, 0, 0.05), (2, 0, 0.1));

        LandXmlBreaklineJoinResult result = Join(first, second);

        TinSurfaceSourceLine line = Assert.Single(result.Lines);
        Assert.Equal(4, line.Vertices.Count);
        Assert.Equal(1, result.GapJoinCount);
    }

    [Fact]
    public void Join_ParallelLinesEndingSideBySide_AreNotJoined()
    {
        // The two edges of a 10 cm slit: their ends are close, but neither heads at the other.
        var left = Line("left", (0, 0, 0), (10, 0, 0));
        var right = Line("right", (0, 0.1, 0), (10, 0.1, 0));

        LandXmlBreaklineJoinResult result = Join(left, right);

        Assert.Equal(2, result.Lines.Count);
        Assert.Equal(0, result.GapJoinCount);
    }

    [Fact]
    public void Join_PiecesBeyondTheGapTolerance_StayApart()
    {
        var first = Line("a", (0, 0, 0), (1, 0, 0));
        var second = Line("b", (1.5, 0, 0), (2, 0, 0));

        Assert.Equal(2, Join(first, second).Lines.Count);
    }

    [Fact]
    public void Join_ClosedOutline_StaysClosedWithoutAnEnd()
    {
        var loop = Line("loop", (0, 0, 0), (1, 0, 0), (1, 1, 0), (0, 1, 0), (0, 0, 0));

        TinSurfaceSourceLine line = Assert.Single(Join(loop).Lines);

        Assert.Equal(5, line.Vertices.Count);
        Assert.Equal(line.Vertices[0], line.Vertices[^1]);
    }

    [Fact]
    public void Join_KerbFaceWithVerticalSegment_StaysOneLine()
    {
        // A vertical step has no plan direction; the line still runs through it.
        var kerb = Line("kerb", (0, 0, 0), (1, 0, 0), (1, 0, 0.15), (2, 0, 0.15));

        TinSurfaceSourceLine line = Assert.Single(Join(kerb).Lines);

        Assert.Equal(4, line.Vertices.Count);
    }
}
