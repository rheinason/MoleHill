using MoleHill.Core.Engine;
using MoleHill.Core.Processing;
using Xunit;
using Xunit.Abstractions;

namespace MoleHill.Core.Tests;

public class SimplifyAfterRemeshTests
{
    private readonly ITestOutputHelper _output;

    public SimplifyAfterRemeshTests(ITestOutputHelper output) => _output = output;

    /// <summary>
    /// The rotated cases are float-rounded, as Rhino hands a stage its mesh, so the border is not exactly straight.
    /// </summary>
    [Theory]
    [InlineData(0.5, false, 0.0)]
    [InlineData(0.5, false, 17.0)]
    [InlineData(0.5, true, 0.0)]
    [InlineData(0.5, true, 17.0)]
    [InlineData(1.0, false, 0.0)]
    [InlineData(1.0, false, 17.0)]
    [InlineData(1.0, true, 0.0)]
    [InlineData(1.0, true, 17.0)]
    [InlineData(2.0, false, 0.0)]
    [InlineData(2.0, false, 17.0)]
    [InlineData(2.0, true, 0.0)]
    [InlineData(2.0, true, 17.0)]
    public void Simplify_RemeshedHillside_ReducesVerifiedMesh(double edgeLength, bool countMode, double rotationDeg)
    {
        (double[] vertices, int[] faces) = Hillside(edgeLength, rotationDeg);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        SurfaceSimplifier.Result result = SurfaceSimplifier.Simplify(
            vertices, faces, Array.Empty<int>(),
            new SurfaceSimplifier.Options
            {
                Mode = countMode
                    ? SurfaceSimplifier.SimplificationMode.TargetVertexCount
                    : SurfaceSimplifier.SimplificationMode.MaximumDeviation,
                MaximumDeviation = 0.05,
                TargetVertexCount = vertices.Length / 6,
                NumericalTolerance = 0.001
            });
        _output.WriteLine($"{clock.ElapsedMilliseconds} ms rounds {result.Rounds} {result.Termination} {result.InputVertexCount}->{result.OutputVertexCount}: {result.Diagnostic}");

        Assert.True(result.Reduced, result.Diagnostic);
    }

    /// <summary>100 m hillside from a 41 x 41 grid TIN, remeshed as the Rhino card does it.</summary>
    private static (double[] Vertices, int[] Faces) Hillside(double edgeLength, double rotationDeg)
    {
        const int n = 41;
        var vertices = new double[n * n * 3];
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            int i = ((y * n) + x) * 3;
            double px = x * 2.5, py = y * 2.5;
            vertices[i] = px;
            vertices[i + 1] = py;
            vertices[i + 2] = (0.15 * px) + (0.1 * py) + (1.5 * Math.Sin(px / 12.0));
        }

        var faces = new List<int>();
        for (int y = 0; y < n - 1; y++)
        for (int x = 0; x < n - 1; x++)
        {
            int a = (y * n) + x;
            faces.AddRange(new[] { a, a + 1, a + n + 1, a, a + n + 1, a + n });
        }

        IsotropicRemeshPipeline.Outcome outcome = IsotropicRemeshPipeline.Run(new IsotropicRemeshPipeline.Request
        {
            Terrain = new IndexedTriMesh(vertices, n * n, faces.ToArray(), faces.Count / 3),
            EdgeLength = edgeLength,
            CreaseAngleDeg = 10.0,
            Tolerance = 0.001
        });
        Assert.True(outcome.Success, outcome.Remesh?.Warning);
        if (rotationDeg == 0.0)
            return (outcome.Vertices, outcome.Faces);

        (double sin, double cos) = Math.SinCos(rotationDeg * Math.PI / 180.0);
        double[] rotated = outcome.Vertices.ToArray();
        for (int i = 0; i < rotated.Length; i += 3)
        {
            double x = rotated[i], y = rotated[i + 1];
            rotated[i] = (float)((x * cos) - (y * sin));
            rotated[i + 1] = (float)((x * sin) + (y * cos));
            rotated[i + 2] = (float)rotated[i + 2];
        }

        return (rotated, outcome.Faces);
    }
}
