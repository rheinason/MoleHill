namespace MoleHill.Core.Interop;

/// <summary>
/// Recovers the lines a TIN was built from when its file does not list them. Civil 3D (and most TIN builders)
/// number a surface's points in the order of the objects they came from, so consecutive points that are also
/// joined by a TIN edge are consecutive vertices of one source line: a contour, a breakline, a corridor
/// cross-section. Nothing is guessed from shape: every recovered segment is an edge of the surface itself, and a file
/// whose point order carries no such structure yields nothing.
///
/// Corridor surfaces come out as cross-sections, written back and forth along the road. Where consecutive sections
/// pair up point for point along TIN edges, the pairs are chained into the longitudinal feature lines a designer
/// edits (kerb top and bottom, edge of pavement, ditch, daylight) and the sections are dropped.
/// </summary>
public static class LandXmlSourceRecovery
{
    /// <summary>
    /// Below this share of consecutive points joined by a TIN edge, the point order is treated as carrying no
    /// structure. Ordered exports measure 0.9 and above; a shuffled or re-triangulated point list measures near 0.
    /// </summary>
    public const double MinimumOrderedShare = 0.5;

    private const double TurnaroundCosine = -0.5;

    private const long MaximumAlignmentCells = 250_000;

    /// <summary>Share of visible points on level runs above which a surface is read as built from contours.</summary>
    private const double ContourSurfaceShare = 0.5;

    public static LandXmlRecoveredSources Recover(TinSurfaceData surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        var points = new Dictionary<int, TinSurfacePoint>(surface.Points.Count);
        foreach (TinSurfacePoint point in surface.Points)
            points[point.Id] = point;

        var edges = new HashSet<(int, int)>();
        var used = new HashSet<int>();
        foreach (TinSurfaceTriangle face in surface.Triangles)
        {
            edges.Add(Key(face.A, face.B));
            edges.Add(Key(face.B, face.C));
            edges.Add(Key(face.C, face.A));
            used.Add(face.A);
            used.Add(face.B);
            used.Add(face.C);
        }

        // Runs of consecutive visible points joined by TIN edges, in file order.
        var order = surface.Points.Where(p => used.Contains(p.Id)).Select(p => p.Id).ToList();
        int joined = 0;
        var runs = new List<List<int>>();
        for (int i = 0; i < order.Count; i++)
        {
            if (i > 0 && edges.Contains(Key(order[i - 1], order[i])))
            {
                runs[^1].Add(order[i]);
                joined++;
            }
            else
            {
                runs.Add(new List<int> { order[i] });
            }
        }

        double orderedShare = order.Count > 1 ? (double)joined / (order.Count - 1) : 0;
        if (orderedShare < MinimumOrderedShare)
            return new LandXmlRecoveredSources(Array.Empty<TinSurfaceSourceLine>(), Array.Empty<TinSurfaceSourceLine>(), orderedShare, 0, 0);

        // A run is split where its height stops being constant: a level stretch of three or more points is a contour,
        // everything else is breakline material. One run often holds a contour followed by the next one.
        var contourChains = new List<List<int>>();
        var mixedChains = new List<List<int>>();
        foreach (List<int> run in runs)
        {
            var current = new List<int>();
            int i = 0;
            while (i < run.Count)
            {
                int j = i;
                while (j + 1 < run.Count && SameHeight(points[run[j + 1]], points[run[i]]))
                    j++;
                if (j - i + 1 >= 3)
                {
                    if (current.Count >= 3)
                        mixedChains.Add(current);
                    current = new List<int>();
                    contourChains.Add(run.GetRange(i, j - i + 1));
                }
                else
                {
                    for (int k = i; k <= j; k++)
                        current.Add(run[k]);
                }
                i = j + 1;
            }
            if (current.Count >= 3)
                mixedChains.Add(current);
        }

        // A surface built from contours has most of its points on level runs. A designed surface has a few level
        // stretches on its breaklines (a flat length of road), which are not contours: keep its runs whole.
        // A single level (a flat pad, a water surface) is not a contour map either.
        int levelPoints = contourChains.Sum(chain => chain.Count);
        bool severalLevels = contourChains.Select(chain => points[chain[0]].Z).Distinct().Skip(1).Any();
        if (levelPoints < ContourSurfaceShare * order.Count || !severalLevels)
        {
            contourChains.Clear();
            mixedChains.Clear();
            mixedChains.AddRange(runs.Where(run => run.Count >= 3));
        }

        // Corridor cross-sections: split each chain at its turnarounds, then pair consecutive sections.
        var pieces = new List<List<int>>();
        foreach (List<int> chain in mixedChains)
            pieces.AddRange(SplitAtTurnarounds(chain, points));
        var pairsAfter = new List<(int A, int B)>?[pieces.Count];
        for (int k = 0; k + 1 < pieces.Count; k++)
        {
            List<int> a = pieces[k], b = pieces[k + 1];
            // Cross-sections are short; two long lines side by side are not sections, and aligning them is quadratic.
            if (a.Count < 3 || b.Count < 3 || (long)a.Count * b.Count > MaximumAlignmentCells)
                continue;
            if (PlanDistance(points[a[0]], points[b[0]]) > PlanDistance(points[a[0]], points[b[^1]]))
                b = Enumerable.Reverse(b).ToList();
            List<(int A, int B)> pairs = Align(a, b, points, edges);
            if (pairs.Count >= Math.Max(2, Math.Min(a.Count, b.Count) / 2))
                pairsAfter[k] = pairs;
        }

        // A group of consecutively paired pieces is a run of cross-sections only if it has more sections than a section
        // has points: its feature lines then come out longer than the sections. Long parallel lines (a road's edges
        // written one after another) pair up too, but transposing them would turn a few long lines into many rungs.
        var next = new Dictionary<int, int>();
        var linked = new bool[pieces.Count];
        for (int k = 0; k < pieces.Count;)
        {
            if (pairsAfter[k] == null)
            {
                k++;
                continue;
            }
            int end = k;
            while (end < pieces.Count && pairsAfter[end] != null)
                end++;
            int sections = end - k + 1;
            double meanPoints = 0;
            for (int s = k; s <= end; s++)
                meanPoints += pieces[s].Count;
            meanPoints /= sections;
            if (sections > meanPoints)
            {
                for (int s = k; s < end; s++)
                    foreach ((int from, int to) in pairsAfter[s]!)
                        next.TryAdd(from, to);
                for (int s = k; s <= end; s++)
                    linked[s] = true;
            }
            k = end + 1;
        }

        var hasPrevious = new HashSet<int>(next.Values);
        var featureLines = new List<List<int>>();
        foreach (int start in next.Keys)
        {
            if (hasPrevious.Contains(start))
                continue;
            var line = new List<int> { start };
            var seen = new HashSet<int> { start };
            while (next.TryGetValue(line[^1], out int onward) && seen.Add(onward))
                line.Add(onward);
            if (line.Count >= 3)
                featureLines.Add(line);
        }

        var breaklines = new List<TinSurfaceSourceLine>();
        foreach (List<int> line in featureLines)
            breaklines.Add(ToLine(line, points, "Recovered feature line", closeIfEdge: false, edges));
        for (int k = 0; k < pieces.Count; k++)
            if (!linked[k] && pieces[k].Count >= 3)
                breaklines.Add(ToLine(pieces[k], points, "Recovered breakline", closeIfEdge: true, edges));

        var contours = contourChains
            .Select(chain => ToLine(chain, points, "Recovered contour", closeIfEdge: true, edges))
            .ToList();
        return new LandXmlRecoveredSources(contours, breaklines, orderedShare, featureLines.Count, linked.Count(l => l));
    }

    private static bool SameHeight(TinSurfacePoint a, TinSurfacePoint b) =>
        Math.Abs(a.Z - b.Z) <= 1e-9 * Math.Max(1, Math.Abs(a.Z));

    private static double PlanDistance(TinSurfacePoint a, TinSurfacePoint b) =>
        Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y));

    /// <summary>
    /// Corridor sections are written back and forth: a chain turns around at each section's end. A turnaround is a
    /// step whose neighbouring steps point in opposite directions in plan. Vertical steps (a kerb face) carry no plan
    /// direction and are passed over.
    /// </summary>
    private static List<List<int>> SplitAtTurnarounds(List<int> chain, Dictionary<int, TinSurfacePoint> points)
    {
        int steps = chain.Count - 1;
        var dx = new double[steps];
        var dy = new double[steps];
        var length = new double[steps];
        for (int s = 0; s < steps; s++)
        {
            TinSurfacePoint a = points[chain[s]], b = points[chain[s + 1]];
            dx[s] = b.X - a.X;
            dy[s] = b.Y - a.Y;
            length[s] = Math.Sqrt(dx[s] * dx[s] + dy[s] * dy[s]);
        }
        double minimum = 1e-6 * Math.Max(1, length.DefaultIfEmpty(0).Max());

        var pieces = new List<List<int>>();
        int start = 0;
        for (int s = 1; s + 1 < steps; s++)
        {
            int before = s - 1, after = s + 1;
            while (before >= 0 && length[before] <= minimum) before--;
            while (after < steps && length[after] <= minimum) after++;
            if (before < 0 || after >= steps || length[s] <= minimum)
                continue;
            double turn = (dx[before] * dx[after] + dy[before] * dy[after]) / (length[before] * length[after]);
            double across = Math.Abs(dx[s] * dx[before] + dy[s] * dy[before]) / (length[s] * length[before]);
            if (turn < TurnaroundCosine && across < 0.7 && s + 1 - start >= 2)
            {
                pieces.Add(chain.GetRange(start, s + 1 - start));
                start = s + 1;
            }
        }
        pieces.Add(chain.GetRange(start, chain.Count - start));
        return pieces;
    }

    /// <summary>
    /// The longest monotone pairing of section a's points with section b's along TIN edges, preferring pairs at the
    /// same relative position across the section, so feature lines never cross.
    /// </summary>
    private static List<(int A, int B)> Align(List<int> a, List<int> b, Dictionary<int, TinSurfacePoint> points,
        HashSet<(int, int)> edges)
    {
        double[] ra = RelativePositions(a, points), rb = RelativePositions(b, points);
        int m = a.Count, n = b.Count;
        var score = new double[m + 1, n + 1];
        var move = new byte[m + 1, n + 1];
        for (int i = 1; i <= m; i++)
            for (int j = 1; j <= n; j++)
            {
                double best = score[i - 1, j];
                byte how = 1;
                if (score[i, j - 1] > best)
                {
                    best = score[i, j - 1];
                    how = 2;
                }
                if (edges.Contains(Key(a[i - 1], b[j - 1])))
                {
                    double pair = score[i - 1, j - 1] + 1 - 3 * Math.Abs(ra[i - 1] - rb[j - 1]);
                    if (pair > best)
                    {
                        best = pair;
                        how = 3;
                    }
                }
                score[i, j] = best;
                move[i, j] = how;
            }

        var pairs = new List<(int, int)>();
        for (int i = m, j = n; i > 0 && j > 0;)
        {
            switch (move[i, j])
            {
                case 3: pairs.Add((a[i - 1], b[j - 1])); i--; j--; break;
                case 1: i--; break;
                default: j--; break;
            }
        }
        pairs.Reverse();
        return pairs;
    }

    private static double[] RelativePositions(List<int> section, Dictionary<int, TinSurfacePoint> points)
    {
        var position = new double[section.Count];
        for (int i = 1; i < section.Count; i++)
            position[i] = position[i - 1] + PlanDistance(points[section[i - 1]], points[section[i]]);
        double total = position[^1];
        if (total > 0)
            for (int i = 0; i < position.Length; i++)
                position[i] /= total;
        return position;
    }

    private static TinSurfaceSourceLine ToLine(List<int> ids, Dictionary<int, TinSurfacePoint> points, string description,
        bool closeIfEdge, HashSet<(int, int)> edges)
    {
        var vertices = ids.Select(id => new TinSurfaceVertex(points[id].X, points[id].Y, points[id].Z)).ToList();
        if (closeIfEdge && ids.Count >= 4 && edges.Contains(Key(ids[0], ids[^1])))
            vertices.Add(vertices[0]);
        return new TinSurfaceSourceLine(null, description, "recovered", true, vertices);
    }

    private static (int, int) Key(int a, int b) => a < b ? (a, b) : (b, a);
}
