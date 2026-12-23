namespace MoleHill.Core.Scan;

/// <summary>
/// Splits what stands on the ground into pieces and measures each: first where the surface falls steeply, then where a
/// flat part (a roof, a deck) has something rough grown onto it. Everything is read from the height grid and its colours
/// at one fixed spacing, so scans of different fineness measure alike.
/// </summary>
internal static partial class ScanPieces
{
    /// <summary>Spacing in metres the pieces are measured at.</summary>
    private const double Spacing = 0.25;

    internal sealed class Piece
    {
        public required int Label { get; init; }
        public required double Area { get; init; }
        /// <summary>Where the piece is, for showing it.</summary>
        public required double X { get; init; }
        public required double Y { get; init; }
        /// <summary>What was measured, in the order of <see cref="FeatureNames"/>.</summary>
        public required double[] Features { get; init; }
        /// <summary>Share of the piece the scan did not really see: beside its end, or one stretched triangle.</summary>
        public required double Unseen { get; init; }
    }

    internal static readonly string[] FeatureNames =
        { "drop", "rise", "height", "over", "wide", "area", "rough", "planar", "fill", "green", "saturation", "contrast" };

    /// <summary>Labels on the coarser grid (-1 for none) and the pieces they stand for, areas and heights in metres.</summary>
    internal sealed record Set(ScanGrid Grid, int[] Labels, IReadOnlyList<Piece> Pieces, int Step);

    internal static Set Measure(ScanGrid surface, double[] ground, bool[] objects, int[]? colours, double metre, CancellationToken token)
    {
        int step = Math.Max(1, (int)Math.Round(Spacing * metre / surface.CellSize));
        int columns = surface.Columns / step, rows = surface.Rows / step, count = columns * rows;
        double cell = surface.CellSize * step / metre;
        double[] z = new double[count], floor = new double[count], green = new double[count], saturation = new double[count], value = new double[count];
        bool[] standing = new bool[count], seen = new bool[count];
        Parallel.For(0, rows, new ParallelOptions { CancellationToken = token }, row =>
        {
            for (int column = 0; column < columns; column++)
                Read(row, column);
        });
        double[] smooth = Mean(z, 1), roof = Mean(z, 2);
        int[] labels = Split();
        token.ThrowIfCancellationRequested();
        labels = PartRough(labels);
        token.ThrowIfCancellationRequested();
        return new Set(new ScanGrid(surface.OriginX + (step - 1) * .5 * surface.CellSize, surface.OriginY + (step - 1) * .5 * surface.CellSize,
            surface.CellSize * step, columns, rows, z), labels, Describe(labels), step);

        void Read(int row, int column)
        {
            double sum = 0, under = 0, r = 0, g = 0, b = 0, sharp = 0;
            int found = 0, known = 0, high = 0, bent = 0;
            for (int j = row * step; j < (row + 1) * step; j++)
                for (int i = column * step; i < (column + 1) * step; i++)
                {
                    int node = j * surface.Columns + i;
                    if (!double.IsFinite(surface.Values[node]))
                        continue;
                    sum += surface.Values[node]; found++;
                    if (double.IsFinite(ground[node])) { under += ground[node]; known++; }
                    if (objects[node]) high++;
                    if (colours != null) { r += colours[node] >> 16 & 255; g += colours[node] >> 8 & 255; b += colours[node] & 255; }
                    if (i > 0 && j > 0 && i < surface.Columns - 1 && j < surface.Rows - 1)
                    {
                        // One large triangle is exactly flat; nothing scanned is.
                        sharp += Math.Abs(4 * surface.Values[node] - surface.Values[node - 1] - surface.Values[node + 1] - surface.Values[node - surface.Columns] - surface.Values[node + surface.Columns]);
                        bent++;
                    }
                }
            int at = row * columns + column;
            z[at] = found > 0 ? sum / found / metre : double.NaN;
            floor[at] = known > 0 ? under / known / metre : double.NaN;
            standing[at] = found > 0 && high * 2 > step * step;
            seen[at] = bent > 0 && sharp / bent > 1e-5 * metre;
            if (colours == null || found == 0)
                return;
            double total = r + g + b + 12 * found, most = Math.Max(r, Math.Max(g, b)), least = Math.Min(r, Math.Min(g, b));
            green[at] = Math.Min((2 * g - r - b) / total, (g - b) / total * 1.6);
            saturation[at] = most > 0 ? (most - least) / most : 0;
            value[at] = most / found / 255;
        }

        // Steep cells part the pieces and then join the piece above them.
        int[] Split()
        {
            var core = new bool[count];
            for (int node = 0; node < count; node++)
                core[node] = standing[node] && !Steep(node);
            core = GridMorphology.OpenMask(core, columns, rows, 1);
            int[] labels = GridMorphology.Label(core, columns, rows, out _, out _);
            return Grow(labels, node => standing[node], 6);
        }

        bool Steep(int node)
        {
            int column = node % columns, row = node / columns;
            double limit = 1.5 * cell;
            return column > 0 && Math.Abs(z[node] - z[node - 1]) > limit || column + 1 < columns && Math.Abs(z[node] - z[node + 1]) > limit ||
                row > 0 && Math.Abs(z[node] - z[node - columns]) > limit || row + 1 < rows && Math.Abs(z[node] - z[node + columns]) > limit;
        }

        int[] Grow(int[] labels, Func<int, bool> allowed, int rounds)
        {
            for (int round = 0; round < rounds; round++)
            {
                var next = (int[])labels.Clone();
                for (int node = 0; node < count; node++)
                {
                    if (labels[node] >= 0 || !allowed(node))
                        continue;
                    double best = double.NegativeInfinity;
                    foreach (int other in Around(node))
                        if (labels[other] >= 0 && z[node] >= z[other] - 1 && z[other] > best)
                            (best, next[node]) = (z[other], labels[other]);
                }
                labels = next;
            }
            return labels;
        }

        IEnumerable<int> Around(int node)
        {
            int column = node % columns, row = node / columns;
            if (column > 0) yield return node - 1;
            if (column + 1 < columns) yield return node + 1;
            if (row > 0) yield return node - columns;
            if (row + 1 < rows) yield return node + columns;
        }

        // A flat part and a rough part, each a fair share of the piece, are two things.
        int[] PartRough(int[] labels)
        {
            bool[] flat = GridMorphology.DilateMask(Flat(), columns, rows, 2);
            var groups = Groups(labels);
            int next = groups.Length;
            var result = (int[])labels.Clone();
            foreach (List<int> nodes in groups)
            {
                double area = nodes.Count * cell * cell;
                if (area < 12)
                    continue;
                List<int> level = Largest(nodes.Where(node => flat[node]).ToHashSet()), rest = Largest(Core(nodes.Where(node => !flat[node]).ToHashSet()));
                double levelArea = level.Count * cell * cell, restArea = rest.Count * cell * cell;
                if (levelArea < 6 || restArea < 4 || levelArea < area * .2 || restArea < area * .2)
                    continue;
                foreach (int node in nodes) result[node] = -1;
                foreach (int node in level) result[node] = nodes.Count > 0 ? labels[nodes[0]] : -1;
                foreach (int node in rest) result[node] = next;
                next++;
                // What is left between them goes to whichever is nearer.
                var open = new Queue<int>(level.Concat(rest));
                while (open.TryDequeue(out int node))
                    foreach (int other in Around(node))
                        if (labels[other] == labels[node] && result[other] < 0) { result[other] = result[node]; open.Enqueue(other); }
            }
            return result;

            HashSet<int> Core(HashSet<int> nodes) => nodes.Where(node => Around(node).Count(nodes.Contains) == 4).SelectMany(node => Around(node).Append(node)).ToHashSet();
        }

        List<int> Largest(HashSet<int> nodes)
        {
            var best = new List<int>();
            while (nodes.Count > 0)
            {
                int seed = nodes.First();
                nodes.Remove(seed);
                var part = new List<int> { seed };
                for (int i = 0; i < part.Count; i++)
                    foreach (int other in Around(part[i]))
                        if (nodes.Remove(other)) part.Add(other);
                if (part.Count > best.Count || part.Count == best.Count && part.Count > 0 && part.Min() < best.Min()) best = part;
            }
            return best;
        }

        // Where a plane explains the surface over about 1.25 m to within 5 cm.
        bool[] Flat()
        {
            var flat = new bool[count];
            Parallel.For(2, Math.Max(2, rows - 2), row =>
            {
                for (int column = 2; column < columns - 2; column++)
                {
                    int node = row * columns + column;
                    if (!standing[node])
                        continue;
                    double n = 0, s = 0, sx = 0, sy = 0, q = 0;
                    for (int j = -2; j <= 2; j++)
                        for (int i = -2; i <= 2; i++)
                        {
                            double h = smooth[node + j * columns + i] - smooth[node];
                            n++; s += h; sx += i * h; sy += j * h; q += h * h;
                        }
                    double a = sx / 50, b = sy / 50, rest = (q - s * s / n - 50 * (a * a + b * b)) / n;
                    flat[node] = rest < .05 * .05 && Math.Sqrt(a * a + b * b) / cell < 1.4;
                }
            });
            return flat;
        }

        List<int>[] Groups(int[] labels)
        {
            var groups = new List<int>[labels.Max() + 1];
            for (int i = 0; i < groups.Length; i++) groups[i] = new List<int>();
            for (int node = 0; node < count; node++)
                if (labels[node] >= 0) groups[labels[node]].Add(node);
            return groups;
        }

        List<Piece> Describe(int[] labels)
        {
            float[] inside = GridMorphology.SquaredDistance(node => labels[node] < 0 || Around(node).Any(other => labels[other] != labels[node]), columns, rows, token);
            var pieces = new Piece?[labels.Max() + 1];
            List<int>[] groups = Groups(labels);
            Parallel.For(0, groups.Length, new ParallelOptions { CancellationToken = token }, label => pieces[label] = One(label, groups[label]));
            return pieces.Where(piece => piece != null).Select(piece => piece!).ToList();

            Piece? One(int label, List<int> nodes)
            {
                double area = nodes.Count * cell * cell;
                if (area < 2)
                    return null;
                var falls = new List<double>();
                int end = 0;
                foreach (int node in nodes)
                {
                    int column = node % columns, row = node / columns;
                    bool atEnd = false;
                    foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
                    {
                        int far = Math.Max(2, (int)Math.Round(1.25 / cell)), x = column + far * dx, y = row + far * dy;
                        if (x < 0 || y < 0 || x >= columns || y >= rows || !double.IsFinite(z[y * columns + x])) { atEnd = true; continue; }
                        int beside = (row + dy) * columns + column + dx, out_ = y * columns + x;
                        if (labels[beside] == label || labels[out_] == label)
                            continue;
                        // The top of the edge, not the cell the raster put halfway down it.
                        int back = (row - 2 * dy) * columns + column - 2 * dx;
                        bool within = row - 2 * dy >= 0 && row - 2 * dy < rows && column - 2 * dx >= 0 && column - 2 * dx < columns && labels[back] == label;
                        falls.Add((within ? Math.Max(z[node], z[back]) : z[node]) - z[out_]);
                    }
                    if (atEnd) end++;
                }
                List<int> inner = nodes.Where(node => inside[node] >= 4).ToList();
                if (inner.Count < 12) inner = nodes;
                double cx = nodes.Average(node => node % columns), cy = nodes.Average(node => node / columns);
                double xx = nodes.Average(node => Square(node % columns - cx)), yy = nodes.Average(node => Square(node / columns - cy)), xy = nodes.Average(node => (node % columns - cx) * (node / columns - cy));
                double turn = .5 * Math.Atan2(2 * xy, xx - yy), cos = Math.Cos(turn), sin = Math.Sin(turn);
                double[] along = nodes.Select(node => (node % columns - cx) * cos + (node / columns - cy) * sin).OrderBy(v => v).ToArray(), across = nodes.Select(node => -(node % columns - cx) * sin + (node / columns - cy) * cos).OrderBy(v => v).ToArray();
                double box = (Quantile(along, .98) - Quantile(along, .02) + 1) * (Quantile(across, .98) - Quantile(across, .02) + 1);
                double Share(Func<double, bool> test) => falls.Count == 0 ? 0 : falls.Count(test) / (double)falls.Count;
                return new Piece
                {
                    Label = label, Area = area, X = surface.OriginX + (cx + .5) * surface.CellSize * step, Y = surface.OriginY + (cy + .5) * surface.CellSize * step,
                    Unseen = Math.Max(end / (double)nodes.Count, nodes.Count(node => !seen[node]) / (double)nodes.Count),
                    Features = new[]
                    {
                        Share(fall => fall > 1), Share(fall => fall < -.4), falls.Count == 0 ? 0 : Middle(falls),
                        Middle(nodes.Where(node => double.IsFinite(floor[node])).Select(node => z[node] - floor[node])),
                        2 * Math.Sqrt(nodes.Max(node => inside[node])) * cell, area, Middle(inner.Select(Bend)), inner.Count(Plane) / (double)inner.Count,
                        Math.Min(1, nodes.Count * .92 / box), Middle(nodes.Select(node => green[node])), Middle(nodes.Select(node => saturation[node])), Deviation(nodes.Select(node => value[node]).ToArray()),
                    },
                };
            }

            // How far the surface leaves its neighbours half a metre away.
            double Bend(int node)
            {
                int column = node % columns, row = node / columns;
                if (column < 2 || row < 2 || column >= columns - 2 || row >= rows - 2) return 0;
                double bend = Math.Abs(4 * smooth[node] - smooth[node - 2] - smooth[node + 2] - smooth[node - 2 * columns] - smooth[node + 2 * columns]);
                return double.IsFinite(bend) ? bend : 0;
            }

            // Whether the slope is the same half a metre to every side.
            bool Plane(int node)
            {
                int column = node % columns, row = node / columns;
                if (column < 4 || row < 4 || column >= columns - 4 || row >= rows - 4) return false;
                (double X, double Y) Slope(int at) => ((roof[at + 1] - roof[at - 1]) / (2 * cell), (roof[at + columns] - roof[at - columns]) / (2 * cell));
                var here = Slope(node);
                return new[] { -2, 2, -2 * columns, 2 * columns }.All(off => { var there = Slope(node + off); return Square(there.X - here.X) + Square(there.Y - here.Y) < .15 * .15; });
            }
        }

        double[] Mean(double[] values, int reach)
        {
            var result = new double[count];
            Parallel.For(0, rows, row =>
            {
                for (int column = 0; column < columns; column++)
                {
                    double sum = 0; int n = 0;
                    for (int j = Math.Max(0, row - reach); j <= Math.Min(rows - 1, row + reach); j++)
                        for (int i = Math.Max(0, column - reach); i <= Math.Min(columns - 1, column + reach); i++)
                            if (double.IsFinite(values[j * columns + i])) { sum += values[j * columns + i]; n++; }
                    result[row * columns + column] = n > 0 ? sum / n : double.NaN;
                }
            });
            return result;
        }
    }

    private static double Square(double v) => v * v;

    private static double Quantile(double[] sorted, double share) => sorted[(int)Math.Clamp(share * (sorted.Length - 1), 0, sorted.Length - 1)];

    private static double Middle(IEnumerable<double> values)
    {
        double[] sorted = values.Where(double.IsFinite).OrderBy(v => v).ToArray();
        return sorted.Length == 0 ? 0 : sorted[sorted.Length / 2];
    }

    private static double Deviation(double[] values)
    {
        double mean = values.Average();
        return Math.Sqrt(values.Average(v => Square(v - mean)));
    }
}
