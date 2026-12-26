using MoleHill.Core.Scan;
using Xunit;
using Edit = MoleHill.Core.Scan.ScanGroundReview.Edit;
using Kind = MoleHill.Core.Scan.ScanGroundReview.Action;

namespace MoleHill.Core.Tests;

public sealed class ScanGroundReviewTests
{
    private static ScanGroundReview Site(double scale = 1, bool supplied = false, bool gap = false)
    {
        var z = new double[41 * 41];
        var classes = Enumerable.Repeat(double.NaN, z.Length).ToArray();
        var gaps = new bool[z.Length];
        for (int i = 0; i < z.Length; i++)
            z[i] = scale * (Math.Abs(i % 41 - 20) <= 3 && Math.Abs(i / 41 - 20) <= 3 ? 6 : 1);
        if (supplied) classes[840] = 1.25 * scale;
        gaps[840] = gap;
        var grid = new ScanGrid(0, 0, scale, 41, 41, z);
        return new(grid, grid.WithValues(classes), gaps, new()
        {
            Ground = new()
            {
                SmallestObject = 2 * scale, LargestObject = 24 * scale,
                InitialThreshold = .3 * scale, MaximumThreshold = 2 * scale, Margin = 0
            },
            GroundSpacing = scale, PlanTolerance = .25 * scale
        });
    }

    private static Edit Box(Kind action, double a, double b) =>
        new(action, [a, a, b, a, b, b, a, b]);

    [Theory]
    [InlineData(1)]
    [InlineData(1000)]
    public void Build_RestoreRemoveUndo_ReplaysFromOriginalGround(double scale)
    {
        var site = Site(scale);
        var restore = Box(Kind.Restore, 16 * scale, 25 * scale);
        var remove = restore with { Kind = Kind.Remove };
        var original = site.Build([], scale);
        Assert.True(original.Inferred[840]);
        Assert.Equal(6 * scale, site.Build([restore], scale).Ground[20, 20]);
        var removed = site.Build([restore, remove], scale);
        Assert.True(removed.Inferred[840]);
        Assert.Equal(scale, removed.Ground[20, 20], 5);
        Assert.Equal(original.Mesh.Vertices, site.Build([], scale).Mesh.Vertices);
        Assert.Equal(original.Mesh.Faces, original.WithWalls([], .1).Faces);
    }

    [Fact]
    public void Build_CropAndExclude_CutsBetweenCoarseVertices()
    {
        var result = Site().Build([Box(Kind.Crop, 4, 37), Box(Kind.Exclude, 17, 18)], 4);
        Assert.True(double.IsNaN(result.Ground[17, 17]));
        Assert.True(double.IsNaN(result.Ground[3, 3]));
        Assert.Equal(8 * 8 * 2 - 2, result.Mesh.FaceCount);
        Assert.All(result.Mesh.Vertices, v => Assert.True(double.IsFinite(v)));
    }

    [Fact]
    public void Build_Restore_RespectsClassifiedGroundAndTextureGaps()
    {
        var edit = Box(Kind.Restore, 16, 25);
        var classified = Site(supplied: true).Build([edit], 1);
        Assert.Equal(1.25, classified.Ground[20, 20]);
        Assert.False(classified.Inferred[840]);
        Assert.True(Site(gap: true).Build([edit], 1).Inferred[840]);
    }

    [Fact]
    public void Build_OptionalWallOnEditedSite_AppliesOnlySelectedRailsAndKeepsHole()
    {
        var heights = new double[81 * 81];
        for (int i = 0; i < heights.Length; i++)
            heights[i] = .04 * (i / 81) + (i % 81 >= 44 ? 1.4 : 0);
        var site = new ScanGroundReview(new ScanGrid(0, 0, .5, 81, 81, heights), null, null, new()
        {
            Ground = new()
            {
                SmallestObject = 2, LargestObject = 48, InitialThreshold = .3,
                MaximumThreshold = 4, Margin = .5
            },
            GroundSpacing = 1, PlanTolerance = .5
        });
        var hole = Box(Kind.Exclude, 5, 10);
        var plain = site.Build([hole], 1);
        var result = site.Build([hole], 1, new()
        {
            MinimumHeight = .6, MinimumLength = 3, PlanTolerance = .25, VerticalTolerance = .1,
            BorderMargin = 2, MaximumWidth = 1
        });
        Assert.NotEmpty(result.Walls);
        var accepted = result.WithWalls([0], .5);
        Assert.NotEqual(plain.Mesh.FaceCount, accepted.FaceCount);
        var projector = new Analysis.MeshHeightProjector(accepted.Vertices, accepted.VertexCount,
            accepted.Faces, accepted.FaceCount);
        Assert.False(projector.TryProjectZ(7, 7, 0, 1e-6, out _, out _));
        Assert.True(projector.TryProjectZ(12, 7, 0, 1e-6, out _, out _));
        Assert.Equal(plain.Mesh.Faces, result.WithWalls([], .5).Faces);
        Assert.Equal(plain.Mesh.Vertices, result.WithWalls([], .5).Vertices);
    }

    [Fact]
    public void Build_InvalidRegionMissingSupportAndCancellation_RejectsPreview()
    {
        var site = Site();
        Assert.Throws<ArgumentException>(() => site.Build([new(Kind.Remove, [0, 0, 2, 2, 0, 3, 2, 0])], 1));
        Assert.Throws<InvalidOperationException>(() => site.Build([Box(Kind.Remove, -1, 42)], 1));
        Assert.Throws<InvalidOperationException>(() => site.Build([Box(Kind.Crop, 60, 70)], 1));
        Assert.Throws<OperationCanceledException>(() => site.Build([], 1, token: new CancellationToken(true)));
    }
}
