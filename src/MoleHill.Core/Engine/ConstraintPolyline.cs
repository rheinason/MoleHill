namespace MoleHill.Core.Engine;

/// <summary>
/// Shared constraint polyline (flat XYZ points) used by remeshing, grading and the hosts.
/// </summary>
/// <param name="IsPlanningLine">
/// A line a card worked with rather than a designed one, such as Grade Path's cross-sections. Remeshing still
/// follows it; Simplify does not keep it.
/// </param>
public readonly record struct ConstraintPolyline(
    double[] Points,
    int PointCount,
    bool IsClosed,
    bool PreserveInputElevation = false,
    bool IsPlanningLine = false);
