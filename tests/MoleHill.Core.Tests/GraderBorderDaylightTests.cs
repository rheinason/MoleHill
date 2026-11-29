using MoleHill.Core.Engine;
using MoleHill.Core.Grading;
using Xunit;

namespace MoleHill.Core.Tests;

/// <summary>
/// A road or pad designed out to the terrain's edge has batter stations whose slope leaves the terrain
/// before meeting ground. That is an ordinary design case, so it is reported as information, never as a
/// warning. The scene is the manual's Quick Start: its road, first drawn from border to border, turned the
/// status orange on the manual's first image.
/// </summary>
public class GraderBorderDaylightTests
{
    [Fact]
    public void PathGrade_RoadRunningToTheBorder_ReportsBorderAsInformationNotWarning()
    {
        GradingResult result = GradeQuickStartRoad(x0: 0.0, x1: 80.0, endZ: 11.5);

        Assert.DoesNotContain(result.StructuredDiagnostics, d => d.Severity == GradingDiagnosticSeverity.Warning);
        Assert.Contains(result.StructuredDiagnostics, d =>
            d.Severity == GradingDiagnosticSeverity.Information && d.Code == "grade_path.daylight.border");
    }

    [Fact]
    public void PathGrade_RoadInsideTheTerrain_ReportsNoBorderDaylight()
    {
        GradingResult result = GradeQuickStartRoad(x0: 8.0, x1: 72.0, endZ: 11.4);

        Assert.DoesNotContain(result.StructuredDiagnostics, d => d.Code.Contains("daylight", StringComparison.Ordinal));
    }

    private static GradingResult GradeQuickStartRoad(double x0, double x1, double endZ)
    {
        // The Quick Start's 12 survey points plus its one breakline (last three vertices).
        double[] points =
        {
            0, 0, 10, 40, 0, 10.5, 80, 0, 11, 0, 30, 11, 40, 30, 12, 80, 30, 13,
            0, 60, 12.5, 40, 60, 14, 80, 60, 15.5, 0, 90, 14, 40, 90, 16, 80, 90, 18,
            10, 20, 11.2, 45, 45, 13.2, 75, 80, 17,
        };
        int count = points.Length / 3;
        var xy = new double[count * 2];
        var z = new double[count];
        for (int i = 0; i < count; i++)
        {
            xy[i * 2] = points[i * 3];
            xy[(i * 2) + 1] = points[(i * 3) + 1];
            z[i] = points[(i * 3) + 2];
        }

        TinResult? tin = new TinEngine().Build(
            xy, z, new[] { 12, 13, 13, 14 }, QualitySettings.None, out string? message, useConvexHull: true);
        Assert.True(tin != null, message);

        var road = new PathGrader.PathDefinition(
            xyVertices: new[] { x0, 15.0, 40.0, 20.0, x1, 15.0 },
            zValues: new[] { 10.9, 11.2, endZ },
            vertexCount: 3,
            width: 4.0,
            slopeAngleDeg: 33.0);

        GradeOutcome outcome = PathGrader.Grade(new PathGradeRequest
        {
            Terrain = new IndexedTriMesh(tin!.Vertices, tin.VertexCount, tin.Faces, tin.FaceCount),
            Paths = new[] { road },
        });

        return Assert.IsType<GradingResult>(outcome.Result);
    }
}
