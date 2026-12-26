using MoleHill.Core.Engine;
using MoleHill.Core.Scan;

namespace MoleHill.ScanTruth;

public enum TruthClass : byte { Unknown, Ground, Building, Vegetation, Other }

/// <summary>A quarter metre of a true retaining wall: where it stands, which way it faces (downhill) and its height there.</summary>
public readonly record struct TruthWall(double X, double Y, double Facing, double Height);

/// <summary>A surface as a scan would show it, with what every cell really is and the ground really under it.</summary>
public sealed record TruthSite(string Family, int Seed, ScanGrid Surface, int[] Colours, TruthClass[] Classes, double[]? Ground, IReadOnlyList<TruthWall> Walls)
{
    public IndexedTriMesh Mesh()
    {
        int columns = Surface.Columns, rows = Surface.Rows;
        var xyz = new double[Surface.NodeCount * 3];
        var faces = new List<int>();
        for (int node = 0; node < Surface.NodeCount; node++)
        {
            xyz[node * 3] = Surface.NodeX(node % columns);
            xyz[node * 3 + 1] = Surface.NodeY(node / columns);
            xyz[node * 3 + 2] = double.IsFinite(Surface.Values[node]) ? Surface.Values[node] : 0;
        }
        for (int row = 0; row + 1 < rows; row++)
            for (int column = 0; column + 1 < columns; column++)
            {
                int a = row * columns + column, b = a + 1, c = a + columns, d = c + 1;
                if (new[] { a, b, c, d }.All(node => double.IsFinite(Surface.Values[node])))
                    faces.AddRange(new[] { a, b, d, a, d, c });
            }
        return IndexedTriMesh.FromArrays(xyz, faces.ToArray());
    }
}
