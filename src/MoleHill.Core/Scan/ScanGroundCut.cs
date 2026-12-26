namespace MoleHill.Core.Scan;

/// <summary>
/// Parts what stands on the ground from the ground, as one decision over the whole surface: the labelling of least
/// cost (a minimum cut). A cell on the high side of a sharp drop costs to call ground, by the height of the drop;
/// parting two cells the surface runs smoothly between costs by the length of the seam. A roof whose wall the scan
/// missed on one side is still cheaper to part along that side than to call ground above its other walls, while
/// parting a terrace from the hill behind it costs more than its one wall gives.
/// </summary>
internal static class ScanGroundCut
{
    /// <summary>All sizes in metres, scaled by <see cref="Metre"/>.</summary>
    internal sealed record Settings
    {
        public double Metre { get; init; } = 1;
        /// <summary>Rise over run beyond which height counts as a drop and not as sloping ground.</summary>
        public double WallSlope { get; init; } = 1.5;
        /// <summary>A drop counts by its height up to this; a taller wall is no better evidence.</summary>
        public double FullDrop { get; init; } = 2;
        /// <summary>Cost of parting a smooth surface, against the gain of a full drop of the same length.</summary>
        public double SmoothSeam { get; init; } = 1.6;
        /// <summary>The same along a fold where a roof could end. Above one, so that a single wall never pays for a seam:
        /// below it, every garden wall with a dip behind it was sliced off as an object and lost as a wall.</summary>
        public double FoldSeam { get; init; } = 1.05;
        /// <summary>The bend, as change of slope over a metre, that counts as a full fold.</summary>
        public double FullFold { get; init; } = .5;
        /// <summary>Cost per square metre of calling anything an object.</summary>
        public double AreaCost { get; init; } = .01;
        /// <summary>
        /// Cost of calling the foot of a drop an object, as a share of the cost of calling its top ground. Without it,
        /// calling the whole site one object parts nothing and costs next to nothing. Below one, because a roof can
        /// stand over a lower roof.
        /// </summary>
        public double FootShare { get; init; } = .5;
    }

    internal static bool[] Objects(double[] top, int columns, int rows, double cell, Settings settings, CancellationToken token)
    {
        double size = cell / settings.Metre, unit = settings.Metre;
        int reach = Math.Max(1, (int)Math.Round(.75 / size));
        var cut = new GridCut(columns, rows);
        const double Scale = 1000;
        for (int node = 0; node < top.Length; node++)
            if (!double.IsNaN(top[node]))
                cut.Terminal(node, -(int)Math.Ceiling(settings.AreaCost * size * size * Scale));
        for (int row = 0; row < rows; row++)
            Line(row * columns, 1, columns);
        token.ThrowIfCancellationRequested();
        for (int column = 0; column < columns; column++)
            Line(column, columns, rows);
        return cut.Solve(token);

        // One row or column. A wall is a run of steep falls: the whole of it counts once, for its top and against its foot.
        void Line(int first, int step, int count)
        {
            int start = 0, sign = 0;
            for (int i = 0; i < count; i++)
            {
                int node = first + i * step, next = node + step;
                double fall = i + 1 < count ? (top[node] - top[next]) / unit : double.NaN;
                int steep = Math.Abs(fall) > settings.WallSlope * size ? Math.Sign(fall) : 0;
                if (steep != sign)
                {
                    if (sign != 0) Wall(first + start * step, node, sign);
                    (start, sign) = (i, steep);
                }
                double seam = settings.SmoothSeam * size;
                if (i == 0 && !double.IsNaN(top[node]))
                    cut.Terminal(node, -(int)(seam * Scale));
                if (double.IsNaN(fall))
                {
                    // Where the scan ends is no evidence of a wall: an object ending there pays for the seam.
                    if (!double.IsNaN(top[node])) cut.Terminal(node, -(int)(seam * Scale));
                    else if (i + 1 < count && !double.IsNaN(top[next])) cut.Terminal(next, -(int)(seam * Scale));
                    continue;
                }
                (double outA, double outB) = steep > 0 ? (0.0, seam) : steep < 0 ? (seam, 0.0) : Seams(first, i, step, count);
                cut.Edge(node, next, (int)(outA * Scale), (int)(outB * Scale));
            }
        }

        void Wall(int a, int b, int sign)
        {
            (int high, int low) = sign > 0 ? (a, b) : (b, a);
            double gain = Math.Min(1, (top[high] - top[low]) / unit / settings.FullDrop) * size;
            cut.Terminal(high, (int)(gain * Scale));
            cut.Terminal(low, -(int)(settings.FootShare * gain * Scale));
        }

        // Parting the pair i, i + 1 with the object at i, and with the object at i + 1. A fold makes it cheaper: a
        // hollow, where a roof meets ground rising behind it, on both sides; a crest only toward the side falling away.
        (double, double) Seams(int first, int i, int step, int count)
        {
            double smooth = settings.SmoothSeam * size;
            if (i < reach || i + 1 + reach >= count)
                return (smooth, smooth);
            int a = first + i * step, b = a + step;
            double before = (top[a] - top[a - reach * step]) / unit / (reach * size), after = (top[b + reach * step] - top[b]) / unit / (reach * size);
            double bend = (after - before) / ((reach + 1) * size);
            if (!double.IsFinite(bend))
                return (smooth, smooth);
            double folded = smooth + (settings.FoldSeam * size - smooth) * Math.Min(1, Math.Abs(bend) / settings.FullFold);
            return bend >= 0 ? (folded, folded) : (after < -.2 ? folded : smooth, before > .2 ? folded : smooth);
        }
    }

    /// <summary>Minimum cut on a four-neighbour grid (Boykov and Kolmogorov 2004: two search trees, kept between paths).</summary>
    private sealed class GridCut
    {
        private const int Free = -1, Root = -2, Orphan = -3;
        private readonly int _columns, _rows, _count;
        private readonly int[] _terminal, _capacity, _parent, _distance, _stamp;
        private readonly byte[] _tree; // 0 none, 1 object, 2 ground
        private readonly int[] _offset;
        private int _time;

        public GridCut(int columns, int rows)
        {
            (_columns, _rows, _count) = (columns, rows, columns * rows);
            (_terminal, _capacity, _parent) = (new int[_count], new int[_count * 4], new int[_count]);
            (_distance, _stamp, _tree) = (new int[_count], new int[_count], new byte[_count]);
            _offset = new[] { 1, columns, -1, -columns };
        }

        /// <summary>Positive: the cost of calling the cell ground. Negative: of calling it an object.</summary>
        public void Terminal(int node, int cost) => _terminal[node] += cost;

        public void Edge(int a, int b, int objectAtA, int objectAtB)
        {
            int d = b == a + 1 ? 0 : 1;
            _capacity[a * 4 + d] += objectAtA;
            _capacity[b * 4 + d + 2] += objectAtB;
        }

        private int Next(int node, int d) => d switch
        {
            0 => node % _columns + 1 < _columns ? node + 1 : -1,
            2 => node % _columns > 0 ? node - 1 : -1,
            1 => node + _columns < _count ? node + _columns : -1,
            _ => node - _columns,
        };

        public bool[] Solve(CancellationToken token)
        {
            var active = new Queue<int>();
            var orphans = new Queue<int>();
            Array.Fill(_parent, Free);
            for (int node = 0; node < _count; node++)
                if (_terminal[node] != 0)
                {
                    _tree[node] = (byte)(_terminal[node] > 0 ? 1 : 2);
                    _parent[node] = Root;
                    _distance[node] = 1;
                    active.Enqueue(node);
                }
            int rounds = 0;
            while (active.TryPeek(out int node))
            {
                if ((++rounds & 0xFFFF) == 0)
                    token.ThrowIfCancellationRequested();
                if (_tree[node] == 0 || _parent[node] == Free)
                {
                    active.Dequeue();
                    continue;
                }
                int from = -1, by = 0;
                for (int d = 0; d < 4 && from < 0; d++)
                {
                    int next = Next(node, d);
                    if (next < 0 || Residual(node, next, d, _tree[node]) <= 0)
                        continue;
                    if (_tree[next] == 0)
                    {
                        _tree[next] = _tree[node];
                        _parent[next] = (d + 2) & 3;
                        _distance[next] = _distance[node] + 1;
                        _stamp[next] = _stamp[node];
                        active.Enqueue(next);
                    }
                    else if (_tree[next] != _tree[node])
                        (from, by) = _tree[node] == 1 ? (node, d) : (next, (d + 2) & 3);
                }
                if (from < 0)
                {
                    active.Dequeue();
                    continue;
                }
                Augment(from, by, orphans);
                _time++;
                while (orphans.TryDequeue(out int orphan))
                    Adopt(orphan, active, orphans);
            }
            var objects = new bool[_count];
            for (int node = 0; node < _count; node++)
                objects[node] = _tree[node] == 1;
            return objects;
        }

        /// <summary>What can still pass from the tree's root side outward through this link.</summary>
        private int Residual(int node, int next, int d, byte tree) => tree == 1 ? _capacity[node * 4 + d] : _capacity[next * 4 + ((d + 2) & 3)];

        private void Augment(int from, int by, Queue<int> orphans)
        {
            int to = Next(from, by), least = _capacity[from * 4 + by];
            for (int node = from; ; node = Next(node, _parent[node]))
            {
                if (_parent[node] == Root) { least = Math.Min(least, _terminal[node]); break; }
                least = Math.Min(least, _capacity[Next(node, _parent[node]) * 4 + ((_parent[node] + 2) & 3)]);
            }
            for (int node = to; ; node = Next(node, _parent[node]))
            {
                if (_parent[node] == Root) { least = Math.Min(least, -_terminal[node]); break; }
                least = Math.Min(least, _capacity[node * 4 + _parent[node]]);
            }
            _capacity[from * 4 + by] -= least;
            _capacity[to * 4 + ((by + 2) & 3)] += least;
            for (int node = from; ;)
            {
                int link = _parent[node];
                if (link == Root)
                {
                    if ((_terminal[node] -= least) == 0) Drop(node);
                    break;
                }
                int up = Next(node, link);
                _capacity[node * 4 + link] += least;
                if ((_capacity[up * 4 + ((link + 2) & 3)] -= least) == 0) Drop(node);
                node = up;
            }
            for (int node = to; ;)
            {
                int link = _parent[node];
                if (link == Root)
                {
                    if ((_terminal[node] += least) == 0) Drop(node);
                    break;
                }
                int up = Next(node, link);
                _capacity[up * 4 + ((link + 2) & 3)] += least;
                if ((_capacity[node * 4 + link] -= least) == 0) Drop(node);
                node = up;
            }

            void Drop(int node)
            {
                _parent[node] = Orphan;
                orphans.Enqueue(node);
            }
        }

        private void Adopt(int node, Queue<int> active, Queue<int> orphans)
        {
            byte tree = _tree[node];
            int best = -1, bestDistance = int.MaxValue;
            for (int d = 0; d < 4; d++)
            {
                int next = Next(node, d);
                if (next < 0 || _tree[next] != tree || Residual(next, node, (d + 2) & 3, tree) <= 0)
                    continue;
                int distance = DistanceToRoot(next);
                if (distance < bestDistance)
                    (best, bestDistance) = (d, distance);
            }
            if (best >= 0)
            {
                _parent[node] = best;
                _distance[node] = bestDistance + 1;
                _stamp[node] = _time;
                return;
            }
            for (int d = 0; d < 4; d++)
            {
                int next = Next(node, d);
                if (next < 0 || _tree[next] != tree)
                    continue;
                if (Residual(next, node, (d + 2) & 3, tree) > 0)
                    active.Enqueue(next);
                if (_parent[next] >= 0 && _parent[next] == ((d + 2) & 3))
                {
                    _parent[next] = Orphan;
                    orphans.Enqueue(next);
                }
            }
            _tree[node] = 0;
            _parent[node] = Free;
        }

        /// <summary>Steps to a terminal, or int.MaxValue when the chain ends in an orphan.</summary>
        private int DistanceToRoot(int start)
        {
            int steps = 0, node = start, total;
            while (true)
            {
                if (_stamp[node] == _time && _time > 0 && _parent[node] != Orphan && _parent[node] != Free) { total = steps + _distance[node]; break; }
                if (_parent[node] == Root) { total = steps + 1; _stamp[node] = _time; _distance[node] = 1; break; }
                if (_parent[node] < 0) return int.MaxValue;
                node = Next(node, _parent[node]);
                steps++;
            }
            for (int back = start, left = total; _stamp[back] != _time; back = Next(back, _parent[back]))
            {
                _stamp[back] = _time;
                _distance[back] = left--;
            }
            return total;
        }
    }
}
