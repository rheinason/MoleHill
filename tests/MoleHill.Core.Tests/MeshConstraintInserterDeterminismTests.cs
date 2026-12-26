using MoleHill.Core.Engine;
using MoleHill.Core.Grading;
using Xunit;

namespace MoleHill.Core.Tests;

/// <summary>
/// Crossed faces are re-triangulated in parallel and written out one by one. Repeated insertions must be
/// bit-identical, also when the crossed faces fill more than one of the batches they are taken in.
/// </summary>
public class MeshConstraintInserterDeterminismTests
{
    [Theory]
    [InlineData(12, 1)]    // a handful of faces: no workers
    [InlineData(90, 6)]    // one batch
    [InlineData(260, 16)]  // more than one batch
    public void TryInsert_ManyCrossedFaces_IsBitIdenticalAcrossRuns(int side, int lines)
    {
        double[] vertices = new double[(side + 1) * (side + 1) * 3];
        for (int j = 0, v = 0; j <= side; j++)
        for (int i = 0; i <= side; i++, v++)
        {
            vertices[v * 3] = i;
            vertices[(v * 3) + 1] = j;
            vertices[(v * 3) + 2] = Math.Sin(i * 0.31) + Math.Cos(j * 0.27);
        }

        IndexedTriMesh terrain = IndexedTriMesh.FromArrays(vertices, TestMeshes.GridFaces(side + 1, side + 1));
        var constraints = new List<ConstraintPolyline>();
        for (int line = 0; line < lines; line++)
        {
            double y = (line + 0.37) * side / lines;
            constraints.Add(new ConstraintPolyline([0.4, y, 0, side * 0.5, y + 0.21, 0, side - 0.6, y - 0.13, 0], 3, IsClosed: false));
        }

        Assert.True(MeshConstraintTopologyInserter.TryInsert(terrain, constraints, 1e-3, out IndexedTriMesh expected, out string? error), error);
        Assert.True(expected.FaceCount > terrain.FaceCount);

        for (int run = 0; run < 4; run++)
        {
            Assert.True(MeshConstraintTopologyInserter.TryInsert(terrain, constraints, 1e-3, out IndexedTriMesh actual, out _));
            Assert.Equal(expected.Vertices, actual.Vertices);
            Assert.Equal(expected.Faces, actual.Faces);
        }
    }
}
