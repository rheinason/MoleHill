namespace MoleHill.Core.Imagery;

/// <summary>
/// The plan grid one surface-image texture covers: an axis-aligned rectangle over the whole terrain,
/// cut into square pixels. Covering the whole terrain is deliberate. Texture coordinates then never
/// leave [0, 1], so no wrap or clamp rule can repeat a photo across ground it does not show; ground no
/// image reaches is filled with the terrain colour instead.
/// </summary>
public sealed record SurfaceImageLayout(double MinX, double MinY, double PixelSize, int PixelWidth, int PixelHeight)
{
    /// <summary>The longest texture side planned by default. 8192 is a texture every current GPU accepts.</summary>
    public const int DefaultMaxSide = 8192;

    public double MaxX => MinX + (PixelSize * PixelWidth);

    public double MaxY => MinY + (PixelSize * PixelHeight);

    public PlanRect Extent => new(MinX, MinY, MaxX, MaxY);

    /// <summary>Texture coordinates of a plan point: u right, v up, 0..1 across the layout.</summary>
    public void TextureCoordinate(double x, double y, out float u, out float v)
    {
        u = (float)((x - MinX) / (PixelSize * PixelWidth));
        v = (float)((y - MinY) / (PixelSize * PixelHeight));
    }

    /// <summary>
    /// Plans the texture for a terrain spanning <paramref name="terrainExtent"/>, at the finest pixel size
    /// among the images that reach it, coarsened only as far as <paramref name="maxSide"/> requires.
    /// False when no image overlaps the terrain.
    /// </summary>
    public static bool TryPlan(
        PlanRect terrainExtent,
        IReadOnlyList<SurfaceImageSourceSize> sources,
        int maxSide,
        out SurfaceImageLayout? layout)
    {
        ArgumentNullException.ThrowIfNull(sources);
        layout = null;
        if (terrainExtent.IsEmpty || maxSide < 2)
            return false;

        double pixel = double.PositiveInfinity;
        foreach (SurfaceImageSourceSize source in sources)
        {
            if (!source.Frame.IsValid || source.Width <= 0 || source.Height <= 0 ||
                !source.Frame.Bounds.Intersects(terrainExtent))
                continue;

            pixel = Math.Min(pixel, source.Frame.PixelSize(source.Width, source.Height));
        }

        if (!double.IsFinite(pixel) || pixel <= 0.0)
            return false;

        double longest = Math.Max(terrainExtent.Width, terrainExtent.Height);
        pixel = Math.Max(pixel, longest / (maxSide - 1));
        int width = Math.Clamp((int)Math.Ceiling(terrainExtent.Width / pixel) + 1, 2, maxSide);
        int height = Math.Clamp((int)Math.Ceiling(terrainExtent.Height / pixel) + 1, 2, maxSide);

        // Centre the pixel grid on the terrain, so the half pixel of margin falls on both sides.
        double minX = terrainExtent.MinX - (((width * pixel) - terrainExtent.Width) / 2.0);
        double minY = terrainExtent.MinY - (((height * pixel) - terrainExtent.Height) / 2.0);
        layout = new SurfaceImageLayout(minX, minY, pixel, width, height);
        return true;
    }

    /// <summary>
    /// The part of a source image this layout needs, and the size to decode it at so that it is no finer
    /// than the layout (a 20 000-pixel orthophoto under a small terrain is read as a small window, at
    /// texture resolution, not whole). Null when the image misses the layout.
    /// </summary>
    public SurfaceImageSourceRequest? PlanSource(SurfaceImageSourceSize source)
    {
        ImageFrame frame = source.Frame;
        if (!frame.IsValid || source.Width <= 0 || source.Height <= 0 || !frame.Bounds.Intersects(Extent))
            return null;

        double minU = double.PositiveInfinity, minV = double.PositiveInfinity;
        double maxU = double.NegativeInfinity, maxV = double.NegativeInfinity;
        foreach ((double x, double y) in new[] { (MinX, MinY), (MaxX, MinY), (MinX, MaxY), (MaxX, MaxY) })
        {
            frame.WorldToImage(x, y, out double u, out double v);
            minU = Math.Min(minU, u);
            maxU = Math.Max(maxU, u);
            minV = Math.Min(minV, v);
            maxV = Math.Max(maxV, v);
        }

        // One pixel of margin keeps bilinear sampling at the window's edge reading real neighbours.
        int x0 = Math.Clamp((int)Math.Floor(minU * source.Width) - 1, 0, source.Width);
        int x1 = Math.Clamp((int)Math.Ceiling(maxU * source.Width) + 1, 0, source.Width);
        int y0 = Math.Clamp((int)Math.Floor((1.0 - maxV) * source.Height) - 1, 0, source.Height);
        int y1 = Math.Clamp((int)Math.Ceiling((1.0 - minV) * source.Height) + 1, 0, source.Height);
        if (x1 <= x0 || y1 <= y0)
            return null;

        int windowWidth = x1 - x0;
        int windowHeight = y1 - y0;
        double sourcePixelU = Math.Sqrt((frame.UX * frame.UX) + (frame.UY * frame.UY)) / source.Width;
        double sourcePixelV = Math.Sqrt((frame.VX * frame.VX) + (frame.VY * frame.VY)) / source.Height;
        int outputWidth = Math.Clamp((int)Math.Ceiling(windowWidth * sourcePixelU / PixelSize), 1, windowWidth);
        int outputHeight = Math.Clamp((int)Math.Ceiling(windowHeight * sourcePixelV / PixelSize), 1, windowHeight);

        ImageFrame windowFrame = frame.Sub(
            (double)x0 / source.Width,
            1.0 - ((double)y1 / source.Height),
            (double)x1 / source.Width,
            1.0 - ((double)y0 / source.Height));
        return new SurfaceImageSourceRequest(new PixelWindow(x0, y0, x1, y1), outputWidth, outputHeight, windowFrame);
    }
}
