namespace MoleHill.Core.Imagery;

/// <summary>
/// A host-free RGBA bitmap: four bytes per pixel, straight (not premultiplied) alpha, rows top-down.
/// Alpha 0 marks a pixel the image does not cover (an orthophoto's NoData collar, a PNG's clear area).
/// </summary>
public sealed class RgbaRaster
{
    public RgbaRaster(int width, int height, byte[] pixels)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        if (width <= 0 || height <= 0 || (long)width * height * 4 != pixels.Length)
            throw new ArgumentException("Raster dimensions must match its RGBA bytes.", nameof(pixels));
        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public int Width { get; }

    public int Height { get; }

    public byte[] Pixels { get; }

    /// <summary>
    /// Bilinear sample at image coordinates <paramref name="u"/> (0 left, 1 right) and <paramref name="v"/>
    /// (0 bottom, 1 top), the convention of a Rhino picture frame. Pixel centres sit at half-pixel offsets
    /// and the edge pixels extend to the border. The result is premultiplied, each channel 0..1, so
    /// a transparent neighbour does not bleed its colour into the blend.
    /// </summary>
    internal void SamplePremultiplied(double u, double v, out float r, out float g, out float b, out float a)
    {
        double px = (u * Width) - 0.5;
        double py = ((1.0 - v) * Height) - 0.5;
        int x0 = (int)Math.Floor(px);
        int y0 = (int)Math.Floor(py);
        float fx = (float)(px - x0);
        float fy = (float)(py - y0);
        int x1 = Math.Clamp(x0 + 1, 0, Width - 1);
        int y1 = Math.Clamp(y0 + 1, 0, Height - 1);
        x0 = Math.Clamp(x0, 0, Width - 1);
        y0 = Math.Clamp(y0, 0, Height - 1);

        r = g = b = a = 0f;
        Accumulate(x0, y0, (1f - fx) * (1f - fy), ref r, ref g, ref b, ref a);
        Accumulate(x1, y0, fx * (1f - fy), ref r, ref g, ref b, ref a);
        Accumulate(x0, y1, (1f - fx) * fy, ref r, ref g, ref b, ref a);
        Accumulate(x1, y1, fx * fy, ref r, ref g, ref b, ref a);
    }

    private void Accumulate(int x, int y, float weight, ref float r, ref float g, ref float b, ref float a)
    {
        if (weight <= 0f)
            return;

        int i = ((y * Width) + x) * 4;
        float alpha = Pixels[i + 3] * (1f / 255f) * weight;
        r += Pixels[i] * (1f / 255f) * alpha;
        g += Pixels[i + 1] * (1f / 255f) * alpha;
        b += Pixels[i + 2] * (1f / 255f) * alpha;
        a += alpha;
    }
}
