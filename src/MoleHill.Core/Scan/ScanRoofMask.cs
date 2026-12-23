namespace MoleHill.Core.Scan;

/// <summary>
/// Which cells of a rasterised scan are roof: raised, locally planar and not foliage. Green paint and turf pass
/// when they are high and truly planar, a slope whose eave meets the uphill ground is grown from the roof it
/// matches, and small sheds are found by dropping off most of the way round. Lengths are given in metres and
/// scaled by the model's metre; the noise filters alone follow the raster cell.
/// </summary>
internal static class ScanRoofMask
{
    private const float PlanarCell = 0.975f;

    public static bool[] Find(ScanGrid surface, ScanGrid ground, bool[] domain, int[]? colours, double metre, CancellationToken token)
    {
        int columns = surface.Columns, rows = surface.Rows, count = surface.NodeCount;
        double cell = surface.CellSize / metre;
        double[] top = Filled(surface.Values, columns, rows), under = Filled(ground.Values, columns, rows);
        double[] floor = GridMorphology.Open(Zip(under, top, Math.Min), columns, rows, Half(3.2));
        token.ThrowIfCancellationRequested();

        // Slope and how well the normals around a cell agree: 1 is a plane.
        float[] smooth = Gaussian(Array.ConvertAll(top, z => (float)(z / metre)), 2);
        float[] nx = new float[count], ny = new float[count], nz = new float[count], slope = new float[count];
        Parallel.For(0, rows, row =>
        {
            for (int column = 0; column < columns; column++)
            {
                int node = row * columns + column, left = column > 0 ? 1 : 0, right = column + 1 < columns ? 1 : 0;
                int down = row > 0 ? columns : 0, up = row + 1 < rows ? columns : 0;
                float x = (float)((smooth[node + right] - smooth[node - left]) / (Math.Max(1, left + right) * cell));
                float y = (float)((smooth[node + up] - smooth[node - down]) / (Math.Max(1, (up + down) / columns) * cell));
                float length = MathF.Sqrt(x * x + y * y + 1);
                slope[node] = MathF.Sqrt(x * x + y * y);
                (nx[node], ny[node], nz[node]) = (-x / length, -y / length, 1 / length);
            }
        });
        nx = Box(nx, 0.9); ny = Box(ny, 0.9); nz = Box(nz, 0.9);
        var planar = new float[count];
        for (int node = 0; node < count; node++)
            planar[node] = MathF.Sqrt(nx[node] * nx[node] + ny[node] * ny[node] + nz[node] * nz[node]);
        float[] planarShare = Box(Array.ConvertAll(planar, p => p > PlanarCell ? 1f : 0f), 1.6);
        token.ThrowIfCancellationRequested();

        (float[] foliage, float[][] hue) = Colour();
        float[] foliageAround = Box(foliage, 1);
        double Above(int node) => (top[node] - floor[node]) / metre;
        double OverGround(int node) => (top[node] - under[node]) / metre;
        bool Raised(int node) => OverGround(node) > 1.6 || Above(node) > 1.9;
        bool High(int node) => Above(node) > 2.4 && OverGround(node) > 2;

        bool[] roof = Mask(node =>
        {
            if (slope[node] >= 2.2)
                return false;
            bool painted = High(node) && planarShare[node] > 0.5;
            return Raised(node) && planar[node] > 0.93 && (foliageAround[node] < 0.55 || painted) || painted && planar[node] > 0.8;
        });
        roof = Close(Open(roof, 1.2), 1.4);
        DropSmall(roof, 8);
        // Holes in a roof are its own while they are raised; a courtyard is not.
        int[] gaps = GridMorphology.Label(Mask(node => !roof[node]), columns, rows, out _, out List<bool> outside);
        for (int node = 0; node < count; node++)
            roof[node] |= gaps[node] >= 0 && !outside[gaps[node]] && Raised(node);
        GrowDownhillEaves();
        roof = Close(roof, 1.4);
        bool[] greenRoof = DropTrees();
        token.ThrowIfCancellationRequested();

        // Too wide for the car-width floor and too small for the ground filter.
        double[] wideFloor = GridMorphology.Open(top, columns, rows, Half(9));
        double Standing(int node) => (top[node] - wideFloor[node]) / metre;
        AddSheds();

        // Averaging pulled the roof in from its own edge: back out to the eave, at the height of the nearest roof cell.
        int[] nearest = Nearest(roof);
        bool[] reach = Dilate(roof, 1.6);
        bool[] eaves = Mask(node => roof[node] || reach[node] && nearest[node] >= 0 &&
            Math.Abs(top[node] - top[nearest[node]]) < 0.45 * metre && (Above(node) > 1.2 || Standing(node) > 1) &&
            (foliage[node] < 0.6 || High(node) && greenRoof[node]));
        roof = Open(eaves, 0.5);
        for (int node = 0; node < count; node++)
            roof[node] &= domain[node] && double.IsFinite(surface.Values[node]);
        return roof;

        // ---- parts ----

        (float[] Foliage, float[][] Hue) Colour()
        {
            var plain = new float[count];
            if (colours == null)
                return (plain, Array.Empty<float[]>());
            float[][] rgb = new[] { 16, 8, 0 }.Select(shift => Gaussian(Array.ConvertAll(colours, c => c < 0 ? 255f : (float)(c >> shift & 255)), 1.5)).ToArray();
            for (int node = 0; node < count; node++)
            {
                float r = rgb[0][node], g = rgb[1][node], b = rgb[2][node], sum = r + g + b + 12;
                // Teal paint is not grass: foliage is short of blue as well as rich in green.
                double green = Math.Min((2 * g - r - b) / sum, (g - b) / sum * 1.6);
                plain[node] = (float)(1 / (1 + Math.Exp(-(green - 0.055) / 0.018)));
                (rgb[0][node], rgb[1][node], rgb[2][node]) = (r / sum, g / sum, b / sum);
            }
            return (plain, rgb);
        }

        void GrowDownhillEaves()
        {
            if (hue.Length == 0)
                return;
            foreach (List<int> piece in Pieces(Open(Mask(node => !roof[node] && planar[node] > 0.95 && slope[node] is > 0.2f and < 1.6f), 1), 12))
            {
                var member = new HashSet<int>(piece);
                int[] touch = Around(piece, 2).Where(node => roof[node]).ToArray();
                if (touch.Length * cell * cell < 2)
                    continue;
                float[] reference = hue.Select(channel => Median(touch.Select(node => channel[node]))).ToArray();
                // Grey on grey proves nothing, however dark, and neither does leaf on leaf.
                float sum = reference.Sum();
                if (reference.Max(value => Math.Abs(value / sum - 1f / 3)) < 0.04f || Median(touch.Select(node => foliage[node])) > 0.4f)
                    continue;
                bool[] same = new bool[count];
                foreach (int node in piece)
                    same[node] = Enumerable.Range(0, 3).All(i => Math.Abs(hue[i][node] - reference[i]) < 0.045f);
                same = OpenWithin(same, piece, 1);
                // One slope of a house, not the hillside it stands on.
                if (piece.Count(node => same[node]) * cell * cell is < 12 or > 400)
                    continue;
                foreach (int node in piece)
                    roof[node] |= same[node];
            }
        }

        // Green and raised is a roof only when nearly all of it is planar; otherwise it is a tree.
        bool[] DropTrees()
        {
            var kept = new bool[count];
            foreach (List<int> piece in Pieces(Open(roof, 1.4), 0))
            {
                if (piece.Average(node => foliage[node]) <= 0.4)
                    continue;
                if (piece.Count(node => planar[node] > PlanarCell) < piece.Count * 0.6)
                    foreach (int node in Around(piece, 1.6))
                        roof[node] = false;
                else
                    foreach (int node in Around(piece, 3))
                        kept[node] = true;
            }
            return kept;
        }

        void AddSheds()
        {
            bool[] low = Open(Mask(node => Standing(node) > 1.2 && !roof[node] && planar[node] > 0.93 && slope[node] < 1.5 && foliageAround[node] < 0.6), 1.3);
            foreach (List<int> piece in Pieces(low, 5))
            {
                if (piece.Count * cell * cell >= 60)
                    continue;
                var inside = new HashSet<int>(piece);
                HashSet<int> near = Around(piece, 1.4);
                int[] ring = Around(piece, 2.2).Where(node => !near.Contains(node)).ToArray();
                int[] rim = piece.Where(node => node % columns == 0 || node % columns == columns - 1 || node < columns || node >= count - columns ||
                    !inside.Contains(node - 1) || !inside.Contains(node + 1) || !inside.Contains(node - columns) || !inside.Contains(node + columns)).ToArray();
                if (ring.Length == 0)
                    continue;
                int drops = rim.Count(node =>
                {
                    int across = ring.MinBy(other => Squared(other % columns - node % columns) + Squared(other / columns - node / columns));
                    return top[node] - top[across] > 0.9 * metre;
                });
                if (drops > rim.Length * 0.33)
                    foreach (int node in piece)
                        roof[node] = true;
            }
        }

        // Windows are odd and never wider than asked: on a coarse raster the next size up is a third again as wide.
        int Half(double width) => Math.Max(1, (int)Math.Round(width / cell) / 2);
        static double Squared(double value) => value * value;
        static float Median(IEnumerable<float> values)
        {
            float[] sorted = values.Order().ToArray();
            return sorted[sorted.Length / 2];
        }

        bool[] Mask(Func<int, bool> test)
        {
            var mask = new bool[count];
            Parallel.For(0, rows, row =>
            {
                for (int node = row * columns; node < (row + 1) * columns; node++)
                    mask[node] = test(node);
            });
            return mask;
        }

        // Discs are given by diameter, as everything in this class.
        bool[] Open(bool[] mask, double width) => GridMorphology.OpenMaskDisc(mask, columns, rows, Half(width), token);
        bool[] Dilate(bool[] mask, double width)
        {
            float[] distance = GridMorphology.SquaredDistance(node => mask[node], columns, rows, token);
            double limit = Squared(Half(width));
            return Mask(node => distance[node] <= limit);
        }
        bool[] Close(bool[] mask, double width)
        {
            bool[] grown = Dilate(mask, width);
            float[] gap = GridMorphology.SquaredDistance(node => !grown[node], columns, rows, token);
            double limit = Squared(Half(width));
            return Mask(node => mask[node] || gap[node] > limit);
        }

        bool[] OpenWithin(bool[] mask, List<int> piece, double width)
        {
            // The piece's own window, so a hundred slopes do not each sweep the whole scan.
            int margin = Half(width) + 1;
            int x0 = Math.Max(0, piece.Min(n => n % columns) - margin), x1 = Math.Min(columns - 1, piece.Max(n => n % columns) + margin);
            int y0 = Math.Max(0, piece.Min(n => n / columns) - margin), y1 = Math.Min(rows - 1, piece.Max(n => n / columns) + margin);
            int width2 = x1 - x0 + 1, height = y1 - y0 + 1;
            var window = new bool[width2 * height];
            foreach (int node in piece)
                window[(node / columns - y0) * width2 + node % columns - x0] = mask[node];
            window = GridMorphology.OpenMaskDisc(window, width2, height, Half(width), token);
            foreach (int node in piece)
                mask[node] = window[(node / columns - y0) * width2 + node % columns - x0];
            return mask;
        }

        void DropSmall(bool[] mask, double area)
        {
            int[] labels = GridMorphology.Label(mask, columns, rows, out List<int> sizes, out _);
            for (int node = 0; node < count; node++)
                if (labels[node] >= 0 && sizes[labels[node]] * cell * cell < area)
                    mask[node] = false;
        }

        IEnumerable<List<int>> Pieces(bool[] mask, double area)
        {
            int[] labels = GridMorphology.Label(mask, columns, rows, out List<int> sizes, out _);
            var pieces = new List<int>?[sizes.Count];
            for (int node = 0; node < count; node++)
                if (labels[node] >= 0 && sizes[labels[node]] * cell * cell >= area)
                    (pieces[labels[node]] ??= new List<int>(sizes[labels[node]])).Add(node);
            return pieces.Where(piece => piece != null).Select(piece => piece!);
        }

        HashSet<int> Around(List<int> piece, double width)
        {
            int reachCells = Half(width);
            var inside = new HashSet<int>(piece);
            var result = new HashSet<int>(piece);
            foreach (int node in piece)
            {
                int column = node % columns, row = node / columns;
                if (column > 0 && column + 1 < columns && row > 0 && row + 1 < rows && inside.Contains(node - 1) && inside.Contains(node + 1) &&
                    inside.Contains(node - columns) && inside.Contains(node + columns))
                    continue;
                for (int dy = -reachCells; dy <= reachCells; dy++)
                    for (int dx = -reachCells; dx <= reachCells; dx++)
                        if (dx * dx + dy * dy <= reachCells * reachCells && column + dx >= 0 && column + dx < columns && row + dy >= 0 && row + dy < rows)
                            result.Add(node + dy * columns + dx);
            }
            return result;
        }

        int[] Nearest(bool[] mask) => NearestTrue(mask, columns, rows);

        float[] Gaussian(float[] values, double sigma)
        {
            int radius = (int)Math.Ceiling(sigma * 3);
            float[] kernel = Enumerable.Range(-radius, 2 * radius + 1).Select(i => (float)Math.Exp(-i * i / (2 * sigma * sigma))).ToArray();
            return Convolve(values, kernel);
        }

        float[] Box(float[] values, double width) => Convolve(values, Enumerable.Repeat(1f, 2 * Half(width) + 1).ToArray());

        float[] Convolve(float[] values, float[] kernel)
        {
            int radius = kernel.Length / 2;
            float scale = 1 / kernel.Sum();
            float[] across = new float[count], result = new float[count];
            Parallel.For(0, rows, row =>
            {
                for (int column = 0; column < columns; column++)
                {
                    float sum = 0;
                    for (int k = -radius; k <= radius; k++)
                        sum += kernel[k + radius] * values[row * columns + Math.Clamp(column + k, 0, columns - 1)];
                    across[row * columns + column] = sum * scale;
                }
            });
            Parallel.For(0, rows, row =>
            {
                for (int k = -radius; k <= radius; k++)
                {
                    int source = Math.Clamp(row + k, 0, rows - 1) * columns;
                    float weight = kernel[k + radius] * scale;
                    for (int column = 0; column < columns; column++)
                        result[row * columns + column] += weight * across[source + column];
                }
            });
            return result;
        }
    }

    private static double[] Zip(double[] a, double[] b, Func<double, double, double> pick)
    {
        var result = new double[a.Length];
        for (int i = 0; i < a.Length; i++)
            result[i] = pick(a[i], b[i]);
        return result;
    }

    /// <summary>Gaps take the nearest measured height, so no filter sees an edge that is only missing scan.</summary>
    private static double[] Filled(double[] values, int columns, int rows)
    {
        int[] nearest = NearestTrue(Array.ConvertAll(values, double.IsFinite), columns, rows);
        var result = new double[values.Length];
        for (int node = 0; node < values.Length; node++)
            result[node] = nearest[node] >= 0 ? values[nearest[node]] : 0;
        return result;
    }

    /// <summary>The nearest true cell to every cell, by passing candidates between neighbours; -1 when there is none.</summary>
    public static int[] NearestTrue(bool[] mask, int columns, int rows)
    {
        var nearest = new int[mask.Length];
        for (int node = 0; node < mask.Length; node++)
            nearest[node] = mask[node] ? node : -1;
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                Offer(column, row, -1, 0); Offer(column, row, 0, -1); Offer(column, row, -1, -1); Offer(column, row, 1, -1);
            }
            for (int column = columns - 1; column >= 0; column--)
                Offer(column, row, 1, 0);
        }
        for (int row = rows - 1; row >= 0; row--)
        {
            for (int column = columns - 1; column >= 0; column--)
            {
                Offer(column, row, 1, 0); Offer(column, row, 0, 1); Offer(column, row, 1, 1); Offer(column, row, -1, 1);
            }
            for (int column = 0; column < columns; column++)
                Offer(column, row, -1, 0);
        }
        return nearest;

        void Offer(int column, int row, int dx, int dy)
        {
            int x = column + dx, y = row + dy, node = row * columns + column;
            if (x < 0 || y < 0 || x >= columns || y >= rows || nearest[y * columns + x] is not (>= 0 and int offered))
                return;
            if (nearest[node] < 0 || Distance(offered) < Distance(nearest[node]))
                nearest[node] = offered;

            long Distance(int other)
            {
                long ox = other % columns - column, oy = other / columns - row;
                return ox * ox + oy * oy;
            }
        }
    }
}
