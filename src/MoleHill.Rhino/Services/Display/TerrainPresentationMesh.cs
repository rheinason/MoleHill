using System.Runtime.CompilerServices;
using MoleHill.Core.Engine;
using MoleHill.Shared;
using Rhino;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

/// <summary>
/// Turns the computational terrain mesh into the one Rhino should <em>shade</em>.
///
/// The terrain and whatever stands on it — a retaining wall above all — share vertices along their
/// common line. Rhino carries one normal per vertex and averages the adjacent face normals into it, so
/// at a wall base the average is pulled between a steep wall face and the ground. Measured on a live
/// trailer-ramp terrain: 155 shared rail vertices, ground genuinely flat at 1.4°, shaded with an
/// averaged normal tilted a median of 50° and up to 66°. Smooth shading then bleeds that across every
/// triangle touching the rail, which reads as a dark sawtooth hugging both sides of the wall. It is not
/// a winding fault, so <c>UnifyNormals</c> (and the UnifyMeshNormals command) do nothing for it.
///
/// Unwelding splits the vertices along that seam so the wall keeps its normal and the ground keeps its
/// own. It is done on a COPY, at the display and bake boundary only: unwelding raises the vertex count,
/// and the computational mesh is paired with arrays extracted from it all over the build service.
///
/// The artifact is newly visible rather than newly introduced. While the terrain beside a wall was still
/// a few huge slivers, those faces dominated the area-weighted average and the error stayed near 3°;
/// once the wall patch refined that band to the terrain's own density the two became comparable and the
/// welded seam finally showed its true cost.
/// </summary>
internal static class TerrainPresentationMesh
{
    // One shading copy per source mesh, so the conduit does not rebuild it on every redraw. The source
    // is held weakly: a terrain rebuild replaces the mesh, and the old pair must not pin it in memory.
    private static readonly object Gate = new();
    private static readonly ConditionalWeakTable<Mesh, Mesh> ShadingCopies = new();

    // A mesh edited in place many times a second — the sculpt session's working mesh — is drawn as-is.
    // Its cached copy would go stale on the first dab (the cache is keyed by identity, not content) and
    // only refresh on mouse-up, while rebuilding it per dab costs a full duplicate and unweld per mouse
    // event. The session patches that mesh's normals itself; wall seams smear only until it ends.
    private static Mesh? _liveEditedMesh;

    /// <summary>Says a mesh is drawn as it is: every face already has its own vertices, so no seam to split.</summary>
    internal static void MarkReadyToShade(Mesh mesh)
    {
        lock (Gate)
        {
            ShadingCopies.AddOrUpdate(mesh, mesh);
        }
    }

    internal static void Invalidate(Mesh? mesh)
    {
        if (mesh == null) return;
        lock (Gate) ShadingCopies.Remove(mesh);
    }

    /// <summary>Marks <paramref name="mesh"/> as edited in place, so it bypasses the shading copy;
    /// pass null to release it.</summary>
    internal static void SetLiveEditedMesh(Mesh? mesh)
    {
        lock (Gate)
        {
            _liveEditedMesh = mesh;
            if (mesh != null) ShadingCopies.Remove(mesh);
        }
    }

    /// <summary>
    /// A face leaning this far from horizontal is a wall. The same number, and the same meaning, as the
    /// remesher's RemeshWallFaceMinSlopeDeg.
    /// </summary>
    private const double WallFaceMinSlopeDegrees = 70.0;

    /// <summary>
    /// Fallback crease angle, used only between two faces that are BOTH walls — a mitre where two panels
    /// meet — which the wall-versus-terrain test cannot see because neither side is terrain.
    ///
    /// It stays high on purpose: real terrain folds against itself at 30–60° across any steep hillside,
    /// and unwelding those would facet a surface that should read as smooth, everywhere rather than only
    /// at walls. A fold sharper than this is a cliff, whose faces are walls by the test above anyway.
    /// </summary>
    private const double MitreCreaseAngleDegrees = 70.0;

    /// <summary>
    /// A fold at least this sharp along a designed line (breakline, pad or path edge) is unwelded, so a pad
    /// top shades flat however large its triangles are. Angle alone cannot decide it: rough natural ground
    /// folds as sharply as a batter, and unwelding it at any useful angle facets it.
    /// </summary>
    private const double DesignCreaseAngleDegrees = 10.0;

    /// <summary>The shading copy of a published terrain, creased along the lines its build kept as edges.</summary>
    /// <remarks>Contours are in <see cref="TerrainDisplayState.ElevationConstraints"/> and never crease.</remarks>
    public static Mesh? CreateForDisplay(Mesh? mesh, TerrainDisplayState state, double tolerance) =>
        CreateForDisplay(mesh, state.HardConstraints, tolerance);

    /// <summary>
    /// A shading copy of <paramref name="mesh"/> with its wall seams and designed creases unwelded, or the
    /// input itself when there is nothing to do. Never mutates the input. Returns the input unchanged if anything fails,
    /// so a presentation concern can never cost the user their geometry.
    /// </summary>
    public static Mesh? CreateForDisplay(Mesh? mesh, IReadOnlyList<ConstraintPolyline>? designLines = null, double tolerance = 0.0)
    {
        if (mesh == null || mesh.Faces.Count == 0)
            return mesh;

        lock (Gate)
        {
            if (ReferenceEquals(mesh, _liveEditedMesh)) return mesh;
            if (ShadingCopies.TryGetValue(mesh, out Mesh? shaded)) return shaded;
        }

        // Outside the lock: a worker making a copy must not hold up a redraw looking up another mesh.
        Mesh made = MakeShadingCopy(mesh, designLines, tolerance);
        lock (Gate)
        {
            if (ShadingCopies.TryGetValue(mesh, out Mesh? shaded))
            {
                if (!ReferenceEquals(made, mesh)) made.Dispose();
                return shaded;
            }

            ShadingCopies.Add(mesh, made);
            return made;
        }
    }

    private static Mesh MakeShadingCopy(Mesh mesh, IReadOnlyList<ConstraintPolyline>? designLines, double tolerance)
    {
        Mesh? copy = null;
        try
        {
            DesignLineIndex? lines = CreateLineIndex(mesh, designLines, tolerance);
            if (TryCreateFromArrays(mesh, lines, out Mesh? fromArrays))
                return fromArrays;

            copy = mesh.DuplicateMesh();
            if (copy == null) return mesh;
            if (!TryUnweldSeams(copy, lines))
            {
                copy.Dispose();
                return mesh;
            }

            if (copy.Normals.Count != copy.Vertices.Count) copy.Normals.ComputeNormals();
            return copy;
        }
        catch (Exception)
        {
            copy?.Dispose();
            // Shading is cosmetic; retain the computational geometry on failure.
            return mesh;
        }
    }

    /// <summary>A mesh vertex is float-rounded, so it can sit that far off the line it was built on.</summary>
    private static DesignLineIndex? CreateLineIndex(Mesh mesh, IReadOnlyList<ConstraintPolyline>? designLines, double tolerance)
    {
        if (designLines == null || designLines.Count == 0)
            return null;
        BoundingBox bounds = mesh.GetBoundingBox(false);
        double magnitude = Math.Max(
            Math.Max(Math.Abs(bounds.Min.X), Math.Abs(bounds.Max.X)),
            Math.Max(Math.Abs(bounds.Min.Y), Math.Abs(bounds.Max.Y)));
        return DesignLineIndex.Create(designLines, Math.Max(tolerance, magnitude / (1 << 22)));
    }

    /// <summary>
    /// The shading copy built from the mesh's flat arrays by <see cref="ShadingSeamSplitter"/>, without
    /// Rhino's edge topology: that cost 33 of 44 ms on a 100,911-face terrain, on the UI thread at the first
    /// draw after every edit, and usually found no seam. Returns false (the caller falls back to the Rhino
    /// route) for a mesh the arrays do not describe one-to-one: quads, or no vertex normals.
    /// </summary>
    private static bool TryCreateFromArrays(Mesh mesh, DesignLineIndex? lines, out Mesh result)
    {
        result = mesh;
        if (mesh.Faces.QuadCount > 0 || mesh.Normals.Count != mesh.Vertices.Count)
            return false;

        ExtractedMeshData data = RhinoGeometryConversions.GetNormalizedMeshData(mesh);
        if (data.VertexCount != mesh.Vertices.Count || data.FaceCount != mesh.Faces.Count)
            return false;

        ShadingSeamSplitter.Result? split = ShadingSeamSplitter.Split(
            data.Vertices,
            data.VertexCount,
            data.Faces,
            data.FaceCount,
            mesh.Normals.ToFloatArray(),
            WallFaceMinSlopeDegrees,
            MitreCreaseAngleDegrees,
            lines,
            DesignCreaseAngleDegrees);
        if (split == null)
            return true;

        Mesh copy = mesh.DuplicateMesh();
        bool colored = copy.VertexColors.Count == copy.Vertices.Count;
        foreach (int source in split.SourceVertexOfCopy)
        {
            copy.Vertices.Add(mesh.Vertices.Point3dAt(source));
            if (colored)
                copy.VertexColors.Add(mesh.VertexColors[source]);
        }

        for (int t = 0; t < data.FaceCount; t++)
        {
            int a = split.Faces[t * 3], b = split.Faces[t * 3 + 1], c = split.Faces[t * 3 + 2];
            if (a != data.Faces[t * 3] || b != data.Faces[t * 3 + 1] || c != data.Faces[t * 3 + 2])
                copy.Faces.SetFace(t, a, b, c);
        }

        copy.Normals.Clear();
        var normals = new Vector3f[split.Normals.Length / 3];
        for (int i = 0; i < normals.Length; i++)
            normals[i] = new Vector3f(split.Normals[i * 3], split.Normals[i * 3 + 1], split.Normals[i * 3 + 2]);
        copy.Normals.AddRange(normals);
        result = copy;
        return true;
    }

    /// <summary>
    /// Unwelds every seam where a wall face meets a non-wall face, any mitre between two wall faces, and any
    /// crease along a designed line.
    ///
    /// Classifying the FACES is what matters, rather than measuring the angle between them. A wall leaning
    /// 75° that meets ground sloping 20° the same way creases at only 55°, so an angle test set anywhere
    /// sane leaves that seam welded and the ground beside it still shades as if it were tilted 47°.
    /// Verified live in Rhino on exactly that case: an angle test left the rail reading 47.5°, while this
    /// test split it into 75.0° for the wall and 20.0° for the ground.
    /// </summary>
    private static bool TryUnweldSeams(Mesh mesh, DesignLineIndex? lines)
    {
        mesh.FaceNormals.ComputeFaceNormals();
        int faceCount = mesh.Faces.Count;
        if (mesh.FaceNormals.Count != faceCount)
            return false;

        // A unit face normal has |Z| = cos(slope from horizontal).
        // without a trig call per face.
        double wallLimit = Math.Cos(RhinoMath.ToRadians(WallFaceMinSlopeDegrees));
        var isWall = new bool[faceCount];
        for (int face = 0; face < faceCount; face++)
            isWall[face] = Math.Abs(mesh.FaceNormals[face].Z) <= wallLimit;

        double mitreLimit = Math.Cos(RhinoMath.ToRadians(MitreCreaseAngleDegrees));
        double creaseLimit = Math.Cos(RhinoMath.ToRadians(DesignCreaseAngleDegrees));
        var seams = new List<int>();
        global::Rhino.Geometry.Collections.MeshTopologyEdgeList edges = mesh.TopologyEdges;
        for (int edge = 0; edge < edges.Count; edge++)
        {
            int[] connected = edges.GetConnectedFaces(edge);
            if (connected == null || connected.Length != 2)
                continue;

            int a = connected[0];
            int b = connected[1];
            if ((uint)a >= (uint)faceCount || (uint)b >= (uint)faceCount)
                continue;

            if (isWall[a] != isWall[b])
            {
                seams.Add(edge);
                continue;
            }

            if (!isWall[a] && lines == null)
                continue;

            Vector3f na = mesh.FaceNormals[a];
            Vector3f nb = mesh.FaceNormals[b];
            double dot = (na.X * nb.X) + (na.Y * nb.Y) + (na.Z * nb.Z);
            if (isWall[a] && dot < mitreLimit)
            {
                seams.Add(edge);
                continue;
            }

            if (lines == null || dot >= creaseLimit)
                continue;

            Line line = edges.EdgeLine(edge);
            if (lines.Contains(line.FromX, line.FromY, line.ToX, line.ToY))
                seams.Add(edge);
        }

        return seams.Count > 0 && mesh.UnweldEdge(seams, modifyNormals: true);
    }
}
