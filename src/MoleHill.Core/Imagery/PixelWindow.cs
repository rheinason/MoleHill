namespace MoleHill.Core.Imagery;

/// <summary>Rows <c>Y0..Y1</c> and columns <c>X0..X1</c> (exclusive ends) of an image, rows counted from the top.</summary>
public readonly record struct PixelWindow(int X0, int Y0, int X1, int Y1)
{
    public int Width => X1 - X0;

    public int Height => Y1 - Y0;
}
