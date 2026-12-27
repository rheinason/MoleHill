using MoleHill.Core.Engine;

namespace MoleHill.Core.Processing;

/// <summary>
/// The borders and breaklines a simplification must keep, as chains between the vertices where they meet or
/// end. A chain needs only the vertices that give it its shape; any it drops can be selected again later, and
/// <see cref="AppendSegments"/> then runs the line through them.
/// </summary>
internal sealed class ProtectedLineChains
{
    private readonly record struct Chain(int[] Vertices, bool IsBorder, bool IsBreakline);

    private readonly List<Chain> _chains = new();

    /// <param name="edges">Every protected edge once, in a fixed order.</param>
    public ProtectedLineChains(
        int vertexCount,
        IReadOnlyList<(int A, int B)> edges,
        HashSet<long> borderEdges,
        HashSet<long> breaklineEdges)
    {
        var start = new int[vertexCount + 1];
        foreach ((int a, int b) in edges)
        {
            start[a + 1]++;
            start[b + 1]++;
        }
        for (int i = 0; i < vertexCount; i++)
            start[i + 1] += start[i];
        var fill = start.AsSpan(0, vertexCount).ToArray();
        var incident = new int[edges.Count * 2];
        for (int edge = 0; edge < edges.Count; edge++)
        {
            incident[fill[edges[edge].A]++] = edge;
            incident[fill[edges[edge].B]++] = edge;
        }

        var walked = new bool[edges.Count];
        for (int edge = 0; edge < edges.Count; edge++)
        {
            if (IsNode(edges[edge].A))
                Walk(edges[edge].A, edge);
            if (IsNode(edges[edge].B))
                Walk(edges[edge].B, edge);
        }
        for (int edge = 0; edge < edges.Count; edge++)
            Walk(edges[edge].A, edge); // What is left are closed loops with no node on them.

        (bool Border, bool Breakline) Kind(int edge)
        {
            long key = IndexedMeshTools.GetEdgeKey(edges[edge].A, edges[edge].B);
            return (borderEdges.Contains(key), breaklineEdges.Contains(key));
        }

        bool IsNode(int vertex) =>
            start[vertex + 1] - start[vertex] != 2 ||
            Kind(incident[start[vertex]]) != Kind(incident[start[vertex] + 1]);

        void Walk(int from, int edge)
        {
            if (walked[edge])
                return;
            (bool border, bool breakline) = Kind(edge);
            var chain = new List<int> { from };
            int current = from;
            while (!walked[edge])
            {
                walked[edge] = true;
                current = edges[edge].A == current ? edges[edge].B : edges[edge].A;
                chain.Add(current);
                if (IsNode(current))
                    break;
                int first = incident[start[current]];
                edge = first == edge ? incident[start[current] + 1] : first;
            }
            _chains.Add(new Chain(chain.ToArray(), border, breakline));
        }
    }

    /// <summary>
    /// The vertices without which a chain would leave its line: by <paramref name="breaklineTolerance"/> in 3D for
    /// a breakline, by <paramref name="borderTolerance"/> in plan for a border, whose heights the deviation bound
    /// governs like any other ground. A tolerance of zero or less keeps every vertex.
    /// </summary>
    public bool[] SelectShapeVertices(double[] vertices, double breaklineTolerance, double borderTolerance)
    {
        var keep = new bool[vertices.Length / 3];
        var pending = new Stack<(int From, int To)>();
        foreach (Chain chain in _chains)
        {
            int[] line = chain.Vertices;
            int last = line.Length - 1;
            double tolerance = chain.IsBreakline && chain.IsBorder
                ? Math.Min(breaklineTolerance, borderTolerance)
                : chain.IsBreakline ? breaklineTolerance : borderTolerance;
            if (tolerance <= 0.0)
            {
                foreach (int vertex in line)
                    keep[vertex] = true;
                continue;
            }

            keep[line[0]] = keep[line[last]] = true;
            int kept = 0;
            pending.Push((0, last));
            while (pending.TryPop(out (int From, int To) span))
            {
                int furthest = -1;
                double furthestDistance = tolerance;
                for (int i = span.From + 1; i < span.To; i++)
                {
                    double distance = Distance(vertices, line[i], line[span.From], line[span.To], chain.IsBreakline);
                    if (distance > furthestDistance)
                    {
                        furthest = i;
                        furthestDistance = distance;
                    }
                }
                if (furthest < 0)
                    continue;
                keep[line[furthest]] = true;
                kept++;
                pending.Push((span.From, furthest));
                pending.Push((furthest, span.To));
            }

            // A loop smaller than the tolerance still has to enclose something.
            if (line[0] == line[last] && kept < 2)
            {
                foreach (int vertex in line)
                    keep[vertex] = true;
            }
        }
        return keep;
    }

    /// <summary>
    /// Appends the edges each chain has through the vertices selected so far, and collects the border ones.
    /// </summary>
    public void AppendSegments(int[] sourceToSelected, List<int> segments, HashSet<long> borderEdges)
    {
        foreach (Chain chain in _chains)
        {
            int previous = sourceToSelected[chain.Vertices[0]];
            for (int i = 1; i < chain.Vertices.Length; i++)
            {
                int current = sourceToSelected[chain.Vertices[i]];
                if (current < 0 || current == previous)
                    continue;
                segments.Add(previous);
                segments.Add(current);
                if (chain.IsBorder)
                    borderEdges.Add(IndexedMeshTools.GetEdgeKey(previous, current));
                previous = current;
            }
        }
    }

    private static double Distance(double[] v, int point, int a, int b, bool includeHeight)
    {
        double dx = v[b * 3] - v[a * 3], dy = v[(b * 3) + 1] - v[(a * 3) + 1];
        double dz = includeHeight ? v[(b * 3) + 2] - v[(a * 3) + 2] : 0.0;
        double px = v[point * 3] - v[a * 3], py = v[(point * 3) + 1] - v[(a * 3) + 1];
        double pz = includeHeight ? v[(point * 3) + 2] - v[(a * 3) + 2] : 0.0;
        double lengthSquared = (dx * dx) + (dy * dy) + (dz * dz);
        double t = lengthSquared > 0.0 ? Math.Clamp(((px * dx) + (py * dy) + (pz * dz)) / lengthSquared, 0.0, 1.0) : 0.0;
        double ox = px - (dx * t), oy = py - (dy * t), oz = pz - (dz * t);
        return Math.Sqrt((ox * ox) + (oy * oy) + (oz * oz));
    }
}
