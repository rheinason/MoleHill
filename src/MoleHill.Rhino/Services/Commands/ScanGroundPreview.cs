using System.Drawing;
using MoleHill.Core.Scan;
using Rhino.Display;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

/// <summary>Draws a reviewed mesh, sampled inference mask, paired rails and section in one document.</summary>
internal sealed class ScanGroundPreview(uint serial, Guid? source) : DisplayConduit, IDisposable
{
    private readonly DisplayMaterial _material = new(Color.FromArgb(182, 201, 194));
    private Mesh? _mesh;
    private Point3d[] _inferred = [];
    private (Point3d[] Top, Point3d[] Toe)[] _walls = [];
    public bool ShowScan { get; set; } = true;
    public bool ShowFill { get; set; }
    public int Selected { get; set; } = -1;
    public HashSet<int> Accepted { get; } = new();
    public Line[] Section { get; set; } = [];

    public void Update(ScanGroundReview.Result result, Mesh mesh)
    {
        _mesh?.Dispose();
        _mesh = mesh;
        var grid = result.Ground;
        var marks = new List<Point3d>();
        int step = Math.Max(1, (int)Math.Ceiling(result.FilledNodes / 40000.0)), count = 0;
        for (int i = 0; i < grid.NodeCount; i++)
            if (result.Inferred[i] && count++ % step == 0)
                marks.Add(new Point3d(grid.NodeX(i % grid.Columns), grid.NodeY(i / grid.Columns), grid.Values[i]));
        _inferred = marks.ToArray();
        _walls = result.Walls.Select(w => (Points(w.Top), Points(w.Toe))).ToArray();

        static Point3d[] Points(double[] xyz) => Enumerable.Range(0, xyz.Length / 3)
            .Select(i => new Point3d(xyz[i * 3], xyz[i * 3 + 1], xyz[i * 3 + 2])).ToArray();
    }

    protected override void PreDrawObject(DrawObjectEventArgs e)
    {
        if (!ShowScan && _mesh != null && source.HasValue && e.RhinoDoc.RuntimeSerialNumber == serial && e.RhinoObject?.Id == source)
            e.DrawObject = false;
    }

    protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e)
    {
        if (e.RhinoDoc.RuntimeSerialNumber == serial && _mesh != null)
            e.IncludeBoundingBox(_mesh.GetBoundingBox(false));
    }

    protected override void PostDrawObjects(DrawEventArgs e)
    {
        if (!ShowScan && e.RhinoDoc.RuntimeSerialNumber == serial && _mesh != null)
            e.Display.DrawMeshShaded(_mesh, _material);
    }

    protected override void DrawForeground(DrawEventArgs e)
    {
        if (e.RhinoDoc.RuntimeSerialNumber != serial || _mesh == null) return;
        e.Display.PushDepthTesting(false);
        e.Display.PushDepthWriting(false);
        try
        {
            if (ShowFill && _inferred.Length > 0)
                e.Display.DrawPoints(_inferred, PointStyle.RoundSimple, 2, Color.DarkOrange);
            for (int i = 0; i < _walls.Length; i++)
            {
                var colour = i == Selected ? Color.Yellow : Accepted.Contains(i) ? Color.MediumSpringGreen : Color.SlateBlue;
                e.Display.DrawPolyline(_walls[i].Top, colour, i == Selected ? 4 : 2);
                e.Display.DrawPolyline(_walls[i].Toe, colour, 1);
            }
            if (Section.Length > 0)
                e.Display.DrawLines(Section, Color.DeepSkyBlue, 2);
        }
        finally
        {
            e.Display.PopDepthWriting();
            e.Display.PopDepthTesting();
        }
    }

    public void ClearReview()
    {
        _mesh?.Dispose();
        _mesh = null;
        Section = [];
        _walls = [];
        _inferred = [];
    }

    public void Dispose()
    {
        Enabled = false;
        ClearReview();
        _material.Dispose();
    }
}
