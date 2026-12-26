namespace MoleHill.Core.Engine;

/// <summary>
/// Closed solids hung straight down from a surface: the ground between two depths below it, such as one layer
/// of a build-up. Depth is vertical everywhere, so a slab's volume is its plan area times its thickness.
///
/// <para>The surface is taken in pieces joined through edges, one solid each. Two pieces touching at a
/// single point would share one vertical side edge between four walls, which is not a solid to Rhino.</para>
/// </summary>
public sealed class VerticalSlab
{
    private readonly double[] _vertices;
    private readonly int[] _faces;
    private readonly List<(int From, int To)> _border;

    private VerticalSlab(double[] vertices, int[] faces, List<(int From, int To)> border)
    {
        _vertices = vertices;
        _faces = faces;
        _border = border;
    }

    /// <summary>The surface's edge-connected pieces, in the order their first faces appear. The surface must
    /// be welded and wound upwards.</summary>
    public static IReadOnlyList<VerticalSlab> FromSurface(IndexedTriMesh surface)
    {
        (double[] vertices, _, int[] faces, int faceCount) = surface;
        var parent = new int[faceCount];
        for (int face = 0; face < faceCount; face++)
            parent[face] = face;

        int Root(int face)
        {
            while (parent[face] != face)
                face = parent[face] = parent[parent[face]];
            return face;
        }

        var edges = IndexedMeshTools.CreateEdgeKeyMap<(int Face, int Uses)>(faceCount * 3 / 2 + 16);
        for (int corner = 0; corner < faceCount * 3; corner++)
        {
            int face = corner / 3;
            long key = IndexedMeshTools.GetEdgeKey(faces[corner], faces[Next(corner)]);
            if (edges.TryGetValue(key, out (int Face, int Uses) seen))
            {
                int a = Root(seen.Face), b = Root(face);
                parent[Math.Max(a, b)] = Math.Min(a, b);
                edges[key] = (seen.Face, seen.Uses + 1);
            }
            else
            {
                edges[key] = (face, 1);
            }
        }

        var builders = new Dictionary<int, PieceBuilder>();
        var pieces = new List<PieceBuilder>();
        for (int face = 0; face < faceCount; face++)
        {
            int root = Root(face);
            if (!builders.TryGetValue(root, out PieceBuilder? piece))
            {
                piece = new PieceBuilder();
                builders[root] = piece;
                pieces.Add(piece);
            }

            for (int corner = face * 3; corner < face * 3 + 3; corner++)
            {
                int from = piece.Index(faces[corner], vertices);
                piece.Faces.Add(from);
                if (edges[IndexedMeshTools.GetEdgeKey(faces[corner], faces[Next(corner)])].Uses == 1)
                    piece.Border.Add((from, piece.Index(faces[Next(corner)], vertices)));
            }
        }

        return pieces
            .Select(piece => new VerticalSlab(piece.Vertices.ToArray(), piece.Faces.ToArray(), piece.Border))
            .ToList();
    }

    /// <summary>The closed solid between two depths below this piece, wound outwards.</summary>
    public IndexedTriMesh Build(double topDepth, double bottomDepth)
    {
        if (!(bottomDepth > topDepth))
            throw new ArgumentOutOfRangeException(nameof(bottomDepth), "The bottom must be deeper than the top.");

        int count = _vertices.Length / 3;
        var vertices = new double[_vertices.Length * 2];
        _vertices.CopyTo(vertices, 0);
        _vertices.CopyTo(vertices, _vertices.Length);
        for (int i = 0; i < count; i++)
        {
            vertices[i * 3 + 2] -= topDepth;
            vertices[(count + i) * 3 + 2] -= bottomDepth;
        }

        var faces = new List<int>(_faces.Length * 2 + _border.Count * 6);
        faces.AddRange(_faces);
        for (int i = 0; i < _faces.Length; i += 3)
        {
            faces.Add(count + _faces[i]);
            faces.Add(count + _faces[i + 2]);
            faces.Add(count + _faces[i + 1]);
        }

        // The surface lies to the left of each border edge, so outside is on its right.
        foreach ((int from, int to) in _border)
        {
            faces.AddRange(new[] { to, from, count + from });
            faces.AddRange(new[] { to, count + from, count + to });
        }

        return IndexedTriMesh.FromArrays(vertices, faces.ToArray());
    }

    private static int Next(int corner) => corner % 3 == 2 ? corner - 2 : corner + 1;

    private sealed class PieceBuilder
    {
        private readonly Dictionary<int, int> _indices = new();

        public List<double> Vertices { get; } = new();

        public List<int> Faces { get; } = new();

        public List<(int From, int To)> Border { get; } = new();

        public int Index(int source, double[] vertices)
        {
            if (_indices.TryGetValue(source, out int index))
                return index;

            index = _indices.Count;
            _indices[source] = index;
            Vertices.Add(vertices[source * 3]);
            Vertices.Add(vertices[source * 3 + 1]);
            Vertices.Add(vertices[source * 3 + 2]);
            return index;
        }
    }
}
