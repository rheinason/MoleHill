using MoleHill.Core.Imagery;
using Xunit;

namespace MoleHill.Core.Tests;

public sealed class SurfaceImageMosaicTests
{
    [Fact]
    public void ImageFrame_WorldToImage_InvertsImageToWorldForRotatedFrame()
    {
        // 30 degrees rotated, non-square, away from the origin.
        double c = Math.Cos(Math.PI / 6), s = Math.Sin(Math.PI / 6);
        var frame = new ImageFrame(1000, 2000, 40 * c, 40 * s, -20 * s, 20 * c);

        frame.ImageToWorld(0.25, 0.75, out double x, out double y);
        frame.WorldToImage(x, y, out double u, out double v);

        Assert.Equal(0.25, u, 9);
        Assert.Equal(0.75, v, 9);
        Assert.True(frame.IsValid);
    }

    [Fact]
    public void ImageFrame_IsValid_RejectsFrameStoodOnEdge()
    {
        var frame = new ImageFrame(0, 0, 10, 0, 10, 0);
        Assert.False(frame.IsValid);
    }

    [Fact]
    public void TryPlan_NoImageOverlapsTerrain_ReturnsFalse()
    {
        var terrain = new PlanRect(0, 0, 100, 100);
        var far = new SurfaceImageSourceSize(new ImageFrame(500, 500, 10, 0, 0, 10), 100, 100);

        Assert.False(SurfaceImageLayout.TryPlan(terrain, new[] { far }, 4096, out _));
    }

    [Fact]
    public void TryPlan_CoversWholeTerrainAtFinestOverlappingPixel()
    {
        var terrain = new PlanRect(0, 0, 100, 50);
        // 0.5 m pixels over part of the terrain, 0.1 m pixels elsewhere but off the terrain.
        var coarse = new SurfaceImageSourceSize(new ImageFrame(10, 10, 20, 0, 0, 20), 40, 40);
        var fineOffTerrain = new SurfaceImageSourceSize(new ImageFrame(900, 900, 10, 0, 0, 10), 100, 100);

        Assert.True(SurfaceImageLayout.TryPlan(terrain, new[] { coarse, fineOffTerrain }, 4096, out SurfaceImageLayout? layout));

        Assert.Equal(0.5, layout!.PixelSize, 9);
        Assert.True(layout.MinX <= 0 && layout.MaxX >= 100);
        Assert.True(layout.MinY <= 0 && layout.MaxY >= 50);
        layout.TextureCoordinate(0, 0, out float u0, out float v0);
        layout.TextureCoordinate(100, 50, out float u1, out float v1);
        Assert.InRange(u0, 0f, 1f);
        Assert.InRange(v0, 0f, 1f);
        Assert.InRange(u1, 0f, 1f);
        Assert.InRange(v1, 0f, 1f);
    }

    [Fact]
    public void TryPlan_CoarsensToMaxSide()
    {
        var terrain = new PlanRect(0, 0, 10_000, 1_000);
        var fine = new SurfaceImageSourceSize(new ImageFrame(0, 0, 10_000, 0, 0, 1_000), 100_000, 10_000);

        Assert.True(SurfaceImageLayout.TryPlan(terrain, new[] { fine }, 1024, out SurfaceImageLayout? layout));

        Assert.True(layout!.PixelWidth <= 1024);
        Assert.True(layout.MaxX >= 10_000);
    }

    [Fact]
    public void PlanSource_HugeImageUnderSmallTerrain_RequestsOnlyTheWindowAtLayoutResolution()
    {
        // A 20 000 px orthophoto at 0.1 m covering 2 km; the terrain is a 100 m square inside it.
        var photo = new SurfaceImageSourceSize(new ImageFrame(0, 0, 2000, 0, 0, 2000), 20_000, 20_000);
        var terrain = new PlanRect(1000, 1000, 1100, 1100);
        Assert.True(SurfaceImageLayout.TryPlan(terrain, new[] { photo }, 256, out SurfaceImageLayout? layout));

        SurfaceImageSourceRequest? request = layout!.PlanSource(photo);

        Assert.NotNull(request);
        Assert.InRange(request!.Value.Window.Width, 1000, 1100);
        Assert.InRange(request.Value.Window.Height, 1000, 1100);
        Assert.True(request.Value.OutputWidth <= 260);
        // Image rows count from the top, so a terrain in the middle reads the middle rows.
        Assert.InRange(request.Value.Window.Y0, 8900, 9000);
        // The decoded window's frame lies around the terrain.
        PlanRect bounds = request.Value.Frame.Bounds;
        Assert.True(bounds.MinX <= 1000 && bounds.MaxX >= 1100 && bounds.MinY <= 1000 && bounds.MaxY >= 1100);
    }

    [Fact]
    public void Compose_ImageCoveringHalf_PaintsImageThereAndFillElsewhere()
    {
        var layout = new SurfaceImageLayout(0, 0, 1, 4, 2);
        // A 1x1 red image over the left half of the layout.
        var red = new RgbaRaster(1, 1, new byte[] { 255, 0, 0, 255 });
        var layer = new SurfaceImageLayer(new ImageFrame(0, 0, 2, 0, 0, 2), red);

        RgbaRaster result = SurfaceImageMosaic.Compose(layout, new[] { layer }, 10, 20, 30);

        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(result, 0, 0));
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, Pixel(result, 1, 1));
        Assert.Equal(new byte[] { 10, 20, 30, 255 }, Pixel(result, 3, 0));
    }

    [Fact]
    public void Compose_LaterLayerDrawsOver_AndTransparentPixelsShowLayerBelow()
    {
        var layout = new SurfaceImageLayout(0, 0, 1, 2, 1);
        var green = new RgbaRaster(1, 1, new byte[] { 0, 255, 0, 255 });
        // Left pixel opaque blue, right pixel transparent.
        var patch = new RgbaRaster(2, 1, new byte[] { 0, 0, 255, 255, 255, 255, 255, 0 });
        var frame = new ImageFrame(0, 0, 2, 0, 0, 1);

        RgbaRaster result = SurfaceImageMosaic.Compose(
            layout,
            new[] { new SurfaceImageLayer(frame, green), new SurfaceImageLayer(frame, patch) },
            0, 0, 0);

        Assert.Equal(new byte[] { 0, 0, 255, 255 }, Pixel(result, 0, 0));
        Assert.Equal(new byte[] { 0, 255, 0, 255 }, Pixel(result, 1, 0));
    }

    [Fact]
    public void Compose_ImageOrientation_BottomRowOfImageLandsAtLowY()
    {
        var layout = new SurfaceImageLayout(0, 0, 1, 1, 2);
        // Top row white, bottom row black (rows top-down).
        var image = new RgbaRaster(1, 2, new byte[] { 255, 255, 255, 255, 0, 0, 0, 255 });

        RgbaRaster result = SurfaceImageMosaic.Compose(
            layout,
            new[] { new SurfaceImageLayer(new ImageFrame(0, 0, 1, 0, 0, 2), image) },
            128, 128, 128);

        // Mosaic rows are top-down too: row 0 is high Y and must be white.
        Assert.Equal(255, Pixel(result, 0, 0)[0]);
        Assert.Equal(0, Pixel(result, 0, 1)[0]);
    }

    private static byte[] Pixel(RgbaRaster raster, int x, int y)
    {
        int i = ((y * raster.Width) + x) * 4;
        return raster.Pixels[i..(i + 4)];
    }
}
