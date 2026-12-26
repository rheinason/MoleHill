using MoleHill.Core.Engine;
using Xunit;

namespace MoleHill.Core.Tests;

/// <summary>
/// A breakline drawn to end on another (snapped in CAD) leaves its end vertex on the other's segment to the last
/// bit, yet a few ulps to one side for Triangle's exact predicates. Triangle then fails the constrained build with
/// "Topological inconsistency after splitting a segment", and one such junction dropped every breakline and
/// contour of a real terrain to plain Delaunay. The coordinates below are that junction.
/// </summary>
public class BreaklineTJunctionTests
{
    // Segment 0 (vertices 0-1) is the through line; segment 1 (vertices 2-3) starts on it.
    private static readonly double[] JunctionXy =
    {
        9.981870644749284, -17.478287154703004,
        8.655837621216548, -16.84259227222746,
        9.595337486081245, -17.292984717650754,
        9.065892167230155, -17.713010879322134,
        5.0, -22.0,
        14.0, -22.0,
        14.0, -12.0,
        5.0, -12.0,
    };

    private static readonly double[] JunctionZ =
    {
        35.73123203617978, 35.72000000000001, 35.72795794394694, 35.71088056352849, 35.5, 35.5, 36.0, 36.0,
    };

    private static readonly int[] JunctionSegments = { 0, 1, 2, 3 };

    [Fact]
    public void Build_BreaklineEndingOnAnother_KeepsBothBreaklines()
    {
        TinResult? result = new TinEngine().Build(
            JunctionXy, JunctionZ, JunctionSegments, QualitySettings.None, out string? message, useConvexHull: true);

        Assert.NotNull(result);
        Assert.True(string.IsNullOrEmpty(message), message);
        Assert.True(HasEdge(result!, 0, 2), "the through line's first half is an edge");
        Assert.True(HasEdge(result!, 2, 1), "the through line's second half is an edge");
        Assert.True(HasEdge(result!, 2, 3), "the ending line is an edge");
    }

    [Fact]
    public void SplitAtVertices_VertexOnSegmentInterior_SplitsThatSegmentInOrder()
    {
        double[] xy = { 0, 0, 10, 0, 7, 0, 3, 0, 5, 5 };
        int[] segments = { 0, 1, 4, 2 };

        int[] split = BreaklineTJunctions.SplitAtVertices(xy, segments, 1e-9, out int count);

        Assert.Equal(2, count);
        Assert.Equal(new[] { 0, 3, 3, 2, 2, 1, 4, 2 }, split);
    }

    /// <summary>A few points are compared pair by pair, more through an index; a crowd of far-off segments
    /// forces the index on the same junctions, and must change nothing.</summary>
    [Fact]
    public void SplitAtVertices_FewPointsOrMany_SplitsAlike()
    {
        var random = new Random(12);
        int splitRuns = 0;
        for (int run = 0; run < 200; run++)
        {
            const int points = 9, lines = 5, crowd = 200;
            var few = new List<double>();
            for (int i = 0; i < points * 2; i++)
                few.Add(random.Next(5));
            var fewSegments = new List<int>();
            for (int i = 0; i < lines * 2; i++)
                fewSegments.Add(random.Next(points));
            var many = new List<double>(few);
            var manySegments = new List<int>(fewSegments);
            for (int i = 0; i < crowd; i++)
            {
                many.AddRange(new double[] { 1000 + i, 1000, 1000 + i, 1001 });
                manySegments.AddRange(new[] { points + (i * 2), points + (i * 2) + 1 });
            }

            int[] small = BreaklineTJunctions.SplitAtVertices(few.ToArray(), fewSegments.ToArray(), 1e-6, out int smallCount);
            int[] large = BreaklineTJunctions.SplitAtVertices(many.ToArray(), manySegments.ToArray(), 1e-6, out int largeCount);

            Assert.Equal(largeCount, smallCount);
            Assert.Equal(large.Take(small.Length), small);
            splitRuns += smallCount > 0 ? 1 : 0;
        }

        Assert.True(splitRuns > 50, $"only {splitRuns} runs split anything");
    }

    [Fact]
    public void SplitAtVertices_VertexOffTheLineOrAtAnEnd_LeavesSegmentsAlone()
    {
        double[] xy = { 0, 0, 10, 0, 5, 0.001, 1e-12, 1e-12, 5, 5 };
        int[] segments = { 0, 1 };

        int[] split = BreaklineTJunctions.SplitAtVertices(xy, segments, 1e-9, out int count);

        Assert.Equal(0, count);
        Assert.Same(segments, split);
    }

    private static bool HasEdge(TinResult result, int a, int b)
    {
        int[] faces = result.Faces;
        for (int f = 0; f < faces.Length; f += 3)
        {
            for (int k = 0; k < 3; k++)
            {
                int u = faces[f + k], v = faces[f + ((k + 1) % 3)];
                if ((u == a && v == b) || (u == b && v == a))
                    return true;
            }
        }

        return false;
    }
}
