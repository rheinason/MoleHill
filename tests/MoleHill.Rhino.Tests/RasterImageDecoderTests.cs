using System.Drawing;
using BitMiracle.LibTiff.Classic;
using MoleHill.Core.Imagery;
using MoleHill.Rhino.Services;
using Xunit;

#pragma warning disable CA1416

namespace MoleHill.Rhino.Tests;

public sealed class RasterImageDecoderTests
{
    private const int Width = 20;
    private const int Height = 23;

    // Every pixel distinct, so a flipped or shifted row cannot pass; none near black, so none reads as collar.
    private static (byte R, byte G, byte B) Expected(int x, int y) => ((byte)(20 + (x * 10)), (byte)(20 + (y * 10)), (byte)((x * 7 + y * 3) % 256));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TryDecode_RgbTiff_FullWindow_ReadsEveryPixelTopDown(bool tiled)
    {
        string path = TempPath(".tif");
        try
        {
            WriteRgbTiff(path, tiled, Compression.LZW);

            Assert.True(RasterImageDecoder.TryReadSize(path, out int width, out int height, out string? sizeError), sizeError);
            Assert.Equal((Width, Height), (width, height));
            Assert.True(RasterImageDecoder.TryDecode(path, new PixelWindow(0, 0, Width, Height), Width, Height, out RgbaRaster? raster, out string? error), error);

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                    AssertPixel(raster!, x, y, Expected(x, y), tolerance: 0);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TryDecode_RgbTiff_Window_ReadsOnlyThatWindow(bool tiled)
    {
        string path = TempPath(".tif");
        try
        {
            WriteRgbTiff(path, tiled, Compression.NONE);
            // Crosses a strip boundary and a tile boundary, and includes the short last strip / partial tiles.
            var window = new PixelWindow(13, 14, 19, 23);

            Assert.True(RasterImageDecoder.TryDecode(path, window, window.Width, window.Height, out RgbaRaster? raster, out string? error), error);

            for (int y = 0; y < window.Height; y++)
            {
                for (int x = 0; x < window.Width; x++)
                    AssertPixel(raster!, x, y, Expected(window.X0 + x, window.Y0 + y), tolerance: 0);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TryDecode_Downsampled_AveragesBlocks()
    {
        string path = TempPath(".tif");
        try
        {
            WriteRgbTiff(path, tiled: false, Compression.NONE);
            var window = new PixelWindow(0, 0, 4, 4);

            Assert.True(RasterImageDecoder.TryDecode(path, window, 2, 2, out RgbaRaster? raster, out string? error), error);

            // Top-left output pixel averages source (0..1, 0..1): R = mean(20, 30) = 25, G = mean(20, 30) = 25.
            AssertPixel(raster!, 0, 0, (25, 25, (byte)((0 + 7 + 3 + 10) / 4)), tolerance: 1);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TryDecode_JpegCompressedTiff_DecodesApproximately()
    {
        string path = TempPath(".tif");
        try
        {
            WriteRgbTiff(path, tiled: true, Compression.JPEG);

            Assert.True(RasterImageDecoder.TryDecode(path, new PixelWindow(0, 0, Width, Height), Width, Height, out RgbaRaster? raster, out string? error), error);

            // Lossy: compare a smooth region loosely, which still catches a flip (G would be off by ~200).
            AssertPixel(raster!, 5, 2, Expected(5, 2), tolerance: 40);
            AssertPixel(raster!, 5, 20, Expected(5, 20), tolerance: 40);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TryDecode_Png_ReadsTopDownWithAlpha()
    {
        string path = TempPath(".png");
        try
        {
            using (var bitmap = new Bitmap(2, 2, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                bitmap.SetPixel(0, 0, Color.FromArgb(255, 255, 0, 0));
                bitmap.SetPixel(1, 0, Color.FromArgb(0, 0, 0, 0));
                bitmap.SetPixel(0, 1, Color.FromArgb(255, 0, 0, 255));
                bitmap.SetPixel(1, 1, Color.FromArgb(255, 0, 255, 0));
                bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }

            Assert.True(RasterImageDecoder.TryDecode(path, new PixelWindow(0, 0, 2, 2), 2, 2, out RgbaRaster? raster, out string? error), error);

            AssertPixel(raster!, 0, 0, (255, 0, 0), tolerance: 0);
            Assert.Equal(0, raster!.Pixels[(1 * 4) + 3]);
            AssertPixel(raster, 0, 1, (0, 0, 255), tolerance: 0);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TryDecode_RgbTiffWithBlackCollar_CollarIsTransparentButInteriorBlackIsKept(bool tiled)
    {
        string path = TempPath(".tif");
        try
        {
            // A photo on a black collar: black right of x = 12 (the sea beyond a coast, as a JPEG writes it,
            // slightly off zero), and a black roof at (4..6, 8..10) inside the photo.
            static (byte, byte, byte) Photo(int x, int y) =>
                x >= 12 ? ((byte)3, (byte)2, (byte)4) :
                x is >= 4 and <= 6 && y is >= 8 and <= 10 ? ((byte)0, (byte)0, (byte)0) :
                ((byte)120, (byte)160, (byte)80);
            WriteRgbTiff(path, tiled, Compression.NONE, Photo);

            Assert.True(RasterImageDecoder.TryDecode(path, new PixelWindow(0, 0, Width, Height), Width, Height, out RgbaRaster? raster, out string? error), error);
            Assert.Equal(0, raster!.Pixels[(((5 * Width) + 15) * 4) + 3]);
            AssertPixel(raster, 5, 9, (0, 0, 0), tolerance: 0);
            AssertPixel(raster, 2, 2, (120, 160, 80), tolerance: 0);

            // Downsampled 4:1 across the coast: the mixed column keeps the photo's colour, not a dark seam,
            // with the photo's share as alpha.
            var window = new PixelWindow(0, 0, 20, 20);
            Assert.True(RasterImageDecoder.TryDecode(path, window, 5, 5, out RgbaRaster? small, out error), error);
            int mixed = ((2 * 5) + 3) * 4; // source columns 12..15 are all collar, so column 3 is cleared
            Assert.Equal(0, small!.Pixels[mixed + 3]);
            int photo = ((0 * 5) + 2) * 4; // source columns 8..11, all photo
            Assert.Equal((byte)120, small.Pixels[photo]);
            Assert.Equal(255, small.Pixels[photo + 3]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TryDecode_WindowInsideImage_DarkGroundAtWindowEdgeIsKept(bool tiled)
    {
        string path = TempPath(".tif");
        try
        {
            // A black shadow at (8..11, 8..11), well inside the photo. The window's left side is the image
            // border, but its right side (x = 10) cuts through the shadow: that edge is not collar.
            WriteRgbTiff(path, tiled, Compression.NONE, (x, y) =>
                x is >= 8 and <= 11 && y is >= 8 and <= 11 ? ((byte)0, (byte)0, (byte)0) : ((byte)120, (byte)160, (byte)80));

            var window = new PixelWindow(0, 5, 10, 15);
            Assert.True(RasterImageDecoder.TryDecode(path, window, window.Width, window.Height, out RgbaRaster? raster, out string? error), error);
            for (int y = 3; y <= 6; y++)
            {
                for (int x = 8; x <= 9; x++)
                {
                    AssertPixel(raster!, x, y, (0, 0, 0), tolerance: 0);
                    Assert.Equal(255, raster!.Pixels[(((y * window.Width) + x) * 4) + 3]);
                }
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void TryDecode_WindowInsideImage_OverviewDecidesTheCollar(bool withOverview, bool wedgeCleared)
    {
        string path = TempPath(".tif");
        try
        {
            // A 1024 px photo with a black collar wedge in its top-left corner (x + y < 400) and a black
            // shadow well inside it (450..549, 550..649). The window (100..600) touches no image border: the
            // wedge reaches the border only outside it, and the shadow crosses its bottom side.
            const int size = 1024;
            static (byte, byte, byte) Photo(int x, int y) =>
                x + y < 400 || (x is >= 450 and < 550 && y is >= 550 and < 650) ? ((byte)2, (byte)1, (byte)3) : ((byte)120, (byte)160, (byte)80);
            WriteTiffWithOverview(path, size, Photo, withOverview);

            var window = new PixelWindow(100, 100, 600, 600);
            Assert.True(RasterImageDecoder.TryDecode(path, window, 100, 100, out RgbaRaster? raster, out string? error), error);

            // Output is 5:1. The wedge covers window x + y < 200, so output (5, 5) is inside it.
            int wedgeAlpha = raster!.Pixels[(((5 * 100) + 5) * 4) + 3];
            Assert.Equal(wedgeCleared ? 0 : 255, wedgeAlpha);

            // The shadow covers window (350..449, 450..499): output (80, 95). Never collar, overview or not.
            AssertPixel(raster, 80, 95, (2, 1, 3), tolerance: 0);
            Assert.Equal(255, raster.Pixels[(((95 * 100) + 80) * 4) + 3]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void WriteTiffWithOverview(string path, int size, Func<int, int, (byte R, byte G, byte B)> pixel, bool withOverview)
    {
        using Tiff tiff = Tiff.Open(path, "w");
        foreach (int level in withOverview ? new[] { 1, 2 } : new[] { 1 })
        {
            int side = size / level;
            tiff.SetField(TiffTag.SUBFILETYPE, level == 1 ? 0 : (int)FileType.REDUCEDIMAGE);
            tiff.SetField(TiffTag.IMAGEWIDTH, side);
            tiff.SetField(TiffTag.IMAGELENGTH, side);
            tiff.SetField(TiffTag.SAMPLESPERPIXEL, 3);
            tiff.SetField(TiffTag.BITSPERSAMPLE, 8);
            tiff.SetField(TiffTag.PLANARCONFIG, PlanarConfig.CONTIG);
            tiff.SetField(TiffTag.COMPRESSION, Compression.NONE);
            tiff.SetField(TiffTag.PHOTOMETRIC, Photometric.RGB);
            tiff.SetField(TiffTag.ROWSPERSTRIP, 64);
            var scanline = new byte[side * 3];
            for (int y = 0; y < side; y++)
            {
                for (int x = 0; x < side; x++)
                {
                    var (r, g, b) = pixel(x * level, y * level);
                    scanline[x * 3] = r;
                    scanline[(x * 3) + 1] = g;
                    scanline[(x * 3) + 2] = b;
                }

                tiff.WriteScanline(scanline, y);
            }

            tiff.WriteDirectory();
        }
    }

    [Fact]
    public void TryDecode_DownsampledAcrossCollarEdge_KeepsPhotoColourWithPartialAlpha()
    {
        string path = TempPath(".tif");
        try
        {
            // Collar from x = 10: output pixel 2 (source 8..11 at 4:1) is half photo, half collar.
            WriteRgbTiff(path, tiled: false, Compression.NONE, (x, _) => x >= 10 ? ((byte)0, (byte)0, (byte)0) : ((byte)200, (byte)100, (byte)50));

            Assert.True(RasterImageDecoder.TryDecode(path, new PixelWindow(0, 0, 20, 20), 5, 5, out RgbaRaster? raster, out string? error), error);

            int edge = ((1 * 5) + 2) * 4;
            Assert.Equal((200, 100, 50), (raster!.Pixels[edge], raster.Pixels[edge + 1], raster.Pixels[edge + 2]));
            Assert.InRange(raster.Pixels[edge + 3], 120, 135);
            Assert.Equal(0, raster.Pixels[(((1 * 5) + 3) * 4) + 3]);
        }
        finally
        {
            File.Delete(path);
        }
    }

    private static void AssertPixel(RgbaRaster raster, int x, int y, (byte R, byte G, byte B) expected, int tolerance)
    {
        int i = ((y * raster.Width) + x) * 4;
        Assert.InRange(raster.Pixels[i], expected.R - tolerance, expected.R + tolerance);
        Assert.InRange(raster.Pixels[i + 1], expected.G - tolerance, expected.G + tolerance);
        Assert.InRange(raster.Pixels[i + 2], expected.B - tolerance, expected.B + tolerance);
        Assert.Equal(255, raster.Pixels[i + 3]);
    }

    private static void WriteRgbTiff(string path, bool tiled, Compression compression, Func<int, int, (byte R, byte G, byte B)>? pixel = null)
    {
        pixel ??= Expected;
        using Tiff tiff = Tiff.Open(path, "w");
        tiff.SetField(TiffTag.IMAGEWIDTH, Width);
        tiff.SetField(TiffTag.IMAGELENGTH, Height);
        tiff.SetField(TiffTag.SAMPLESPERPIXEL, 3);
        tiff.SetField(TiffTag.BITSPERSAMPLE, 8);
        tiff.SetField(TiffTag.PLANARCONFIG, PlanarConfig.CONTIG);
        tiff.SetField(TiffTag.COMPRESSION, compression);
        tiff.SetField(TiffTag.PHOTOMETRIC, compression == Compression.JPEG ? Photometric.YCBCR : Photometric.RGB);
        if (compression == Compression.JPEG)
            tiff.SetField(TiffTag.JPEGCOLORMODE, JpegColorMode.RGB);

        if (tiled)
        {
            const int tile = 16;
            tiff.SetField(TiffTag.TILEWIDTH, tile);
            tiff.SetField(TiffTag.TILELENGTH, tile);
            var buffer = new byte[tile * tile * 3];
            for (int ty = 0; ty < Height; ty += tile)
            {
                for (int tx = 0; tx < Width; tx += tile)
                {
                    Array.Clear(buffer);
                    for (int y = 0; y < tile; y++)
                    {
                        for (int x = 0; x < tile; x++)
                        {
                            // Pad partial tiles by repeating the edge, as real encoders do.
                            var (r, g, b) = pixel(Math.Min(tx + x, Width - 1), Math.Min(ty + y, Height - 1));
                            int i = ((y * tile) + x) * 3;
                            buffer[i] = r;
                            buffer[i + 1] = g;
                            buffer[i + 2] = b;
                        }
                    }

                    tiff.WriteTile(buffer, tx, ty, 0, 0);
                }
            }
        }
        else
        {
            tiff.SetField(TiffTag.ROWSPERSTRIP, 3);
            var scanline = new byte[Width * 3];
            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    var (r, g, b) = pixel(x, y);
                    scanline[x * 3] = r;
                    scanline[(x * 3) + 1] = g;
                    scanline[(x * 3) + 2] = b;
                }

                tiff.WriteScanline(scanline, y);
            }
        }

        tiff.WriteDirectory();
    }

    private static string TempPath(string extension) =>
        Path.Combine(Path.GetTempPath(), $"molehill-raster-{Guid.NewGuid():N}{extension}");
}
