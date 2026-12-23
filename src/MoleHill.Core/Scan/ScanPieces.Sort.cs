namespace MoleHill.Core.Scan;

/// <summary>What a piece standing on the ground was taken for, and how sure that is.</summary>
public enum ScanPieceKind : byte
{
    /// <summary>Not clear enough to say: to be shown, and nothing certain built on it.</summary>
    Unsure,
    Building,
    /// <summary>Raised ground: a terrace, a garden held up by walls.</summary>
    Ground,
    /// <summary>At the end of the scan or one stretched triangle: its shape is not evidence of anything.</summary>
    Unseen,
}

/// <summary>One sorted piece, its area in square metres and its centre in the model.</summary>
public sealed record ScanPieceInfo(ScanPieceKind Kind, double Area, double X, double Y, double BuildingChance, double GroundChance);

internal static partial class ScanPieces
{
    /// <summary>
    /// Weights of two logistic rules over <see cref="FeatureNames"/> as <see cref="Scaled"/> gives them, constant first.
    /// Fitted to some 430 pieces labelled by eye on three scans. A fourth kind of site needs labels, not a changed threshold.
    /// </summary>
    private static readonly double[] BuildingWeights = { -9.439, 2.267, 4.065, 0.5335, 0.4225, -0.3084, 0.09294, -0.5939, 6.424, 1.451, -0.9532, 0.8704, 2.558 };
    private static readonly double[] GroundWeights = { 10.52, 0.6354, -1.828, -0.227, -1.349, -0.705, 0.401, 0.4037, 1.185, -5.544, 0.5857, -8.968, -2.306 };

    internal const double Sure = 0.75, UnseenShare = 0.2;

    /// <summary>Square metres a piece needs to go back into the terrain. The ground beside a smaller one holds its level when it is
    /// filled, while a car or a hedge left in is a bump.</summary>
    internal const double SmallestGround = 25;

    internal static ScanPieceInfo Sort(Piece piece)
    {
        double building = Chance(BuildingWeights, piece.Features), ground = Chance(GroundWeights, piece.Features);
        ScanPieceKind kind = piece.Unseen > UnseenShare ? ScanPieceKind.Unseen
            : building >= Sure && building > ground ? ScanPieceKind.Building
            : ground >= Sure && building < .5 && piece.Area >= SmallestGround ? ScanPieceKind.Ground : ScanPieceKind.Unsure;
        return new ScanPieceInfo(kind, piece.Area, piece.X, piece.Y, building, ground);
    }

    private static double Chance(double[] weights, double[] features)
    {
        double[] scaled = Scaled(features);
        double sum = weights[0];
        for (int i = 0; i < scaled.Length; i++)
            sum += weights[i + 1] * scaled[i];
        return 1 / (1 + Math.Exp(-sum));
    }

    private static double[] Scaled(double[] f) => new[]
    {
        f[0], f[1], Math.Min(f[2], 5), Math.Min(f[3], 8), Math.Log(Math.Max(f[4], .5)), Math.Log(f[5]), Math.Log(f[6] + .01), f[7], f[8], f[9] * 10, f[10], f[11] * 5,
    };

    /// <summary>
    /// Sorts what the cut took off the ground. Returns the objects that stay off it and, node by node, the piece
    /// (an index into <paramref name="infos"/>, -1 for none).
    /// </summary>
    internal static bool[] Objects(ScanGrid surface, double[] ground, bool[] cut, int[] colours, double metre, CancellationToken token,
        out int[] pieceOf, out IReadOnlyList<ScanPieceInfo> infos)
    {
        Set set = Measure(surface, ground, cut, colours, metre, token);
        ScanPieceInfo[] sorted = set.Pieces.Select(Sort).ToArray();
        infos = sorted;
        var index = new Dictionary<int, int>();
        for (int i = 0; i < set.Pieces.Count; i++)
            index[set.Pieces[i].Label] = i;
        // Rims of a piece, too steep to belong to it, go with it.
        int columns = surface.Columns, rows = surface.Rows, coarse = set.Grid.Columns, coarseRows = set.Grid.Rows;
        var near = new int[set.Labels.Length];
        for (int node = 0; node < near.Length; node++)
            near[node] = index.TryGetValue(set.Labels[node], out int at) ? at : -1;
        for (int round = 0; round < 6; round++)
        {
            var next = (int[])near.Clone();
            for (int node = 0; node < near.Length; node++)
            {
                if (near[node] >= 0) continue;
                int column = node % coarse, row = node / coarse;
                if (column > 0 && near[node - 1] >= 0) next[node] = near[node - 1];
                else if (column + 1 < coarse && near[node + 1] >= 0) next[node] = near[node + 1];
                else if (row > 0 && near[node - coarse] >= 0) next[node] = near[node - coarse];
                else if (row + 1 < coarseRows && near[node + coarse] >= 0) next[node] = near[node + coarse];
            }
            near = next;
        }
        var objects = new bool[cut.Length];
        pieceOf = new int[cut.Length];
        for (int node = 0; node < cut.Length; node++)
        {
            int column = Math.Min(node % columns / set.Step, coarse - 1), row = Math.Min(node / columns / set.Step, coarseRows - 1);
            int piece = cut[node] ? near[row * coarse + column] : -1;
            pieceOf[node] = piece;
            objects[node] = cut[node] && (piece < 0 || sorted[piece].Kind != ScanPieceKind.Ground);
        }
        return objects;
    }
}
