namespace MoleHill.Core.Imagery;

/// <summary>A source image's frame and full pixel size, known before anything is decoded.</summary>
public readonly record struct SurfaceImageSourceSize(ImageFrame Frame, int Width, int Height);
