namespace MoleHill.Core.Imagery;

/// <summary>An image already decoded for a layout, and where it lies in plan.</summary>
public readonly record struct SurfaceImageLayer(ImageFrame Frame, RgbaRaster Raster);
