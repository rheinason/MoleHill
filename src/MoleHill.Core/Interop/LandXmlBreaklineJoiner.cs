namespace MoleHill.Core.Interop;

/// <summary>
/// Joins a surface's declared breaklines into the fewest continuous lines. Civil 3D writes a corridor's feature
/// lines more than once (the same line in two breakline sets, a line that shares a stretch with another and then
/// splits off) and sometimes in pieces. The segments are pooled, so a stretch written twice exists once; then
/// lines are walked through vertices, carrying straight on where a line branches; finally an end that heads
/// straight into another end across a small gap is joined to it. Two lines that only end side by side
/// (the two edges of a slit) are never joined: each end has to point at the other.
/// </summary>
public static class LandXmlBreaklineJoiner
{
    /// <summary>Cosine of the widest turn still read as carrying straight on through a branch or across a gap.</summary>
    private static readonly double StraightOnCosine = Math.Cos(30 * Math.PI / 180);

    /// <param name="lines">Breaklines in one coordinate system (all from one surface).</param>
    /// <param name="mergeTolerance">The grid vertices are snapped to before they are compared: two vertices in one
    /// cell of this size in X, Y and Z are one vertex. Exported coordinates of one point agree far more closely.</param>
    /// <param name="gapTolerance">The largest gap, in plan and in height, that an end-to-end join may close.</param>
    public static LandXmlBreaklineJoinResult Join(
        IReadOnlyList<TinSurfaceSourceLine> lines,
        double mergeTolerance,
        double gapTolerance)
    {
        ArgumentNullException.ThrowIfNull(lines);
        if (!(mergeTolerance > 0) || !double.IsFinite(mergeTolerance))
            throw new ArgumentOutOfRangeException(nameof(mergeTolerance));
        if (!(gapTolerance >= 0) || !double.IsFinite(gapTolerance))
            throw new ArgumentOutOfRangeException(nameof(gapTolerance));

        var graph = new Graph(mergeTolerance);
        int inputSegments = 0;
        for (int line = 0; line < lines.Count; line++)
        {
            IReadOnlyList<TinSurfaceVertex> vertices = lines[line].Vertices;
            int previous = -1;
            for (int i = 0; i < vertices.Count; i++)
            {
                int node = graph.Node(vertices[i]);
                if (previous >= 0 && previous != node)
                {
                    inputSegments++;
                    graph.AddSegment(previous, node, line);
                }
                previous = node;
            }
        }

        List<List<int>> chains = graph.WalkChains();
        int gapJoins = JoinAcrossGaps(graph, chains, gapTolerance);

        var output = new List<TinSurfaceSourceLine>(chains.Count);
        foreach (List<int> chain in chains)
        {
            if (chain.Count < 2)
                continue;
            var vertices = new List<TinSurfaceVertex>(chain.Count);
            foreach (int node in chain)
                vertices.Add(graph.Positions[node]);
            TinSurfaceSourceLine source = lines[graph.DominantSource(chain)];
            output.Add(new TinSurfaceSourceLine(source.Name, source.Description, source.Kind, source.HasElevation, vertices));
        }

        return new LandXmlBreaklineJoinResult(output, lines.Count, inputSegments, graph.SegmentCount, gapJoins);
    }

    /// <summary>
    /// Closes gaps between chain ends that head straight at each other, smallest gap first. A closed chain has no
    /// ends; a chain may be joined at both of its ends, and may close on itself.
    /// </summary>
    private static int JoinAcrossGaps(Graph graph, List<List<int>> chains, double gapTolerance)
    {
        if (gapTolerance <= 0)
            return 0;

        // Chain ends hashed into plan cells one gap wide: an end can only join an end in its own or a neighbouring cell.
        var cells = new Dictionary<(long, long), List<(int Chain, bool AtEnd)>>();
        (long, long) Cell(TinSurfaceVertex v) => ((long)Math.Floor(v.X / gapTolerance), (long)Math.Floor(v.Y / gapTolerance));
        for (int c = 0; c < chains.Count; c++)
        {
            if (IsClosed(chains[c]))
                continue;
            foreach (bool atEnd in Ends)
            {
                var cell = Cell(graph.Positions[atEnd ? chains[c][^1] : chains[c][0]]);
                (cells.TryGetValue(cell, out var list) ? list : cells[cell] = new List<(int, bool)>(2)).Add((c, atEnd));
            }
        }

        var candidates = new List<(double Gap, int A, bool AtEndA, int B, bool AtEndB)>();
        foreach (var ((cx, cy), ends) in cells)
            foreach ((int a, bool endA) in ends)
                for (long dx = -1; dx <= 1; dx++)
                    for (long dy = -1; dy <= 1; dy++)
                    {
                        if (!cells.TryGetValue((cx + dx, cy + dy), out var others))
                            continue;
                        foreach ((int b, bool endB) in others)
                        {
                            // Each unordered pair once; a chain may join its own other end (closing it).
                            if (b < a || (b == a && (endA == endB || endA || chains[a].Count < 3)))
                                continue;
                            if (TryGap(graph, chains[a], endA, chains[b], endB, gapTolerance, out double gap))
                                candidates.Add((gap, a, endA, b, endB));
                        }
                    }
        candidates.Sort((x, y) => x.Gap.CompareTo(y.Gap));

        // Chains are merged into one another as joins are made; owner[] follows a chain to where it now lives.
        var owner = Enumerable.Range(0, chains.Count).ToArray();
        int Find(int chain) { while (owner[chain] != chain) chain = owner[chain] = owner[owner[chain]]; return chain; }
        // A chain end can take one join. Ends are named by their node, which stays at that end when chains merge.
        var usedEnds = new HashSet<(int Chain, bool End)>();
        var endNodes = new Dictionary<(int Chain, bool End), int>();
        for (int c = 0; c < chains.Count; c++)
        {
            endNodes[(c, false)] = chains[c][0];
            endNodes[(c, true)] = chains[c][^1];
        }

        int joins = 0;
        foreach (var (_, a, endA, b, endB) in candidates)
        {
            if (!usedEnds.Add((a, endA)))
                continue;
            if (!usedEnds.Add((b, endB)))
            {
                usedEnds.Remove((a, endA));
                continue;
            }

            int nodeA = endNodes[(a, endA)], nodeB = endNodes[(b, endB)];
            int ca = Find(a), cb = Find(b);
            List<int> chainA = chains[ca], chainB = chains[cb];
            if (ca == cb)
            {
                // Both ends belong to one chain now: the join closes it.
                if (!(chainA[0] == nodeA && chainA[^1] == nodeB) && !(chainA[0] == nodeB && chainA[^1] == nodeA))
                    continue;
                chainA.Add(chainA[0]);
                joins++;
                continue;
            }

            // Orient so chainA ends at nodeA and chainB starts at nodeB.
            if (chainA[^1] != nodeA)
                chainA.Reverse();
            if (chainB[0] != nodeB)
                chainB.Reverse();
            if (chainA[^1] != nodeA || chainB[0] != nodeB)
                continue;
            chainA.AddRange(chainB);
            chainB.Clear();
            owner[cb] = ca;
            joins++;
        }

        chains.RemoveAll(chain => chain.Count == 0);
        return joins;
    }

    private static readonly bool[] Ends = { false, true };

    private static bool IsClosed(List<int> chain) => chain.Count > 2 && chain[0] == chain[^1];

    /// <summary>
    /// Whether the end of chain a and the end of chain b are within the gap of each other, with each end heading
    /// at the other. The heading is the end's own last segment, pointing outwards.
    /// </summary>
    private static bool TryGap(Graph graph, List<int> a, bool atEndA, List<int> b, bool atEndB, double tolerance, out double gap)
    {
        gap = 0;
        TinSurfaceVertex pa = graph.Positions[atEndA ? a[^1] : a[0]];
        TinSurfaceVertex pb = graph.Positions[atEndB ? b[^1] : b[0]];
        double gx = pb.X - pa.X, gy = pb.Y - pa.Y, gz = pb.Z - pa.Z;
        double plan = Math.Sqrt(gx * gx + gy * gy);
        if (plan > tolerance || Math.Abs(gz) > tolerance || plan == 0)
            return false;

        (double ax, double ay) = Heading(graph, a, atEndA);
        (double bx, double by) = Heading(graph, b, atEndB);
        double ux = gx / plan, uy = gy / plan;
        if (ax * ux + ay * uy < StraightOnCosine || -(bx * ux + by * uy) < StraightOnCosine)
            return false;
        gap = plan;
        return true;
    }

    /// <summary>Unit plan direction leaving the chain at the given end; zero when the end segment is vertical.</summary>
    private static (double X, double Y) Heading(Graph graph, List<int> chain, bool atEnd)
    {
        TinSurfaceVertex end = graph.Positions[atEnd ? chain[^1] : chain[0]];
        // Step inwards past any vertical segment (a kerb face) to find a direction in plan.
        for (int i = 1; i < chain.Count; i++)
        {
            TinSurfaceVertex inner = graph.Positions[atEnd ? chain[^(1 + i)] : chain[i]];
            double dx = end.X - inner.X, dy = end.Y - inner.Y, length = Math.Sqrt(dx * dx + dy * dy);
            if (length > graph.MergeTolerance)
                return (dx / length, dy / length);
        }
        return (0, 0);
    }

    private sealed class Graph
    {
        private readonly Dictionary<(long, long, long), int> _nodes = new();
        private readonly List<List<int>> _neighbours = new();
        private readonly Dictionary<(int, int), int> _segmentSource = new();

        public Graph(double mergeTolerance) => MergeTolerance = mergeTolerance;

        public double MergeTolerance { get; }
        public List<TinSurfaceVertex> Positions { get; } = new();
        public int SegmentCount => _segmentSource.Count;

        public int Node(TinSurfaceVertex vertex)
        {
            var key = (Quantize(vertex.X), Quantize(vertex.Y), Quantize(vertex.Z));
            if (_nodes.TryGetValue(key, out int node))
                return node;
            node = Positions.Count;
            _nodes.Add(key, node);
            Positions.Add(vertex);
            _neighbours.Add(new List<int>(2));
            return node;
        }

        public void AddSegment(int a, int b, int source)
        {
            if (_segmentSource.TryAdd(Key(a, b), source))
            {
                _neighbours[a].Add(b);
                _neighbours[b].Add(a);
            }
        }

        /// <summary>The source line contributing most of a chain's segments: its name and description travel on.</summary>
        public int DominantSource(List<int> chain)
        {
            var counts = new Dictionary<int, int>();
            for (int i = 1; i < chain.Count; i++)
                if (_segmentSource.TryGetValue(Key(chain[i - 1], chain[i]), out int source))
                    counts[source] = counts.GetValueOrDefault(source) + 1;
            return counts.Count == 0 ? 0 : counts.OrderByDescending(entry => entry.Value).ThenBy(entry => entry.Key).First().Key;
        }

        /// <summary>
        /// Walks every segment into exactly one chain. At a vertex where two segments meet the chain always carries on;
        /// where three or more meet, the straightest pairs carry on (within 30 degrees) and the rest end there.
        /// </summary>
        public List<List<int>> WalkChains()
        {
            // through[node][neighbour] = the neighbour a chain arriving from `neighbour` leaves towards, or -1.
            var through = new Dictionary<int, int>[Positions.Count];
            for (int node = 0; node < Positions.Count; node++)
                through[node] = PairAt(node);

            var used = new HashSet<(int, int)>();
            var chains = new List<List<int>>();
            // Open chains first, starting from ends and branch points, so a loop is only walked as a loop.
            for (int pass = 0; pass < 2; pass++)
                for (int start = 0; start < Positions.Count; start++)
                    foreach (int next in _neighbours[start])
                    {
                        if (used.Contains(Key(start, next)))
                            continue;
                        if (pass == 0 && through[start].TryGetValue(next, out int back) && back >= 0)
                            continue; // start is mid-chain for this segment; it is reached from its own end
                        chains.Add(Walk(start, next, through, used));
                    }
            return chains;
        }

        private List<int> Walk(int start, int next, Dictionary<int, int>[] through, HashSet<(int, int)> used)
        {
            var chain = new List<int> { start };
            int previous = start, current = next;
            while (used.Add(Key(previous, current)))
            {
                chain.Add(current);
                if (!through[current].TryGetValue(previous, out int onward) || onward < 0)
                    break;
                (previous, current) = (current, onward);
            }
            return chain;
        }

        private Dictionary<int, int> PairAt(int node)
        {
            List<int> around = _neighbours[node];
            var pairs = new Dictionary<int, int>(around.Count);
            foreach (int neighbour in around)
                pairs[neighbour] = -1;
            if (around.Count == 2)
            {
                pairs[around[0]] = around[1];
                pairs[around[1]] = around[0];
                return pairs;
            }
            if (around.Count < 2)
                return pairs;

            var candidates = new List<(double Straightness, int A, int B)>();
            for (int i = 0; i < around.Count; i++)
                for (int j = i + 1; j < around.Count; j++)
                {
                    (double ix, double iy, double iz) = Direction(node, around[i]);
                    (double jx, double jy, double jz) = Direction(node, around[j]);
                    double straightness = -(ix * jx + iy * jy + iz * jz);
                    if (straightness >= StraightOnCosine)
                        candidates.Add((straightness, around[i], around[j]));
                }
            foreach (var (_, a, b) in candidates.OrderByDescending(c => c.Straightness))
            {
                if (pairs[a] >= 0 || pairs[b] >= 0)
                    continue;
                pairs[a] = b;
                pairs[b] = a;
            }
            return pairs;
        }

        private (double X, double Y, double Z) Direction(int from, int to)
        {
            TinSurfaceVertex a = Positions[from], b = Positions[to];
            double dx = b.X - a.X, dy = b.Y - a.Y, dz = b.Z - a.Z, length = Math.Sqrt(dx * dx + dy * dy + dz * dz);
            return length == 0 ? (0, 0, 0) : (dx / length, dy / length, dz / length);
        }

        private long Quantize(double value) => (long)Math.Round(value / MergeTolerance);

        private static (int, int) Key(int a, int b) => a < b ? (a, b) : (b, a);
    }
}
