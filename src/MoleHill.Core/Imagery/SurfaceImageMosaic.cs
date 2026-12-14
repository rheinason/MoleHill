namespace MoleHill.Core.Imagery;

/// <summary>
/// Paints the images a terrain drapes into one texture over its <see cref="SurfaceImageLayout"/>. One
/// texture, because a mesh carries one set of texture coordinates and one material: several photos, or
/// one photo cropped short of the terrain, become one picture with the terrain colour around them.
/// Later layers draw over earlier ones, alpha-blended, so a sharper photo listed last patches the one
/// under it, and an image's transparent or NoData pixels let the layer below show.
/// </summary>
public static class SurfaceImageMosaic
{
    public static RgbaRaster Compose(SurfaceImageLayout layout, IReadOnlyList<SurfaceImageLayer> layers, byte fillR, byte fillG, byte fillB)
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(layers);

        int width = layout.PixelWidth;
        int height = layout.PixelHeight;
        var pixels = new byte[checked(width * height * 4)];
        SurfaceImageLayer[] valid = layers.Where(layer => layer.Frame.IsValid).ToArray();
        float baseR = fillR / 255f, baseG = fillG / 255f, baseB = fillB / 255f;

        Parallel.For(0, height, row =>
        {
            // Rows run top-down: row 0 is the layout's top (max Y) edge.
            double y = layout.MaxY - ((row + 0.5) * layout.PixelSize);
            int offset = row * width * 4;
            for (int column = 0; column < width; column++, offset += 4)
            {
                double x = layout.MinX + ((column + 0.5) * layout.PixelSize);
                float r = baseR, g = baseG, b = baseB;
                foreach (SurfaceImageLayer layer in valid)
                {
                    layer.Frame.WorldToImage(x, y, out double u, out double v);
                    if (u < 0.0 || u > 1.0 || v < 0.0 || v > 1.0)
                        continue;

                    layer.Raster.SamplePremultiplied(u, v, out float sr, out float sg, out float sb, out float sa);
                    if (sa <= 0f)
                        continue;

                    float keep = 1f - sa;
                    r = sr + (r * keep);
                    g = sg + (g * keep);
                    b = sb + (b * keep);
                }

                pixels[offset] = ToByte(r);
                pixels[offset + 1] = ToByte(g);
                pixels[offset + 2] = ToByte(b);
                pixels[offset + 3] = 255;
            }
        });

        return new RgbaRaster(width, height, pixels);
    }

    private static byte ToByte(float value) => (byte)Math.Clamp((int)MathF.Round(value * 255f), 0, 255);
}
