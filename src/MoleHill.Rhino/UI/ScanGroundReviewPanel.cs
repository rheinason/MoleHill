using Eto.Drawing;
using Eto.Forms;
using MoleHill.Core.Analysis;
using MoleHill.Core.Engine;
using MoleHill.Core.Scan;
using MoleHill.Rhino.Services;
using MoleHill.Shared;
using Rhino;
using Rhino.Geometry;
using Rhino.Input;
using Rhino.Input.Custom;
using Rhino.UI;
using EditKind = MoleHill.Core.Scan.ScanGroundReview.Action;

namespace MoleHill.Rhino.UI;

/// <summary>Command-owned ground review. Only the service writes to the document after acceptance.</summary>
internal sealed class ScanGroundReviewPanel : Form
{
    internal enum Outcome { Cancel, Create, Export }
    private readonly RhinoDoc _doc;
    private readonly ModelUnitContext _units;
    private readonly ScanToTerrainSettings _settings;
    private readonly ScanGroundPreview _preview;
    private readonly Func<ScanTerrainPipeline.Options, CancellationToken, Task<ScanGroundReview>> _capture;
    private readonly Label _status = Note("Reading the scan…");
    private readonly Label _stats = Note("The largest connected ground region will be kept.");
    private readonly Button _create = new() { Text = "Create terrain", Enabled = false };
    private readonly Button _run = new() { Text = "Update" };
    private readonly Button _undo = new() { Text = "Undo edit", Enabled = false };
    private readonly CheckBox _source = new() { Text = "Show scan", Checked = false };
    private readonly CheckBox _fill = new() { Text = "Inferred ground", Checked = true };
    private readonly CheckBox _walls = new() { Text = "Find wall pairs" };
    private readonly DropDown _list = new() { Width = 240 };
    private readonly Button _use = new() { Text = "Use wall" };
    private readonly Button _zoom = new() { Text = "Zoom" };
    private readonly Slider _section = new() { MinValue = 0, MaxValue = 1000, Value = 500 };
    private readonly Drawable _profile = new() { Height = 95 };
    private readonly Label _range = Note("");
    private readonly List<ScanGroundReview.Edit> _edits = new();
    private readonly DynamicLayout _controls = new() { Spacing = UiMetrics.DialogGap };
    private ScanGroundReview? _evidence;
    private ScanGroundReview.Result? _review;
    private MeshHeightProjector? _projector;
    private CancellationTokenSource? _running;
    private bool _closed, _ending, _ready;
    private double[] _scanZ = [], _meshZ = [];
    private double _min, _max;
    public IndexedTriMesh PreviewMesh { get; private set; } = IndexedTriMesh.Empty;

    public ScanGroundReviewPanel(RhinoDoc doc, Guid? source, string name, ModelUnitContext units,
        Func<ScanTerrainPipeline.Options, CancellationToken, Task<ScanGroundReview>> capture)
    {
        _doc = doc;
        _units = units;
        _capture = capture;
        _settings = ScanToTerrainSettings.ReviewDefaults(units);
        _preview = new(doc.RuntimeSerialNumber, source);
        Title = "Scan to Terrain — " + name;
        Owner = RhinoEtoApp.MainWindowForDocument(doc);
        this.UseRhinoStyle();
        ShowInTaskbar = false;
        Size = new Size(490, 795);
        MinimumSize = new Size(450, 510);
        Padding = UiMetrics.DialogPadding;
        var view = Group("Ground");
        view.AddRow(Row(_source, _fill));
        view.AddRow(_stats);
        view.AddRow(_section);
        view.AddRow(_profile);
        view.AddRow(_range);
        _section.ValueChanged += (_, _) => RefreshSection();
        _profile.Paint += (_, e) => PaintSection(e.Graphics);
        _source.CheckedChanged += (_, _) => RefreshView();
        _fill.CheckedChanged += (_, _) => RefreshView();

        var local = Group("Correct ground");
        local.AddRow(Note("Draw a region in plan. Enter closes it. Crop keeps the inside. Remove object fills from nearby ground."));
        local.AddRow(Row(EditButton("Crop", EditKind.Crop), EditButton("Exclude", EditKind.Exclude), _undo));
        local.AddRow(Row(EditButton("Keep ground", EditKind.Restore), EditButton("Remove object", EditKind.Remove)));
        _undo.Click += (_, _) =>
        {
            if (_edits.Count == 0) return;
            _edits.RemoveAt(_edits.Count - 1);
            Rebuild();
        };
        var walls = Group("Walls");
        walls.AddRow(Row(_walls, _zoom, _use));
        walls.AddRow(_list);
        walls.AddRow(Note("Yellow marks the selected pair. Only pairs marked Use shape the terrain. Ground edits reset wall choices."));
        _walls.CheckedChanged += (_, _) => Rebuild();
        _list.SelectedIndexChanged += (_, _) => RefreshView();
        _zoom.Click += (_, _) =>
        {
            if (_review == null || _list.SelectedIndex < 0) return;
            var xyz = _review.Walls[_list.SelectedIndex].Top;
            var box = new BoundingBox(Enumerable.Range(0, xyz.Length / 3)
                .Select(i => new Point3d(xyz[3 * i], xyz[3 * i + 1], xyz[3 * i + 2])));
            box.Inflate(_units.FromMeters(5));
            _doc.Views.ActiveView?.ActiveViewport.ZoomBoundingBox(box);
            _doc.Views.Redraw();
        };
        _use.Click += (_, _) =>
        {
            int i = _list.SelectedIndex;
            if (i < 0 || _review == null) return;
            if (!_preview.Accepted.Add(i)) _preview.Accepted.Remove(i);
            Rebuild(railsOnly: true);
        };

        var options = new DynamicLayout { Spacing = UiMetrics.DialogGap };
        var lower = new CheckBox { Text = "Lower small standing objects", Checked = false };
        lower.CheckedChanged += (_, _) =>
        {
            _settings.LowerSmallObjects = lower.Checked == true;
            _evidence = null;
            Rebuild();
        };
        options.AddRow(lower);
        Field("Raster cell (0 = automatic)", _settings.RasterCell, 0, x => _settings.RasterCell = x, true);
        Field("Ground spacing", _settings.GroundSpacing, doc.ModelAbsoluteTolerance, x => _settings.GroundSpacing = x, false);
        Field("Largest object width", _settings.LargestObject, units.FromMeters(2), x => _settings.LargestObject = x, true);
        _controls.AddRow(new Expander { Header = "Ground settings", Content = options });
        _controls.AddRow(Note("Create terrain uses the preview as an Exact TIN Mesh. Export curves opens the original extraction tools on the unedited scan."));
        var export = new Button { Text = "Export curves…" };
        var cancel = new Button { Text = "Cancel" };
        export.Click += (_, _) => Post(Outcome.Export);
        cancel.Click += (_, _) => Post(Outcome.Cancel);
        _create.Click += (_, _) => { if (_ready) Post(Outcome.Create); };
        _run.Click += (_, _) =>
        {
            if (_running == null) Rebuild();
            else { _running.Cancel(); _status.Text = "Stopping…"; }
        };
        var scroll = new Scrollable { Content = _controls, ExpandContentWidth = true };
        UiControls.DisableHorizontalScrolling(scroll);
        var shell = new DynamicLayout { Spacing = UiMetrics.DialogGap };
        shell.Add(scroll, yscale: true);
        shell.AddRow(_status);
        shell.AddRow(Row(_run, export, cancel, _create));
        Content = shell;
        Shown += (_, _) => { _preview.Enabled = true; Rebuild(); };
        Closed += (_, _) =>
        {
            _closed = true;
            _running?.Cancel();
            _preview.Dispose();
            _doc.Views.Redraw();
            if (!_ending) Post(Outcome.Cancel);
        };

        void Field(string label, double value, double min, Action<double> set, bool recapture)
        {
            var field = new NumberField
            {
                Unit = units.Abbreviation, MinValue = min, Value = value, Width = 130,
                Increment = units.FromMeters(.05)
            };
            field.ValueChanged += (_, _) =>
            {
                if (field.Value == value) return;
                value = field.Value;
                set(value);
                if (recapture) _evidence = null;
                InvalidateResult();
                _status.Text = "Settings changed. Update to refresh the ground.";
            };
            options.AddRow(new Label { Text = label }, field);
        }
    }

    private DynamicLayout Group(string title)
    {
        var grid = new DynamicLayout { Padding = UiMetrics.SpaceMedium, Spacing = UiMetrics.DialogGap };
        _controls.AddRow(new GroupBox { Text = title, Content = grid });
        return grid;
    }

    private static Label Note(string text) => new() { Text = text, Width = 350, Wrap = WrapMode.Word };

    private static StackLayout Row(params Control[] controls)
    {
        var row = new StackLayout { Orientation = Orientation.Horizontal, Spacing = UiMetrics.DialogSpacing };
        foreach (var control in controls) row.Items.Add(control);
        return row;
    }

    private static Button EditButton(string text, EditKind kind)
    {
        var button = new Button { Text = text };
        button.Click += (_, _) => Post(kind);
        return button;
    }

    private static void Post(object request) => GetBaseClass.PostCustomMessage(request);

    public Outcome ShowAndWait()
    {
        Show();
        try
        {
            while (!_closed)
            {
                using var get = new GetOption();
                get.SetCommandPrompt("Scan to Terrain — review ground, Enter creates a ready terrain, Esc cancels");
                get.AcceptNothing(true);
                get.AcceptCustomMessage(true);
                var result = get.Get();
                if (result == GetResult.Nothing)
                {
                    if (_ready) return Outcome.Create;
                    continue;
                }
                if (result != GetResult.CustomMessage) break;
                if (get.CustomMessage() is Outcome choice)
                {
                    if (choice != Outcome.Create || _ready) return choice;
                }
                else if (get.CustomMessage() is EditKind action && _running == null)
                {
                    Enabled = false;
                    try
                    {
                        using var draw = new GetPolyline { MinPointCount = 3, FirstPointPrompt = "First corner of review region" };
                        if (draw.Get(out var line) != global::Rhino.Commands.Result.Success || _closed) continue;
                        int count = line.IsClosed ? line.Count - 1 : line.Count;
                        _edits.Add(new(action, line.Take(count).SelectMany(p => new[] { p.X, p.Y }).ToArray()));
                        Rebuild();
                    }
                    finally { if (!_closed) Enabled = true; }
                }
            }
            return Outcome.Cancel;
        }
        finally
        {
            _ending = true;
            if (!_closed) Close();
        }
    }

    private void InvalidateResult()
    {
        _ready = _create.Enabled = false;
        _review = null;
        _projector = null;
        _preview.ClearReview();
        _scanZ = _meshZ = [];
        _profile.Invalidate();
        _stats.Text = "The largest connected ground region will be kept.";
        _range.Text = "";
        _preview.Accepted.Clear();
        _list.Items.Clear();
        RefreshView();
    }

    private async void Rebuild(bool railsOnly = false)
    {
        if (_closed || _running != null) return;
        using var operation = new CancellationTokenSource();
        var token = operation.Token;
        _running = operation;
        _controls.Enabled = _create.Enabled = _ready = false;
        _run.Text = "Stop";
        try
        {
            int selected = railsOnly ? _list.SelectedIndex : 0;
            if (!railsOnly) InvalidateResult();
            _status.Text = "Finding ground…";
            var options = _settings.Pipeline(_units, token, _ => { }, _ => { });
            _evidence ??= await _capture(options, token);
            token.ThrowIfCancellationRequested();
            _status.Text = railsOnly ? "Inserting wall rails…" : "Building the ground mesh…";
            var evidence = _evidence;
            var walls = _walls.Checked == true ? options.Walls : null;
            var edits = _edits.ToArray();
            var review = _review ?? await Task.Run(() => evidence.Build(edits, options.GroundSpacing, walls, token), token);
            token.ThrowIfCancellationRequested();
            _review = review;
            var accepted = _preview.Accepted.ToArray();
            var prepared = await Task.Run(() =>
            {
                var mesh = review.WithWalls(accepted, options.PlanTolerance);
                token.ThrowIfCancellationRequested();
                return (Mesh: mesh, Index: new MeshHeightProjector(mesh.Vertices, mesh.VertexCount, mesh.Faces, mesh.FaceCount));
            }, token);
            if (_closed || token.IsCancellationRequested) return;
            PreviewMesh = prepared.Mesh;
            _projector = prepared.Index;
            _preview.Update(review, TerrainCurveExtractionPreview.MeshOf(PreviewMesh));
            _list.Items.Clear();
            for (int i = 0; i < review.Walls.Count; i++)
            {
                var wall = review.Walls[i];
                string use = _preview.Accepted.Contains(i) ? "Use" : "Skip";
                _list.Items.Add($"{use} {i + 1} · {wall.Length:G4} {_units.Abbreviation} long · {wall.MeanHeight:G4} {_units.Abbreviation} step");
            }
            if (review.Walls.Count > 0) _list.SelectedIndex = selected;
            _stats.Text = $"{PreviewMesh.FaceCount:N0} faces · {review.FilledNodes / (double)review.DomainNodes:P1} inferred · {review.SuppliedNodes:N0} supplied ground cells · largest connected region";
            _status.Text = $"Ready · {_edits.Count} edits · {accepted.Length} of {review.Walls.Count} wall pairs in use";
            RefreshSection();
            RefreshView();
            _ready = _create.Enabled = true;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { if (!_closed) _status.Text = ex.Message; }
        finally
        {
            _running = null;
            if (!_closed)
            {
                if (token.IsCancellationRequested) _status.Text = "Stopped. Update to restart.";
                _controls.Enabled = true;
                _undo.Enabled = _edits.Count > 0;
                _run.Text = "Update";
            }
        }
    }

    private void RefreshView()
    {
        _preview.ShowScan = _source.Checked == true || _review == null;
        _preview.ShowFill = _fill.Checked == true;
        _preview.Selected = _list.SelectedIndex;
        _zoom.Enabled = _use.Enabled = _list.Enabled = _review != null && _preview.Selected >= 0;
        _use.Text = _preview.Accepted.Contains(_preview.Selected) ? "Skip wall" : "Use wall";
        _doc.Views.Redraw();
    }

    private void RefreshSection()
    {
        if (_review == null || _projector == null) return;
        var grid = _review.Surface;
        int row = (int)Math.Round(_section.Value * (grid.Rows - 1) / 1000.0);
        int count = Math.Min(1600, grid.Columns);
        _scanZ = new double[count];
        _meshZ = new double[count];
        var lines = new List<Line>();
        Point3d last = Point3d.Unset;
        double y = grid.NodeY(row);
        _min = double.PositiveInfinity;
        _max = double.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            int column = (int)Math.Round(i * (grid.Columns - 1.0) / (count - 1));
            double x = grid.NodeX(column);
            _scanZ[i] = grid[column, row];
            bool hit = _projector.TryProjectZ(x, y, 0, grid.CellSize * 1e-6, out double z, out _);
            _meshZ[i] = hit ? z : double.NaN;
            var point = hit ? new Point3d(x, y, z) : Point3d.Unset;
            if (point.IsValid && last.IsValid) lines.Add(new Line(last, point));
            last = point;
            Include(_scanZ[i]);
            Include(_meshZ[i]);
        }
        _preview.Section = lines.ToArray();
        _range.Text = double.IsFinite(_min)
            ? $"Scan (orange) / terrain (blue) · Z {_min:G5} to {_max:G5} {_units.Abbreviation}"
            : "Section outside scan";
        _profile.Invalidate();
        _doc.Views.Redraw();

        void Include(double value)
        {
            if (!double.IsFinite(value)) return;
            _min = Math.Min(_min, value);
            _max = Math.Max(_max, value);
        }
    }

    private void PaintSection(Graphics graphics)
    {
        if (_scanZ.Length < 2 || !double.IsFinite(_min)) return;
        Draw(_scanZ, UiTheme.StatusWarning);
        Draw(_meshZ, UiTheme.FocusRing);

        void Draw(double[] z, Color colour)
        {
            float step = (_profile.Width - 1f) / (z.Length - 1);
            using var pen = new Pen(colour, 2);
            for (int i = 1; i < z.Length; i++)
                if (double.IsFinite(z[i - 1]) && double.IsFinite(z[i]))
                    graphics.DrawLine(pen, (i - 1) * step, Y(z[i - 1]), i * step, Y(z[i]));
        }

        float Y(double z) => _max == _min ? _profile.Height / 2f :
            (float)(4 + (_max - z) / (_max - _min) * (_profile.Height - 8));
    }
}
