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

    /// <summary>The longer side an overview needs to judge the collar by, and the most pixels one may hold.</summary>
    private const int MinOverviewSide = 512;
    private const long MaxOverviewPixels = 4L * 1024 * 1024;

    /// <summary>
    /// Where the black collar of a decoded window can start. A collar surrounds the photo's footprint, so
    /// it is near-black ground connected to the image's own border. A window side on that border can seed
    /// it directly. A window side inside the image (the terrain covers only part of a large photo) cuts
    /// through the photo, where dark ground is not collar unless the whole image says so: <see cref="Map"/>,
    /// the collar found on a small overview of the entire image, decides that. Without one (a TIFF with no
    /// overviews), only the border sides seed.
    /// </summary>
    private sealed class CollarGuide
    {
        private readonly PixelWindow _window;
        private readonly int _imageWidth;
        private readonly int _imageHeight;

        public CollarGuide(PixelWindow window, int imageWidth, int imageHeight, CollarMap? map)
        {
            _window = window;
            _imageWidth = imageWidth;
            _imageHeight = imageHeight;
            Left = window.X0 == 0;
            Right = window.X1 == imageWidth;
            Top = window.Y0 == 0;
            Bottom = window.Y1 == imageHeight;
            Map = map;
        }

        public bool Left { get; }
        public bool Right { get; }
        public bool Top { get; }
        public bool Bottom { get; }
        public CollarMap? Map { get; }

        public bool CanSeed => Left || Right || Top || Bottom || Map != null;

        /// <summary>True when the overview calls the centre of output pixel (x, y) collar.</summary>
        public bool MapSaysCollar(int x, int y, int outputWidth, int outputHeight)
        {
            if (Map == null)
                return false;

            double sourceX = _window.X0 + ((x + 0.5) * _window.Width / outputWidth);
            double sourceY = _window.Y0 + ((y + 0.5) * _window.Height / outputHeight);
            return Map.IsCollar(sourceX / _imageWidth, sourceY / _imageHeight);
        }

        /// <summary>Whether a guide is worth building: the window must not already reach every border.</summary>
        public static bool NeedsMap(PixelWindow window, int imageWidth, int imageHeight) =>
            window.X0 != 0 || window.Y0 != 0 || window.X1 != imageWidth || window.Y1 != imageHeight;
    }

    /// <summary>
    /// The collar of a whole image at low resolution: near-black pixels connected to the image border,
    /// found by flood fill the way GDAL's nearblack walks in from the edges.
    /// </summary>
    private sealed class CollarMap
    {
        private readonly bool[] _collar;
        private readonly int _width;
        private readonly int _height;

        private CollarMap(bool[] collar, int width, int height)
        {
            _collar = collar;
            _width = width;
            _height = height;
        }

        /// <summary><paramref name="isDark"/> is indexed top-down, row by row.</summary>
        public static CollarMap FromDark(bool[] isDark, int width, int height)
        {
            var collar = new bool[width * height];
            var stack = new Stack<int>();
            void Seed(int index)
            {
                if (isDark[index] && !collar[index])
                {
                    collar[index] = true;
                    stack.Push(index);
                }
            }

            for (int x = 0; x < width; x++)
            {
                Seed(x);
                Seed(((height - 1) * width) + x);
            }
            for (int y = 0; y < height; y++)
            {
                Seed(y * width);
                Seed((y * width) + width - 1);
            }
            while (stack.Count > 0)
            {
                int index = stack.Pop();
                int x = index % width, y = index / width;
                if (x > 0) Seed(index - 1);
                if (x < width - 1) Seed(index + 1);
                if (y > 0) Seed(index - width);
                if (y < height - 1) Seed(index + width);
            }

            return new CollarMap(collar, width, height);
        }

        /// <summary><paramref name="u"/> and <paramref name="v"/> run 0..1 across the image, v from the top.</summary>
        public bool IsCollar(double u, double v)
        {
            int x = Math.Clamp((int)(u * _width), 0, _width - 1);
            int y = Math.Clamp((int)(v * _height), 0, _height - 1);
            return _collar[(y * _width) + x];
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
        CollarGuide? collar = null;
        if (findCollar)
        {
            CollarMap? map = CollarGuide.NeedsMap(window, width, height) ? ReadOverviewCollarMap(tiff, width) : null;
            collar = new CollarGuide(window, width, height, map);
        }

        var filter = new BoxFilter(window, outputWidth, outputHeight, collar);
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

    /// <summary>
    /// The collar of the whole image, judged on its smallest overview with a side of at least
    /// <see cref="MinOverviewSide"/> (GDAL writes them; the full image would be far too much to read).
    /// Null when the TIFF has none. Leaves the TIFF on its first directory either way.
    /// </summary>
    private static CollarMap? ReadOverviewCollarMap(Tiff tiff, int width)
    {
        CollarMap? map = null;
        try
        {
            short best = -1;
            long bestPixels = long.MaxValue;
            int bestWidth = 0, bestHeight = 0;
            short count = tiff.NumberOfDirectories();
            for (short directory = 1; directory < count; directory++)
            {
                if (!tiff.SetDirectory(directory))
                    break;

                FieldValue[]? subfile = tiff.GetField(TiffTag.SUBFILETYPE);
                int type = subfile is { Length: > 0 } ? subfile[0].ToInt() : 0;
                if ((type & (int)FileType.REDUCEDIMAGE) == 0 || (type & (int)FileType.MASK) != 0)
                    continue;

                int w = GetInt(tiff, TiffTag.IMAGEWIDTH);
                int h = GetInt(tiff, TiffTag.IMAGELENGTH);
                long pixels = (long)w * h;
                if (w <= 0 || h <= 0 || w >= width || Math.Max(w, h) < MinOverviewSide || pixels > MaxOverviewPixels)
                    continue;

                if (pixels < bestPixels)
                {
                    best = directory;
                    bestPixels = pixels;
                    bestWidth = w;
                    bestHeight = h;
                }
            }

            if (best > 0 && tiff.SetDirectory(best))
            {
                var abgr = new int[bestWidth * bestHeight];
                if (tiff.ReadRGBAImageOriented(bestWidth, bestHeight, abgr, Orientation.TOPLEFT))
                {
                    var dark = new bool[abgr.Length];
                    for (int i = 0; i < abgr.Length; i++)
                        dark[i] = IsNearBlack(Tiff.GetR(abgr[i]), Tiff.GetG(abgr[i]), Tiff.GetB(abgr[i]));
                    map = CollarMap.FromDark(dark, bestWidth, bestHeight);
                }
            }
        }
        finally
        {
            tiff.SetDirectory(0);
        }

        return map;
    }

    /// <summary>
    /// The collar of a whole System.Drawing image, sampled on a grid of at most
    /// <see cref="MinOverviewSide"/> on the longer side, one source row locked at a time.
    /// </summary>
    private static CollarMap ReadSampledCollarMap(Bitmap bitmap)
    {
        double step = Math.Max(1.0, (double)Math.Max(bitmap.Width, bitmap.Height) / MinOverviewSide);
        int mapWidth = Math.Max(1, (int)(bitmap.Width / step));
        int mapHeight = Math.Max(1, (int)(bitmap.Height / step));
        var dark = new bool[mapWidth * mapHeight];
        var bgra = new byte[bitmap.Width * 4];
        for (int y = 0; y < mapHeight; y++)
        {
            int sourceY = Math.Min(bitmap.Height - 1, (int)((y + 0.5) * step));
            BitmapData data = bitmap.LockBits(new Rectangle(0, sourceY, bitmap.Width, 1), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                Marshal.Copy(data.Scan0, bgra, 0, bgra.Length);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }

            for (int x = 0; x < mapWidth; x++)
            {
                int i = Math.Min(bitmap.Width - 1, (int)((x + 0.5) * step)) * 4;
                dark[(y * mapWidth) + x] = IsNearBlack(bgra[i + 2], bgra[i + 1], bgra[i]);
            }
        }

        return CollarMap.FromDark(dark, mapWidth, mapHeight);
    }

    private static bool IsNearBlack(int r, int g, int b) =>
        r <= BoxFilter.CollarNear && g <= BoxFilter.CollarNear && b <= BoxFilter.CollarNear;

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

        CollarGuide? collar = null;
        if (!Image.IsAlphaPixelFormat(bitmap.PixelFormat))
        {
            CollarMap? map = CollarGuide.NeedsMap(window, bitmap.Width, bitmap.Height) ? ReadSampledCollarMap(bitmap) : null;
            collar = new CollarGuide(window, bitmap.Width, bitmap.Height, map);
        }

        var filter = new BoxFilter(window, outputWidth, outputHeight, collar);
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
    /// pixels that are mostly near-black and connected to the image's border become transparent (see
    /// <see cref="CollarGuide"/> for where that connection is judged). A dark roof inside the photo is not
    /// connected to the border and keeps its colour. A pixel straddling the collar's edge keeps only its photo colour, with the photo's share as its alpha, so no dark seam is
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
        private readonly CollarGuide? _collar;
        private readonly int[] _columnTarget;
        private readonly long[] _sumR, _sumG, _sumB, _sumA;
        private readonly long[] _photoR, _photoG, _photoB, _photoA;
        private readonly int[] _count, _darkCount;
        private readonly byte[] _pixels;
        private readonly byte[]? _photoPixels;
        private readonly float[]? _darkShare;
        private int _currentRow = -1;

        public BoxFilter(PixelWindow window, int outputWidth, int outputHeight, CollarGuide? collar)
        {
            _window = window;
            _outputWidth = outputWidth;
            _outputHeight = outputHeight;
            bool findCollar = collar is { CanSeed: true };
            _findCollar = findCollar;
            _collar = collar;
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

            CollarGuide collar = _collar!;
            for (int x = 0; x < width; x++)
            {
                if (collar.Top) Seed(x);
                if (collar.Bottom) Seed(((height - 1) * width) + x);
            }
            for (int y = 0; y < height; y++)
            {
                if (collar.Left) Seed(y * width);
                if (collar.Right) Seed((y * width) + width - 1);
            }

            // Dark ground the whole-image overview calls collar, wherever the window cut it off from the border.
            if (collar.Map != null)
            {
                for (int index = 0; index < share.Length; index++)
                {
                    if (share[index] > 0.5f && collar.MapSaysCollar(index % width, index / width, width, height))
                        Seed(index);
                }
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
