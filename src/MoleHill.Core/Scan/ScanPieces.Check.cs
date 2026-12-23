using MoleHill.Core.Geometry;
using MoleHill.Core.Processing;

namespace MoleHill.Core.Scan;

internal static partial class ScanPieces
{
    /// <summary>
    /// Outlines (closed, XYZ on the scan, first point not repeated) of the pieces that were left out of the terrain
    /// though they are more likely raised ground than not: a planted garden behind a wall, a wood on a bank. What was
    /// built as a building asks its own question and is left out, and so is anything too small to be given back.
    /// </summary>
    internal static IReadOnlyList<double[]> GroundToCheck(ScanGround.Result ground, ScanBuildings.Result? buildings, double metre, CancellationToken token)
    {
        if (ground.Pieces is not { } pieces || ground.PieceOf is not int[] pieceOf)
            return Array.Empty<double[]>();
        var nodes = new Dictionary<int, List<int>>();
        for (int piece = 0; piece < pieces.Count; piece++)
            if (pieces[piece] is { Kind: ScanPieceKind.Unsure, GroundChance: > 0.5, Area: >= SmallestGround })
                nodes[piece] = new List<int>();
        for (int node = 0; node < pieceOf.Length; node++)
            if (nodes.TryGetValue(pieceOf[node], out List<int>? own))
                own.Add(node);
        double[][] footprints = buildings?.Buildings.SelectMany(building => building.Footprints).Select(loop => loop.Where((_, i) => i % 3 < 2).ToArray()).ToArray()
            ?? Array.Empty<double[]>();
        ScanGrid grid = ground.Surface;
        var outlines = new List<double[]>();
        foreach (List<int> own in nodes.OrderBy(pair => pair.Key).Select(pair => pair.Value).Where(list => list.Count > 0))
        {
            token.ThrowIfCancellationRequested();
            int built = own.Count(node => footprints.Any(loop => Geometry2D.PointInPolygon(grid.NodeX(node % grid.Columns), grid.NodeY(node / grid.Columns), loop, loop.Length / 2)));
            if (built * 2 < own.Count)
                outlines.Add(TerrainCurveRecovery.SimplifyClosed(Outline(own, grid), 0.5 * metre, double.PositiveInfinity));
        }
        return outlines;
    }

    /// <summary>The longest loop round the nodes' cells, each point at the height of the cell it was walked along.</summary>
    private static double[] Outline(List<int> nodes, ScanGrid grid)
    {
        var inside = nodes.ToHashSet();
        int wide = grid.Columns + 1;
        // Counter-clockwise round every cell, by the corner it starts at: 0 right, 1 up, 2 left, 3 down.
        var starts = new Dictionary<int, List<(int Way, int Node)>>();
        foreach (int node in nodes)
        {
            int column = node % grid.Columns, row = node / grid.Columns, corner = row * wide + column;
            if (!(row > 0 && inside.Contains(node - grid.Columns))) Add(corner, 0, node);
            if (!(column + 1 < grid.Columns && inside.Contains(node + 1))) Add(corner + 1, 1, node);
            if (!inside.Contains(node + grid.Columns)) Add(corner + wide + 1, 2, node);
            if (!(column > 0 && inside.Contains(node - 1))) Add(corner + wide, 3, node);
        }
        var longest = new List<(int Corner, int Node)>();
        while (starts.Count > 0)
        {
            int first = starts.Keys.First(), at = first, way = -1;
            var loop = new List<(int Corner, int Node)>();
            do
            {
                List<(int Way, int Node)> choices = starts[at];
                // Where two cells touch by a corner only, turning left stays on the same cell.
                int pick = way < 0 ? 0 : Math.Max(0, choices.FindIndex(choice => choice.Way == (way + 1) % 4));
                (way, int node) = choices[pick];
                choices.RemoveAt(pick);
                if (choices.Count == 0)
                    starts.Remove(at);
                loop.Add((at, node));
                at += way switch { 0 => 1, 1 => wide, 2 => -1, _ => -wide };
            }
            while (at != first);
            if (loop.Count > longest.Count)
                longest = loop;
        }
        var xyz = new double[longest.Count * 3];
        for (int i = 0; i < longest.Count; i++)
        {
            xyz[i * 3] = grid.OriginX + (longest[i].Corner % wide - 0.5) * grid.CellSize;
            xyz[i * 3 + 1] = grid.OriginY + (longest[i].Corner / wide - 0.5) * grid.CellSize;
            xyz[i * 3 + 2] = grid.Values[longest[i].Node];
        }
        return xyz;

        void Add(int corner, int way, int node)
        {
            if (!starts.TryGetValue(corner, out List<(int Way, int Node)>? list))
                starts.Add(corner, list = new List<(int Way, int Node)>());
            list.Add((way, node));
        }
    }
}
