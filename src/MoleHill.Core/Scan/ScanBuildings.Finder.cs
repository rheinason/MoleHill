namespace MoleHill.Core.Scan;

/// <summary>Raised roof regions to one candidate per house: touching houses parted, trees trimmed off, and a score for roof against tree.</summary>
public static partial class ScanBuildings
{
    /// <summary>Below this a region is foliage or ground; at <see cref="CertainRoof"/> it is a roof; between them someone should look.</summary>
    private const double PossibleRoof = 0.12, CertainRoof = 0.71, CertainDrop = 0.35;

    /// <summary>Metres of rise across about a metre, more than a 60 degree pitch gives: the wall between two buildings that touch.</summary>
    private const double WallStep = 1.8;

    /// <summary>Component labels of the roof mask, with houses given labels of their own where they join by a contact
    /// under 2.2 m or, with <see cref="Options.PartAtSteps"/>, where one stands a wall's height over the other.</summary>
    private static int[] PartedLabels(bool[] roof, ScanGrid surface, Options options, out List<int> sizes)
    {
        int columns = surface.Columns, rows = surface.Rows;
        double neck = 1.1 * options.Metre / surface.CellSize;
        int span = Math.Max(1, (int)Math.Round(0.5 * options.Metre / surface.CellSize));
        double wall = WallStep * options.Metre;
        double[] z = surface.Values;
        var solid = new bool[roof.Length];
        Parallel.For(0, rows, row =>
        {
            for (int column = 0; column < columns; column++)
            {
                int node = row * columns + column;
                solid[node] = roof[node] && !(options.PartAtSteps && column >= span && row >= span && column + span < columns && row + span < rows &&
                    (Math.Abs(z[node + span] - z[node - span]) > wall || Math.Abs(z[node + span * columns] - z[node - span * columns]) > wall));
            }
        });
        float[] depth = GridMorphology.SquaredDistance(node => !solid[node], columns, rows, options.CancellationToken);
        int[] whole = GridMorphology.Label(roof, columns, rows, out _, out _);
        var core = new bool[roof.Length];
        for (int node = 0; node < core.Length; node++)
            core[node] = depth[node] > neck * neck;
        int[] cores = GridMorphology.Label(core, columns, rows, out List<int> coreSizes, out _);
        for (int node = 0; node < core.Length; node++)
            core[node] = core[node] && coreSizes[cores[node]] * surface.NodeArea >= options.Metre * options.Metre;
        int[] nearest = ScanRoofMask.NearestTrue(core, columns, rows);
        var numbers = new Dictionary<(int Whole, int Core), int>();
        var labels = new int[roof.Length];
        sizes = new List<int>();
        for (int node = 0; node < labels.Length; node++)
        {
            labels[node] = -1;
            if (!roof[node])
                continue;
            // The nearest core may belong to the house across a gap; a part without a core of its own stays whole.
            int owner = nearest[node] >= 0 && whole[nearest[node]] == whole[node] ? cores[nearest[node]] : -1;
            if (!numbers.TryGetValue((whole[node], owner), out int label))
            {
                numbers.Add((whole[node], owner), label = sizes.Count);
                sizes.Add(0);
            }
            labels[node] = label;
            sizes[label]++;
        }
        return labels;
    }

    /// <summary>A candidate's nodes in a grid of their own with a border of one empty cell.</summary>
    private sealed class NodeWindow
    {
        private readonly ScanGrid _surface;
        private readonly int _left, _bottom;
        public int Columns { get; }
        public int Rows { get; }
        public NodeWindow(IReadOnlyCollection<int> nodes, ScanGrid surface)
        {
            _surface = surface;
            _left = nodes.Min(n => n % surface.Columns) - 1;
            _bottom = nodes.Min(n => n / surface.Columns) - 1;
            Columns = nodes.Max(n => n % surface.Columns) - _left + 2;
            Rows = nodes.Max(n => n / surface.Columns) - _bottom + 2;
        }
        public int Local(int node) => (node / _surface.Columns - _bottom) * Columns + node % _surface.Columns - _left;
        public bool[] Mask(IEnumerable<int> nodes)
        {
            var mask = new bool[Columns * Rows];
            foreach (int node in nodes)
                mask[Local(node)] = true;
            return mask;
        }
    }

    /// <summary>The candidate's nodes less what lies off every one of its roof planes: a tree against the wall goes,
    /// rough tiles, chimneys and an annex with a roof of its own stay.</summary>
    private static HashSet<int> TrimToRoof(Candidate candidate, List<RoofSample> samples, List<PlaneRegion> planes, ScanGrid surface, Options options, double originX, double originY)
    {
        double metre = options.Metre, cell = surface.CellSize;
        PlaneRegion[] large = planes.Where(region => region.Area >= 6 * metre * metre).ToArray();
        var all = candidate.Nodes.ToHashSet();
        if (large.Length == 0)
            return all;
        var window = new NodeWindow(all, surface);
        int columns = window.Columns, rows = window.Rows;
        // A plane counts only within a metre of where it was measured: carried on for ever, it meets every crown of its height.
        float[][] measured = large.Select(region =>
        {
            bool[] seen = window.Mask(region.Samples.Select(i => NodeAt(surface, samples[i].X + originX, samples[i].Y + originY)).Where(all.Contains));
            return GridMorphology.SquaredDistance(at => seen[at], columns, rows, options.CancellationToken);
        }).ToArray();
        double near = Square(metre / cell);
        bool[] inside = window.Mask(all), on = window.Mask(all.Where(node =>
        {
            double x = surface.NodeX(node % surface.Columns) - originX, y = surface.NodeY(node / surface.Columns) - originY, z = surface.Values[node];
            int at = window.Local(node);
            return Enumerable.Range(0, large.Length).Any(i => measured[i][at] <= near && Math.Abs(large[i].Plane.Height(x, y) - z) < 0.25 * metre);
        }));
        // A majority over about a metre, so a branch crossing a plane's height is not roof.
        int reach = Math.Max(1, (int)Math.Round(0.6 * metre / cell));
        var kept = new bool[on.Length];
        foreach (int node in all)
        {
            int at = window.Local(node), x = at % columns, y = at / columns, agree = 0, seen = 0;
            for (int dy = -reach; dy <= reach; dy++)
                for (int dx = -reach; dx <= reach; dx++)
                    if (x + dx >= 0 && y + dy >= 0 && x + dx < columns && y + dy < rows && inside[at + dy * columns + dx])
                    {
                        seen++;
                        agree += on[at + dy * columns + dx] ? 1 : 0;
                    }
            kept[at] = agree * 2 > seen;
        }
        kept = GridMorphology.OpenMaskDisc(kept, columns, rows, 0.4 * metre / cell, options.CancellationToken);
        float[] distance = GridMorphology.SquaredDistance(at => kept[at], columns, rows, options.CancellationToken);
        for (int at = 0; at < kept.Length; at++)
            kept[at] = inside[at] && distance[at] <= Square(0.25 * metre / cell);

        var off = new bool[kept.Length];
        for (int at = 0; at < off.Length; at++)
            off[at] = inside[at] && !kept[at];
        int[] pieces = GridMorphology.Label(off, columns, rows, out List<int> sizes, out _);
        var rim = new bool[sizes.Count];
        for (int at = 0; at < off.Length; at++)
            if (off[at] && (!inside[at - 1] || !inside[at + 1] || !inside[at - columns] || !inside[at + columns]))
                rim[pieces[at]] = true;
        var members = all.Where(node => off[window.Local(node)]).ToLookup(node => pieces[window.Local(node)]);
        for (int piece = 0; piece < sizes.Count; piece++)
        {
            double area = sizes[piece] * surface.NodeArea / (metre * metre);
            if (!rim[piece] || area < 3 || area >= 6 && Roofness(members[piece].ToList(), surface, options, attached: true) >= 0.5)
                foreach (int node in members[piece])
                    kept[window.Local(node)] = true;
        }
        HashSet<int> result = all.Where(node => kept[window.Local(node)]).ToHashSet();
        return result.Count < all.Count * 0.45 ? all : result;
    }

    /// <summary>How surely the nodes are a roof, 0 to 1: roofs are smooth, slope square to themselves and fill their rectangle.
    /// The weights were fitted to labelled roofs and trees in one scan and checked on another.</summary>
    private static double Roofness(List<int> nodes, ScanGrid surface, Options options, bool attached = false)
    {
        double metre = options.Metre, cell = surface.CellSize;
        var window = new NodeWindow(nodes, surface);
        bool[] mask = window.Mask(nodes);
        float[] depth = GridMorphology.SquaredDistance(at => !mask[at], window.Columns, window.Rows, options.CancellationToken);
        List<int> inner = nodes.Where(node => depth[window.Local(node)] > Square(0.7 * metre / cell)).ToList();
        if (inner.Count * surface.NodeArea < 3 * metre * metre)
            inner = nodes.Where(node => depth[window.Local(node)] > Square(0.3 * metre / cell)).ToList();
        int reach = Math.Max(1, (int)Math.Round(0.6 * metre / cell)), smooth = 0, sloping = 0, seen = 0;
        double turnX = 0, turnY = 0;
        foreach (int node in inner)
        {
            int column = node % surface.Columns, row = node / surface.Columns, count = 0;
            if (column < reach || row < reach || column + reach >= surface.Columns || row + reach >= surface.Rows)
                continue;
            double sum = 0, squares = 0, alongX = 0, alongY = 0, spread = 0, centre = surface.Values[node];
            for (int dy = -reach; dy <= reach; dy++)
                for (int dx = -reach; dx <= reach; dx++)
                {
                    double z = surface.Values[node + dy * surface.Columns + dx] - centre;
                    if (!double.IsFinite(z))
                        continue;
                    count++; sum += z; squares += z * z; alongX += dx * z; alongY += dy * z; spread += dx * dx;
                }
            if (count < (2 * reach + 1) * (2 * reach + 1))
                continue;
            seen++;
            double slopeX = alongX / spread, slopeY = alongY / spread;
            double rough = Math.Sqrt(Math.Max(0, squares / count - Square(sum / count) - (slopeX * alongX + slopeY * alongY) / count));
            if (rough < 0.05 * metre)
                smooth++;
            if (Math.Sqrt(slopeX * slopeX + slopeY * slopeY) / cell <= 0.1)
                continue;
            sloping++;
            double turn = 4 * Math.Atan2(slopeY, slopeX);
            turnX += Math.Cos(turn); turnY += Math.Sin(turn);
        }
        if (seen == 0)
            return 0;
        double area = nodes.Count * surface.NodeArea / (metre * metre);
        double square = sloping > seen * 0.2 ? Math.Sqrt(turnX * turnX + turnY * turnY) / sloping : 1;
        double size = Math.Min(Math.Log(area), 5);
        double score = -9.69 + 0.89 * smooth / seen + 3.29 * square + 4.03 * RectangleShare(nodes, surface) + 1.16 * (attached ? Math.Max(size, 4.1) : size);
        return 1 / (1 + Math.Exp(-score));
    }

    /// <summary>A doubtful roof and the piece it lies on are two opinions of one thing. Where their mean is lower than this it is rock,
    /// foliage or raised ground; a fair roof outweighs an unlikely piece, as with a garage in a drive. Read off four scans.</summary>
    private const double PossibleBuilding = 0.3;

    /// <summary>How likely the pieces under the nodes are buildings, by their shape, colour and surroundings; 1 where the
    /// ground was not sorted into pieces, or most of the nodes belong to none.</summary>
    private static double BuildingChance(HashSet<int> nodes, ScanGround.Result ground)
    {
        if (ground.Pieces is not { } pieces || ground.PieceOf is not int[] pieceOf)
            return 1;
        double sum = 0;
        int known = 0;
        foreach (int node in nodes)
            if (pieceOf[node] >= 0)
            {
                sum += pieces[pieceOf[node]].BuildingChance;
                known++;
            }
        return known * 2 < nodes.Count ? 1 : sum / known;
    }

    /// <summary>Share of the outline with a drop of a metre close outside it. A bank or a terrace, however smooth, runs
    /// out into the ground; a house drops on every side but the one dug into the hill.</summary>
    private static double DropShare(HashSet<int> nodes, ScanGrid surface, bool[] domain, Options options)
    {
        int columns = surface.Columns, reach = Math.Max(1, (int)Math.Ceiling(1.2 * options.Metre / surface.CellSize)), rim = 0, drops = 0;
        foreach (int node in nodes)
            foreach ((int dx, int dy) in new[] { (1, 0), (-1, 0), (0, 1), (0, -1) })
            {
                int column = node % columns, row = node / columns;
                if (!Inside(column + dx, row + dy) || nodes.Contains(node + dy * columns + dx))
                    continue;
                rim++;
                for (int step = 1; step <= reach && Inside(column + dx * step, row + dy * step); step++)
                    if (surface.Values[node] - surface.Values[node + (dy * columns + dx) * step] > options.Metre)
                    {
                        drops++;
                        break;
                    }
            }
        return rim == 0 ? 0 : (double)drops / rim;

        bool Inside(int column, int row) => column >= 0 && row >= 0 && column < columns && row < surface.Rows && domain[row * columns + column];
    }

    /// <summary>The nodes' area over that of the smallest rectangle around them.</summary>
    private static double RectangleShare(List<int> nodes, ScanGrid surface)
    {
        List<P2> hull = ConvexHull(nodes.Select(node => new P2(surface.NodeX(node % surface.Columns), surface.NodeY(node / surface.Columns))).ToList());
        double smallest = double.PositiveInfinity;
        for (int i = 0; i < hull.Count; i++)
        {
            P2 a = hull[i], b = hull[(i + 1) % hull.Count];
            double length = Math.Sqrt(Square(b.X - a.X) + Square(b.Y - a.Y));
            if (length <= 0)
                continue;
            double ux = (b.X - a.X) / length, uy = (b.Y - a.Y) / length;
            double[] u = hull.Select(p => (p.X - a.X) * ux + (p.Y - a.Y) * uy).ToArray(), v = hull.Select(p => (p.Y - a.Y) * ux - (p.X - a.X) * uy).ToArray();
            smallest = Math.Min(smallest, (u.Max() - u.Min() + surface.CellSize) * (v.Max() - v.Min() + surface.CellSize));
        }
        return double.IsFinite(smallest) ? Math.Min(1, nodes.Count * surface.NodeArea / smallest) : 0;
    }
}
