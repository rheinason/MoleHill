namespace MoleHill.Core.Imagery;

/// <summary>
/// Where an image lies in plan: a parallelogram with its bottom-left corner (image u = 0, v = 0) at
/// <see cref="OriginX"/>/<see cref="OriginY"/>, its right edge reached along <c>U</c> and its top edge
/// along <c>V</c>. A Rhino picture frame read in world XY is exactly this, rotated or skewed or not.
/// </summary>
public readonly record struct ImageFrame(double OriginX, double OriginY, double UX, double UY, double VX, double VY)
{
    // The frame's axes must be at least this far from parallel (sine of the angle between them) in plan.
    private const double MinimumAxisSine = 1e-6;

    /// <summary>Signed plan area of the frame; near zero for a frame stood on edge.</summary>
    public double Determinant => (UX * VY) - (UY * VX);

    /// <summary>Finite, and not collapsed to a line in plan.</summary>
    public bool IsValid
    {
        get
        {
            if (!double.IsFinite(OriginX) || !double.IsFinite(OriginY) || !double.IsFinite(UX) ||
                !double.IsFinite(UY) || !double.IsFinite(VX) || !double.IsFinite(VY))
                return false;

            double scale = ((UX * UX) + (UY * UY)) * ((VX * VX) + (VY * VY));
            return scale > 0.0 && Math.Abs(Determinant) > Math.Sqrt(scale) * MinimumAxisSine;
        }
    }

    /// <summary>Image coordinates of a plan point. Inside the frame both lie in [0, 1].</summary>
    public void WorldToImage(double x, double y, out double u, out double v)
    {
        double det = Determinant;
        double dx = x - OriginX;
        double dy = y - OriginY;
        u = ((dx * VY) - (dy * VX)) / det;
        v = ((UX * dy) - (UY * dx)) / det;
    }

    public void ImageToWorld(double u, double v, out double x, out double y)
    {
        x = OriginX + (u * UX) + (v * VX);
        y = OriginY + (u * UY) + (v * VY);
    }

    /// <summary>Plan length of one pixel of an image <paramref name="width"/> by <paramref name="height"/> drawn in this frame: the finer axis.</summary>
    public double PixelSize(int width, int height)
    {
        double across = Math.Sqrt((UX * UX) + (UY * UY)) / Math.Max(1, width);
        double up = Math.Sqrt((VX * VX) + (VY * VY)) / Math.Max(1, height);
        return Math.Min(across, up);
    }

    /// <summary>The frame of the part of the image between <c>u0..u1</c> and <c>v0..v1</c>.</summary>
    public ImageFrame Sub(double u0, double v0, double u1, double v1)
    {
        ImageToWorld(u0, v0, out double x, out double y);
        return new ImageFrame(x, y, UX * (u1 - u0), UY * (u1 - u0), VX * (v1 - v0), VY * (v1 - v0));
    }

    /// <summary>Plan bounds of the four corners.</summary>
    public PlanRect Bounds
    {
        get
        {
            double minX = OriginX + Math.Min(0.0, UX) + Math.Min(0.0, VX);
            double maxX = OriginX + Math.Max(0.0, UX) + Math.Max(0.0, VX);
            double minY = OriginY + Math.Min(0.0, UY) + Math.Min(0.0, VY);
            double maxY = OriginY + Math.Max(0.0, UY) + Math.Max(0.0, VY);
            return new PlanRect(minX, minY, maxX, maxY);
        }
    }
}
