namespace MoleHill.Core.Imagery;

/// <summary>Decode <see cref="Window"/> of a source at <see cref="OutputWidth"/> by <see cref="OutputHeight"/>; the result lies in <see cref="Frame"/>.</summary>
public readonly record struct SurfaceImageSourceRequest(PixelWindow Window, int OutputWidth, int OutputHeight, ImageFrame Frame);
