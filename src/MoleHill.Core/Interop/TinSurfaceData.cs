namespace MoleHill.Core.Interop;

/// <summary>One LandXML TIN surface: its points, visible faces and the source lines it was built from.</summary>
public sealed class TinSurfaceData
{
    public List<TinSurfacePoint> Points { get; } = new();
    public List<TinSurfaceTriangle> Triangles { get; } = new();
    public string Name { get; set; } = "Surface";
    public int? EpsgCode { get; set; }
    public string? CoordinateDescription { get; set; }

    /// <summary>The version of MoleHill writing the file, named in its application header.</summary>
    public string? ApplicationVersion { get; set; }

    public bool IsMoleHillExport { get; internal set; }

    /// <summary>Closed plan outlines for drafting. They never trim the TIN.</summary>
    public List<TinSurfaceSourceLine> Zones { get; } = new();

    /// <summary>The linear unit used by point coordinates in the LandXML document.</summary>
    public LandXmlLinearUnit LinearUnit { get; set; } = LandXmlLinearUnit.Meter;

    /// <summary>
    /// Faces the producer marked invisible (<c>i="1"</c>): trimmed away by a boundary, or the convex-hull fill
    /// between a corridor's edges. They are not part of the surface and are not in <see cref="Triangles"/>.
    /// </summary>
    public int HiddenTriangleCount { get; set; }

    /// <summary>The breaklines the surface was built from (<c>SourceData/Breaklines</c>), when the producer wrote them.</summary>
    public List<TinSurfaceSourceLine> Breaklines { get; } = new();

    /// <summary>The surface's boundaries (<c>SourceData/Boundaries</c>), when the producer wrote them.</summary>
    public List<TinSurfaceSourceLine> Boundaries { get; } = new();

    /// <summary>The contours the surface was built from (<c>SourceData/Contours</c>), each at its own elevation.</summary>
    public List<TinSurfaceSourceLine> Contours { get; } = new();
}

public readonly record struct TinSurfacePoint(int Id, double X, double Y, double Z);

public readonly record struct TinSurfaceTriangle(int A, int B, int C);

/// <summary>A vertex of a source polyline, in Cartesian X, Y, Z like <see cref="TinSurfacePoint"/>.</summary>
public readonly record struct TinSurfaceVertex(double X, double Y, double Z);

/// <summary>
/// One polyline from a surface's <c>SourceData</c>. <see cref="Kind"/> is the producer's type word as written
/// (<c>brkType</c> for a breakline: standard, wall, proximity...; <c>bndType</c> for a boundary: outer, void,
/// island, dataClip...). <see cref="HasElevation"/> is false for a 2D list, whose vertices carry Z = 0.
/// </summary>
public sealed record TinSurfaceSourceLine(
    string? Name,
    string? Description,
    string? Kind,
    bool HasElevation,
    IReadOnlyList<TinSurfaceVertex> Vertices);

public enum LandXmlLinearUnit
{
    Millimeter,
    Centimeter,
    Meter,
    Kilometer,
    Inch,
    Foot,
    UsSurveyFoot,
    Mile
}

public static class LandXmlLinearUnits
{
    public static double MetersPerUnit(LandXmlLinearUnit unit) => unit switch
    {
        LandXmlLinearUnit.Millimeter => 0.001,
        LandXmlLinearUnit.Centimeter => 0.01,
        LandXmlLinearUnit.Meter => 1.0,
        LandXmlLinearUnit.Kilometer => 1000.0,
        LandXmlLinearUnit.Inch => 0.0254,
        LandXmlLinearUnit.Foot => 0.3048,
        LandXmlLinearUnit.UsSurveyFoot => 1200.0 / 3937.0,
        LandXmlLinearUnit.Mile => 1609.344,
        _ => throw new ArgumentOutOfRangeException(nameof(unit))
    };
}
