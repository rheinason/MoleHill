namespace MoleHill.Core.Imagery;

/// <summary>An axis-aligned plan rectangle.</summary>
public readonly record struct PlanRect(double MinX, double MinY, double MaxX, double MaxY)
{
    public double Width => MaxX - MinX;

    public double Height => MaxY - MinY;

    public bool IsEmpty => !(Width > 0.0) || !(Height > 0.0);

    public bool Intersects(PlanRect other) =>
        MinX < other.MaxX && other.MinX < MaxX && MinY < other.MaxY && other.MinY < MaxY;
}
