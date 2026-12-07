using Grasshopper.Kernel;
using Grasshopper.Kernel.Types;
using MoleHill.Core.Engine;
using MoleHill.Shared;
using Rhino.Geometry;
using RhinoMesh = Rhino.Geometry.Mesh;
using MoleHill.Grasshopper.Types;

namespace MoleHill.Grasshopper.Registry;

/// <summary>
/// Per-solve helper passed to a <see cref="GhComponentSpec.Solve"/> body. Wraps
/// <see cref="IGH_DataAccess"/> with typed getters/setters and the mesh/curve conversion plumbing that the
/// hand-written components used to each copy (flat-array extraction, mesh rebuild with unified normals,
/// repeat-last list access).
/// </summary>
public sealed class GhSolveContext
{
    private readonly GH_Component _component;
    private readonly IGH_DataAccess _access;

    internal GhSolveContext(GH_Component component, IGH_DataAccess access)
    {
        _component = component;
        _access = access;
    }

    public ModelUnitContext UnitContext => ModelUnitContext.FromDocument(Rhino.RhinoDoc.ActiveDoc);

    public double Tolerance => UnitContext.AbsoluteTolerance;

    public Rhino.UnitSystem ModelUnitSystem => UnitContext.UnitSystem;

    public double FromMeters(double meters) => UnitContext.FromMeters(meters);

    public bool RequireModelUnits()
    {
        if (UnitContext.IsSupported)
            return true;

        Error("MoleHill requires model units. Set Rhino document units to a real length unit, then recompute.");
        return false;
    }

    // ── inputs ────────────────────────────────────────────────────────────
    // Every reader follows the input's actual access rather than assuming one: Grasshopper throws when
    // GetData meets a list input or GetDataList an item input, and a saved definition keeps the access its
    // inputs had when it was saved. A single-value read takes a list input's first item; a list read wraps
    // an item input's value. (Grade Path read its item-access Max Edge Distance as a list and failed every
    // solve from 0.14.7 to 1.7.3.)
    private bool IsListInput(int index) => _component.Params.Input[index].Access == GH_ParamAccess.list;

    private bool ReadOne<T>(int index, ref T value)
    {
        if (!IsListInput(index))
            return _access.GetData(index, ref value);

        var values = new List<T>();
        if (!_access.GetDataList(index, values) || values.Count == 0)
            return false;
        value = values[0];
        return true;
    }

    private List<T> ReadMany<T>(int index)
    {
        var values = new List<T>();
        if (IsListInput(index))
        {
            _access.GetDataList(index, values);
            return values;
        }

        T value = default!;
        if (_access.GetData(index, ref value) && value != null)
            values.Add(value);
        return values;
    }

    public bool TryGetMesh(int index, out RhinoMesh mesh)
    {
        RhinoMesh? value = null;
        if (ReadOne(index, ref value) && value != null)
        {
            mesh = value;
            return true;
        }

        mesh = null!;
        return false;
    }

    public List<Curve> GetCurves(int index) => ReadMany<Curve>(index);

    public double GetNumber(int index, double fallback = 0.0)
    {
        double value = fallback;
        ReadOne(index, ref value);
        return value;
    }

    public List<double> GetNumbers(int index) => ReadMany<double>(index);

    public int GetInt(int index, int fallback = 0)
    {
        int value = fallback;
        ReadOne(index, ref value);
        return value;
    }

    public bool TryGetTerrain(int index, out MoleHillTerrainData terrain)
    {
        IGH_Goo? goo = null;
        if (ReadOne(index, ref goo) && goo is MoleHillTerrainGoo terrainGoo && terrainGoo.Value != null)
        {
            terrain = terrainGoo.Value;
            return true;
        }
        terrain = null!;
        return false;
    }

    public bool TryGetCurve(int index, out Curve curve)
    {
        Curve? value = null;
        if (ReadOne(index, ref value) && value != null)
        {
            curve = value;
            return true;
        }

        curve = null!;
        return false;
    }

    public string GetText(int index, string fallback = "")
    {
        string value = fallback;
        ReadOne(index, ref value);
        return value;
    }

    public List<int> GetInts(int index) => ReadMany<int>(index);

    public List<GeometryBase> GetGeometry(int index) => ReadMany<GeometryBase>(index);

    public bool GetBool(int index, bool fallback = false)
    {
        bool value = fallback;
        ReadOne(index, ref value);
        return value;
    }

    // ── outputs / messages ────────────────────────────────────────────────
    public void SetData(int index, object value) => _access.SetData(index, value);

    public void SetDataList(int index, System.Collections.IEnumerable values) => _access.SetDataList(index, values);

    public void Warn(string message) => _component.AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, message);

    public void Error(string message) => _component.AddRuntimeMessage(GH_RuntimeMessageLevel.Error, message);

    public void Remark(string message) => _component.AddRuntimeMessage(GH_RuntimeMessageLevel.Remark, message);

    // ── shared geometry plumbing ──────────────────────────────────────────
    /// <summary>
    /// Extracts a mesh through <see cref="RhinoGeometryConversions"/>, the extraction the Rhino panel uses:
    /// quads become triangles, identical vertices are combined, unused vertices and degenerate faces are
    /// culled. The arrays and counts describe that normalized copy, not the input mesh, so they are exact-length
    /// and must not be paired with <c>mesh.Vertices.Count</c>/<c>mesh.Faces.Count</c>. Reports an error and
    /// returns false when nothing triangular remains.
    /// </summary>
    public bool TryExtractMesh(RhinoMesh mesh, out IndexedTriMesh extracted)
    {
        if (!RhinoGeometryConversions.TryExtractMesh(mesh, out extracted, out string? errorMessage))
        {
            Error(errorMessage ?? "Could not extract the mesh.");
            return false;
        }

        // Array-only Core APIs read the array lengths, so hand them arrays that are exactly the counts.
        if (extracted.Vertices.Length != extracted.VertexCount * 3 || extracted.Faces.Length != extracted.FaceCount * 3)
        {
            extracted = new IndexedTriMesh(
                extracted.Vertices.AsSpan(0, extracted.VertexCount * 3).ToArray(), extracted.VertexCount,
                extracted.Faces.AsSpan(0, extracted.FaceCount * 3).ToArray(), extracted.FaceCount);
        }

        return true;
    }

    public static double[] ToFlatVertices(RhinoMesh mesh)
    {
        int count = mesh.Vertices.Count;
        var vertices = new double[count * 3];
        for (int i = 0; i < count; i++)
        {
            var point = mesh.Vertices[i];
            vertices[i * 3] = point.X;
            vertices[i * 3 + 1] = point.Y;
            vertices[i * 3 + 2] = point.Z;
        }
        return vertices;
    }

    /// <summary>Flattens triangle faces; returns false (and reports an error) if the mesh has quads.</summary>
    public bool TryToFlatFaces(RhinoMesh mesh, out int[] faces)
    {
        int count = mesh.Faces.Count;
        faces = new int[count * 3];
        for (int i = 0; i < count; i++)
        {
            var face = mesh.Faces[i];
            if (face.IsQuad)
            {
                Error("Mesh contains quad faces. Only triangle meshes are supported.");
                faces = Array.Empty<int>();
                return false;
            }
            faces[i * 3] = face.A;
            faces[i * 3 + 1] = face.B;
            faces[i * 3 + 2] = face.C;
        }
        return true;
    }

    public static RhinoMesh BuildMesh(double[] vertices, int[] faces)
    {
        var mesh = new RhinoMesh();
        int vertexCount = vertices.Length / 3;
        int faceCount = faces.Length / 3;
        mesh.Vertices.Capacity = vertexCount;
        mesh.Faces.Capacity = faceCount;

        for (int i = 0; i < vertexCount; i++)
            mesh.Vertices.Add(vertices[i * 3], vertices[i * 3 + 1], vertices[i * 3 + 2]);

        for (int i = 0; i < faceCount; i++)
            mesh.Faces.AddFace(faces[i * 3], faces[i * 3 + 1], faces[i * 3 + 2]);

        MeshNormalOrientation.UnifyAndComputeNormals(mesh);
        mesh.Compact();
        return mesh;
    }

    /// <summary>Per-item list access with "shorter lists repeat the last value" semantics.</summary>
    public static T ListValue<T>(IReadOnlyList<T> list, int index, T fallback)
    {
        if (list.Count == 0)
            return fallback;
        return list[Math.Min(index, list.Count - 1)];
    }
}
