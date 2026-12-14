using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using BitMiracle.LibTiff.Classic;
using MoleHill.Core.Imagery;

// System.Drawing is Windows-only, and so is Rhino: the plug-in suppresses CA1416 project-wide, but the
// plain net8.0 test project compiles this file as linked source too.
#pragma warning disable CA1416

namespace MoleHill.Rhino.Services;

/// <summary>
/// Decodes the colour of a draped image (an orthophoto, a site plan) into a <see cref="RgbaRaster"/>,
/// reading only a window of it and box-filtering down to the size asked for.
///
/// TIFF goes through LibTiff.Net's RGBA interface, which covers the layouts orthophotos ship in (striped
/// or tiled, LZW, Deflate, JPEG/YCbCr, 16-bit, an alpha band) and is read a strip or a band of tiles at a
/// time: a 20 000-pixel photo under a small terrain never sits in memory whole. A GDAL NoData value
/// or an alpha band becomes transparency; a photo with neither has its black collar found instead (see
/// <see cref="BoxFilter"/>), so the collar around a photo does not paint the ground. Everything else
/// (PNG, JPEG, BMP) goes through System.Drawing, which decodes the whole file.
/// </summary>
internal static class RasterImageDecoder
{
    /// <summary>A non-TIFF image larger than this is refused: System.Drawing decodes it whole.</summary>
    public const long MaxWholeDecodePixels = 256L * 1024 * 1024;

    /// <summary>The most pixels one strip, tile or band buffer may hold (an int array of this length is 1 GB).</summary>
    private const long MaxBufferPixels = 256L * 1024 * 1024;

    /// <summary>
    /// Which sides of the decoded window lie on the image's own border. A collar surrounds the photo's
    /// footprint, so it always reaches the image border; a window side inside the image (the terrain
    /// covers only part of a large photo) cuts through the photo, and dark ground there is not collar.
    /// </summary>
    private readonly record struct CollarSides(bool Left, bool Right, bool Top, bool Bottom)
    {
        public CollarSides(PixelWindow window, int imageWidth, int imageHeight)
            : this(window.X0 == 0, window.X1 == imageWidth, window.Y0 == 0, window.Y1 == imageHeight)
        {
        }
    }

    public static bool TryReadSize(string path, out int width, out int height, out string? error)
    {
        width = height = 0;
        error = null;
        try
        {
            if (IsTiff(path))
            {
                using Tiff? tiff = OpenTiff(path);
                if (tiff != null)
                {
                    width = GetInt(tiff, TiffTag.IMAGEWIDTH);
                    height = GetInt(tiff, TiffTag.IMAGELENGTH);
                    return Validate(width, height, out error);
                }
            }

            using var stream = File.OpenRead(path);
            using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: false);
            width = image.Width;
            height = image.Height;
            return Validate(width, height, out error);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException or ExternalException)
        {
            error = $"The image '{Path.GetFileName(path)}' could not be read: {ex.Message}";
            return false;
        }
    }

    public static bool TryDecode(string path, PixelWindow window, int outputWidth, int outputHeight, out RgbaRaster? raster, out string? error)
    {
        raster = null;
        error = null;
        if (window.Width <= 0 || window.Height <= 0 || outputWidth <= 0 || outputHeight <= 0)
        {
            error = "The requested image window is empty.";
            return false;
        }

        try
        {
            if (IsTiff(path))
            {
                using Tiff? tiff = OpenTiff(path);
                if (tiff != null)
                    return TryDecodeTiff(tiff, path, window, outputWidth, outputHeight, out raster, out error);
            }

            return TryDecodeWhole(path, window, outputWidth, outputHeight, out raster, out error);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or OutOfMemoryException or ExternalException)
        {
            error = $"The image '{Path.GetFileName(path)}' could not be decoded: {ex.Message}";
            return false;
        }
    }

    private static bool TryDecodeTiff(Tiff tiff, string path, PixelWindow window, int outputWidth, int outputHeight, out RgbaRaster? raster, out string? error)
    {
        raster = null;
        error = null;
        int width = GetInt(tiff, TiffTag.IMAGEWIDTH);
        int height = GetInt(tiff, TiffTag.IMAGELENGTH);
        if (!Validate(width, height, out error))
            return false;
        if (window.X1 > width || window.Y1 > height || window.X0 < 0 || window.Y0 < 0)
        {
            error = "The requested window lies outside the image.";
            return false;
        }

        double? noData = GeoTiffElevationReader.TryReadAsciiDoubleTag(path, GeoTiffElevationReader.GdalNoDataTag);
        int noDataByte = noData is { } value && value >= 0 && value <= 255 && value == Math.Floor(value) ? (int)value : -1;
        // An image that says nothing about where it is empty gets its black collar found instead.
        bool findCollar = noDataByte < 0 && tiff.GetField(TiffTag.EXTRASAMPLES) == null;
        var filter = new BoxFilter(window, outputWidth, outputHeight, findCollar ? new CollarSides(window, width, height) : null);
        var row = new int[window.Width];

        if (tiff.IsTiled())
        {
            int tileWidth = GetInt(tiff, TiffTag.TILEWIDTH);
            int tileHeight = GetInt(tiff, TiffTag.TILELENGTH);
            if (tileWidth <= 0 || tileHeight <= 0)
            {
                error = "The TIFF tile size is invalid.";
                return false;
            }

            if ((long)tileWidth * tileHeight > MaxBufferPixels || (long)window.Width * tileHeight > MaxBufferPixels)
            {
                error = $"'{Path.GetFileName(path)}' has tiles too large to read ({tileWidth:N0} x {tileHeight:N0}).";
                return false;
            }

            var tile = new int[tileWidth * tileHeight];
            // One band of tiles across the window at a time, flattened into rows of the window.
            var band = new int[window.Width * tileHeight];
            for (int bandTop = window.Y0 / tileHeight * tileHeight; bandTop < window.Y1; bandTop += tileHeight)
            {
                int rowsInImage = Math.Min(tileHeight, height - bandTop);
                for (int tileLeft = window.X0 / tileWidth * tileWidth; tileLeft < window.X1; tileLeft += tileWidth)
                {
                    if (!tiff.ReadRGBATile(tileLeft, bandTop, tile))
                    {
                        error = $"The TIFF tile at ({tileLeft}, {bandTop}) could not be decoded.";
                        return false;
                    }

                    // The RGBA tile is bottom-up across the full tile height: image row bandTop + k is
                    // tile row tileHeight - 1 - k, also for a partial tile at the image's bottom edge.
                    int from = Math.Max(tileLeft, window.X0);
                    int to = Math.Min(tileLeft + tileWidth, window.X1);
                    for (int k = 0; k < rowsInImage; k++)
                    {
                        int source = ((tileHeight - 1 - k) * tileWidth) + (from - tileLeft);
                        int target = (k * window.Width) + (from - window.X0);
                        Array.Copy(tile, source, band, target, to - from);
                    }
                }

                for (int k = 0; k < rowsInImage; k++)
                {
                    int imageRow = bandTop + k;
                    if (imageRow < window.Y0 || imageRow >= window.Y1)
                        continue;

                    Array.Copy(band, k * window.Width, row, 0, window.Width);
                    filter.AddRow(imageRow, row, noDataByte);
                }
            }
        }
        else
        {
            int rowsPerStrip = Math.Clamp(GetDefaultedInt(tiff, TiffTag.ROWSPERSTRIP, height), 1, height);
            if ((long)width * rowsPerStrip > MaxBufferPixels)
            {
                // A large image stored as one strip has to be decoded whole, which cannot fit.
                error = $"'{Path.GetFileName(path)}' is stored in strips too large to read ({width:N0} x {rowsPerStrip:N0} pixels each). Save it as a tiled GeoTIFF.";
                return false;
            }

            var strip = new int[width * rowsPerStrip];
            for (int stripTop = window.Y0 / rowsPerStrip * rowsPerStrip; stripTop < window.Y1; stripTop += rowsPerStrip)
            {
                if (!tiff.ReadRGBAStrip(stripTop, strip))
                {
                    error = $"The TIFF strip at row {stripTop} could not be decoded.";
                    return false;
                }

                // The RGBA strip is bottom-up across the rows it holds: image row stripTop + k is strip
                // row rowsRead - 1 - k (a short last strip holds fewer rows, not blank ones).
                int rowsRead = Math.Min(rowsPerStrip, height - stripTop);
                for (int k = 0; k < rowsRead; k++)
                {
                    int imageRow = stripTop + k;
                    if (imageRow < window.Y0 || imageRow >= window.Y1)
                        continue;

                    Array.Copy(strip, ((rowsRead - 1 - k) * width) + window.X0, row, 0, window.Width);
                    filter.AddRow(imageRow, row, noDataByte);
                }
            }
        }

        raster = filter.Finish();
        return true;
    }

    private static bool TryDecodeWhole(string path, PixelWindow window, int outputWidth, int outputHeight, out RgbaRaster? raster, out string? error)
    {
        raster = null;
        // Measured from the header first: constructing the Bitmap decodes every pixel, so checking its
        // size afterwards would refuse an oversized file only once it had been loaded.
        if (!TryReadSize(path, out int fileWidth, out int fileHeight, out error))
            return false;
        if ((long)fileWidth * fileHeight > MaxWholeDecodePixels)
        {
            error = $"'{Path.GetFileName(path)}' is too large to read whole ({fileWidth:N0} x {fileHeight:N0}). Save it as a tiled GeoTIFF.";
            return false;
        }

        using var bitmap = new Bitmap(path);
        if (!Validate(bitmap.Width, bitmap.Height, out error))
            return false;
        if (window.X1 > bitmap.Width || window.Y1 > bitmap.Height)
        {
            error = "The requested window lies outside the image.";
            return false;
        }

        var filter = new BoxFilter(
            window,
            outputWidth,
            outputHeight,
            Image.IsAlphaPixelFormat(bitmap.PixelFormat) ? null : new CollarSides(window, bitmap.Width, bitmap.Height));
        var row = new int[window.Width];
        BitmapData data = bitmap.LockBits(
            new Rectangle(window.X0, window.Y0, window.Width, window.Height),
            ImageLockMode.ReadOnly,
            PixelFormat.Format32bppArgb);
        try
        {
            var bgra = new byte[window.Width * 4];
            for (int k = 0; k < window.Height; k++)
            {
                Marshal.Copy(data.Scan0 + (k * data.Stride), bgra, 0, bgra.Length);
                for (int x = 0; x < window.Width; x++)
                {
                    int i = x * 4;
                    // Pack as LibTiff's ABGR so both paths share one filter.
                    row[x] = bgra[i + 2] | (bgra[i + 1] << 8) | (bgra[i] << 16) | (bgra[i + 3] << 24);
                }

                filter.AddRow(window.Y0 + k, row, noDataByte: -1);
            }
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        raster = filter.Finish();
        return true;
    }

    private static bool IsTiff(string path)
    {
        string extension = Path.GetExtension(path);
        return extension.Equals(".tif", StringComparison.OrdinalIgnoreCase) ||
               extension.Equals(".tiff", StringComparison.OrdinalIgnoreCase);
    }

    private static Tiff? OpenTiff(string path) => Tiff.Open(path, "r");

    private static bool Validate(int width, int height, out string? error)
    {
        error = width > 0 && height > 0 ? null : "The image has invalid dimensions.";
        return error == null;
    }

    private static int GetInt(Tiff tiff, TiffTag tag)
    {
        FieldValue[]? field = tiff.GetField(tag);
        return field is { Length: > 0 } ? field[0].ToInt() : 0;
    }

    private static int GetDefaultedInt(Tiff tiff, TiffTag tag, int fallback)
    {
        FieldValue[]? field = tiff.GetFieldDefaulted(tag);
        return field is { Length: > 0 } ? field[0].ToInt() : fallback;
    }

    /// <summary>
    /// Averages source rows, arriving top-down, into the output grid one output row at a time, with
    /// alpha weighting so transparent pixels do not darken their neighbours.
    ///
    /// With <c>findCollar</c> it also masks the black collar an orthophoto without an alpha band or a
    /// NoData value carries around its footprint (the sea beyond a coastline, the corners of a rotated
    /// photo), the way GDAL's nearblack does: near-black source pixels are counted apart, and output
    /// pixels that are mostly near-black and connected to the image's border become transparent (only
    /// the window sides on that border seed it). A dark roof inside the photo is not connected to the
    /// border and keeps its colour. A collar whose link to the border lies wholly outside the window is
    /// not found. A pixel straddling the
    /// collar's edge keeps only its photo colour, with the photo's share as its alpha, so no dark seam is
    /// left behind.
    /// </summary>
    private sealed class BoxFilter
    {
        /// <summary>The largest channel value a collar pixel may have: GDAL nearblack's default.</summary>
        public const int CollarNear = 15;

        private readonly PixelWindow _window;
        private readonly int _outputWidth;
        private readonly int _outputHeight;
        private readonly bool _findCollar;
        private readonly CollarSides _collarSides;
        private readonly int[] _columnTarget;
        private readonly long[] _sumR, _sumG, _sumB, _sumA;
        private readonly long[] _photoR, _photoG, _photoB, _photoA;
        private readonly int[] _count, _darkCount;
        private readonly byte[] _pixels;
        private readonly byte[]? _photoPixels;
        private readonly float[]? _darkShare;
        private int _currentRow = -1;

        public BoxFilter(PixelWindow window, int outputWidth, int outputHeight, CollarSides? collarSides)
        {
            _window = window;
            _outputWidth = outputWidth;
            _outputHeight = outputHeight;
            bool findCollar = collarSides is { } sides && (sides.Left || sides.Right || sides.Top || sides.Bottom);
            _findCollar = findCollar;
            _collarSides = collarSides ?? default;
            _columnTarget = new int[window.Width];
            for (int x = 0; x < window.Width; x++)
                _columnTarget[x] = (int)((long)x * outputWidth / window.Width);

            _sumR = new long[outputWidth];
            _sumG = new long[outputWidth];
            _sumB = new long[outputWidth];
            _sumA = new long[outputWidth];
            _photoR = new long[outputWidth];
            _photoG = new long[outputWidth];
            _photoB = new long[outputWidth];
            _photoA = new long[outputWidth];
            _count = new int[outputWidth];
            _darkCount = new int[outputWidth];
            _pixels = new byte[checked(outputWidth * outputHeight * 4)];
            if (findCollar)
            {
                _photoPixels = new byte[_pixels.Length];
                _darkShare = new float[outputWidth * outputHeight];
            }
        }

        public void AddRow(int imageRow, int[] abgr, int noDataByte)
        {
            int target = (int)((long)(imageRow - _window.Y0) * _outputHeight / _window.Height);
            if (target != _currentRow)
            {
                Flush();
                _currentRow = target;
            }

            for (int x = 0; x < _window.Width; x++)
            {
                int pixel = abgr[x];
                int r = Tiff.GetR(pixel), g = Tiff.GetG(pixel), b = Tiff.GetB(pixel), a = Tiff.GetA(pixel);
                if (noDataByte >= 0 && r == noDataByte && g == noDataByte && b == noDataByte)
                    a = 0;

                int column = _columnTarget[x];
                _sumR[column] += r * a;
                _sumG[column] += g * a;
                _sumB[column] += b * a;
                _sumA[column] += a;
                _count[column]++;
                if (!_findCollar)
                    continue;

                if (r <= CollarNear && g <= CollarNear && b <= CollarNear)
                {
                    _darkCount[column]++;
                }
                else
                {
                    _photoR[column] += r * a;
                    _photoG[column] += g * a;
                    _photoB[column] += b * a;
                    _photoA[column] += a;
                }
            }
        }

        public RgbaRaster Finish()
        {
            Flush();
            if (_findCollar)
                MaskCollar();
            return new RgbaRaster(_outputWidth, _outputHeight, _pixels);
        }

        private void Flush()
        {
            if (_currentRow < 0 || _currentRow >= _outputHeight)
                return;

            int offset = _currentRow * _outputWidth * 4;
            for (int x = 0; x < _outputWidth; x++, offset += 4)
            {
                if (_count[x] > 0 && _sumA[x] > 0)
                {
                    _pixels[offset] = (byte)(_sumR[x] / _sumA[x]);
                    _pixels[offset + 1] = (byte)(_sumG[x] / _sumA[x]);
                    _pixels[offset + 2] = (byte)(_sumB[x] / _sumA[x]);
                    _pixels[offset + 3] = (byte)(_sumA[x] / _count[x]);
                }

                if (_findCollar && _count[x] > 0)
                {
                    _darkShare![(_currentRow * _outputWidth) + x] = (float)_darkCount[x] / _count[x];
                    if (_photoA[x] > 0)
                    {
                        _photoPixels![offset] = (byte)(_photoR[x] / _photoA[x]);
                        _photoPixels[offset + 1] = (byte)(_photoG[x] / _photoA[x]);
                        _photoPixels[offset + 2] = (byte)(_photoB[x] / _photoA[x]);
                        _photoPixels[offset + 3] = (byte)(_photoA[x] / _count[x]);
                    }
                }

                _sumR[x] = _sumG[x] = _sumB[x] = _sumA[x] = 0;
                _photoR[x] = _photoG[x] = _photoB[x] = _photoA[x] = 0;
                _count[x] = _darkCount[x] = 0;
            }
        }

        /// <summary>
        /// Clears the mostly-dark pixels connected to the image's border, then gives every pixel touching
        /// the cleared region its photo-only colour, so the collar's mixed edge pixels lose their black.
        /// </summary>
        private void MaskCollar()
        {
            int width = _outputWidth, height = _outputHeight;
            float[] share = _darkShare!;
            var cleared = new bool[width * height];
            var stack = new Stack<int>();
            void Seed(int index)
            {
                if (!cleared[index] && share[index] > 0.5f)
                {
                    cleared[index] = true;
                    stack.Push(index);
                }
            }

            for (int x = 0; x < width; x++)
            {
                if (_collarSides.Top) Seed(x);
                if (_collarSides.Bottom) Seed(((height - 1) * width) + x);
            }
            for (int y = 0; y < height; y++)
            {
                if (_collarSides.Left) Seed(y * width);
                if (_collarSides.Right) Seed((y * width) + width - 1);
            }

            bool any = stack.Count > 0;
            while (stack.Count > 0)
            {
                int index = stack.Pop();
                int x = index % width, y = index / width;
                if (x > 0) Seed(index - 1);
                if (x < width - 1) Seed(index + 1);
                if (y > 0) Seed(index - width);
                if (y < height - 1) Seed(index + width);
            }
            if (!any)
                return;

            for (int index = 0; index < cleared.Length; index++)
            {
                int offset = index * 4;
                if (cleared[index])
                {
                    _pixels[offset + 3] = 0;
                    continue;
                }

                if (share[index] <= 0f || !TouchesCleared(cleared, index, width, height))
                    continue;

                _pixels[offset] = _photoPixels![offset];
                _pixels[offset + 1] = _photoPixels[offset + 1];
                _pixels[offset + 2] = _photoPixels[offset + 2];
                _pixels[offset + 3] = _photoPixels[offset + 3];
            }
        }

        private static bool TouchesCleared(bool[] cleared, int index, int width, int height)
        {
            int x = index % width, y = index / width;
            return (x > 0 && cleared[index - 1]) || (x < width - 1 && cleared[index + 1]) ||
                   (y > 0 && cleared[index - width]) || (y < height - 1 && cleared[index + width]);
        }
    }
}
