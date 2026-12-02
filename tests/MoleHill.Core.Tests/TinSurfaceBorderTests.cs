using MoleHill.Core.Interop;
using Xunit;

namespace MoleHill.Core.Tests;

public sealed class TinSurfaceBorderTests
{
    private static TinSurfaceData Grid(int size, Func<int, int, bool> keepCell)
    {
        var surface = new TinSurfaceData();
        int Id(int x, int y) => y * (size + 1) + x + 1;
        for (int y = 0; y <= size; y++)
            for (int x = 0; x <= size; x++)
                surface.Points.Add(new TinSurfacePoint(Id(x, y), x, y, x + y));
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                if (!keepCell(x, y))
                    continue;
                // Mixed winding on purpose: LandXML producers do not agree on it.
                surface.Triangles.Add(new TinSurfaceTriangle(Id(x, y), Id(x + 1, y), Id(x + 1, y + 1)));
                surface.Triangles.Add(new TinSurfaceTriangle(Id(x, y), Id(x, y + 1), Id(x + 1, y + 1)));
            }
        return surface;
    }

    [Fact]
    public void Loops_SolidPatch_ReturnsOneClosedOuterLoopWithHeights()
    {
        TinSurfaceBorderLoop loop = Assert.Single(TinSurfaceBorder.Loops(Grid(2, (_, _) => true)));

        Assert.False(loop.IsHole);
        // A planar patch: the vertices along each straight side are left out, the corners stay (first repeated).
        Assert.Equal(5, loop.Vertices.Count);
        Assert.Equal(loop.Vertices[0], loop.Vertices[^1]);
        Assert.All(loop.Vertices, v => Assert.Equal(v.X + v.Y, v.Z));
    }

    [Fact]
    public void Loops_PatchWithAHole_ReturnsOuterLoopAndHole()
    {
        IReadOnlyList<TinSurfaceBorderLoop> loops = TinSurfaceBorder.Loops(Grid(3, (x, y) => !(x == 1 && y == 1)));

        Assert.Equal(2, loops.Count);
        Assert.Single(loops, l => l.IsHole);
        Assert.Equal(5, loops.Single(l => l.IsHole).Vertices.Count);
    }

    [Fact]
    public void Loops_TwoSeparateStrips_ReturnsTwoOuterLoops()
    {
        IReadOnlyList<TinSurfaceBorderLoop> loops = TinSurfaceBorder.Loops(Grid(3, (x, _) => x != 1));

        Assert.Equal(2, loops.Count);
        Assert.All(loops, l => Assert.False(l.IsHole));
    }

    [Fact]
    public void Loops_CurvedSide_KeepsEveryVertexThatBends()
    {
        // Heights that bend along each side: no vertex lies on the line through its neighbours.
        var surface = Grid(2, (_, _) => true);
        for (int i = 0; i < surface.Points.Count; i++)
        {
            TinSurfacePoint p = surface.Points[i];
            surface.Points[i] = p with { Z = p.X * p.X + p.Y * p.Y };
        }

        Assert.Equal(9, Assert.Single(TinSurfaceBorder.Loops(surface)).Vertices.Count);
    }

    [Fact]
    public void Loops_TwoPatchesTouchingAtACorner_ReturnsTwoSimpleLoops()
    {
        // Cells (0,0) and (1,1) share only the vertex (1,1): a pinch. Each loop must stay on its own patch.
        IReadOnlyList<TinSurfaceBorderLoop> loops = TinSurfaceBorder.Loops(Grid(2, (x, y) => x == y));

        Assert.Equal(2, loops.Count);
        Assert.All(loops, loop =>
        {
            Assert.False(loop.IsHole);
            Assert.Equal(5, loop.Vertices.Count);
            Assert.Equal(4, loop.Vertices.Take(4).Distinct().Count());
        });
    }

    [Fact]
    public void Loops_HoleTouchingTheOutline_ReturnsASimpleOutlineAndHole()
    {
        IReadOnlyList<TinSurfaceBorderLoop> loops = TinSurfaceBorder.Loops(Grid(3, (x, y) => !(x == 1 && y == 1) && !(x == 0 && y == 0)));

        // Removing (0,0) notches the outline; the hole at (1,1) touches the notch at vertex (1,1).
        TinSurfaceBorderLoop outer = Assert.Single(loops, l => !l.IsHole);
        TinSurfaceBorderLoop hole = Assert.Single(loops, l => l.IsHole);
        Assert.Equal(outer.Vertices.Count - 1, outer.Vertices.Take(outer.Vertices.Count - 1).Distinct().Count());
        Assert.Equal(5, hole.Vertices.Count);
        Assert.Equal(0, outer.Depth);
        Assert.Equal(1, hole.Depth);
    }

    [Fact]
    public void Loops_IslandInsideAHole_IsAnOuterLoopTwoDeep()
    {
        // 5x5 patch with a ring of cells removed around the centre cell, which stays: an island in a hole.
        IReadOnlyList<TinSurfaceBorderLoop> loops = TinSurfaceBorder.Loops(Grid(5, (x, y) =>
            !(x is >= 1 and <= 3 && y is >= 1 and <= 3) || (x == 2 && y == 2)));

        Assert.Equal(3, loops.Count);
        Assert.Single(loops, l => !l.IsHole && l.Depth == 0);
        Assert.Single(loops, l => l.IsHole && l.Depth == 1);
        Assert.Single(loops, l => !l.IsHole && l.Depth == 2);
    }

    [Fact]
    public void Loops_ClockwiseFileWithAZeroAreaFace_ReturnsOneOutline()
    {
        // Faces wound clockwise in plan, with a zero-area face 1-3-2 along the x axis (3 lies on 1-2) between the
        // face above (which uses 1-2) and the two below (which use 1-3 and 3-2).
        var surface = new TinSurfaceData();
        surface.Points.Add(new TinSurfacePoint(1, 0, 0, 0));
        surface.Points.Add(new TinSurfacePoint(2, 2, 0, 0));
        surface.Points.Add(new TinSurfacePoint(3, 1, 0, 0));
        surface.Points.Add(new TinSurfacePoint(4, 2, 2, 1));
        surface.Points.Add(new TinSurfacePoint(5, 2, -2, 1));
        surface.Triangles.Add(new TinSurfaceTriangle(1, 4, 2)); // clockwise
        surface.Triangles.Add(new TinSurfaceTriangle(1, 3, 2)); // zero area
        surface.Triangles.Add(new TinSurfaceTriangle(1, 3, 5)); // clockwise
        surface.Triangles.Add(new TinSurfaceTriangle(3, 2, 5)); // clockwise

        TinSurfaceBorderLoop loop = Assert.Single(TinSurfaceBorder.Loops(surface));
        Assert.False(loop.IsHole);
    }
}
