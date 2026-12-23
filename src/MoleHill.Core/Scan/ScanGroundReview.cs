using MoleHill.Core.Analysis;
using MoleHill.Core.Engine;
using MoleHill.Core.Geometry;
using MoleHill.Core.Grading;
using MoleHill.Core.Processing;

namespace MoleHill.Core.Scan;

/// <summary>Reusable scan evidence and reversible plan edits for a direct ground TIN.</summary>
public sealed class ScanGroundReview
{
    public enum Action { Crop, Exclude, Remove, Restore }
    public sealed record Edit(Action Kind, double[] Plan);
    public sealed record Result(ScanGrid Surface, ScanGrid Ground, bool[] Inferred, IndexedTriMesh Mesh,
        int DomainNodes, int FilledNodes, int SuppliedNodes, IReadOnlyList<ScanWalls.Wall> Walls)
    {
        public IndexedTriMesh WithWalls(IReadOnlyCollection<int> accepted, double tolerance)
        {
            if (accepted.Count == 0) return Mesh;
            var rails = accepted.Distinct().OrderBy(i => i)
                .SelectMany(i => new[] { Walls[i].Top, Walls[i].Toe }).ToArray();
            var rebuilt = TerrainCurveRecovery.ConstrainReference(Mesh, rails, tolerance, out string? error)
                ?? throw new InvalidOperationException(error ?? "Could not insert the selected rails.");
            // Recovery inserts every original border as fixed edges, but an interior loop alone
            // does not tell the triangulator to remove its contents. Each new face is wholly on
            // one side of those edges, so test its centre against the original footprint.
            var footprint = new MeshHeightProjector(Mesh.Vertices, Mesh.VertexCount, Mesh.Faces, Mesh.FaceCount);
            int kept = 0;
            for (int f = 0; f < rebuilt.FaceCount * 3; f += 3)
            {
                int a = rebuilt.Faces[f] * 3, b = rebuilt.Faces[f + 1] * 3, c = rebuilt.Faces[f + 2] * 3;
                var xyz = rebuilt.Vertices;
                double x = (xyz[a] + xyz[b] + xyz[c]) / 3;
                double y = (xyz[a + 1] + xyz[b + 1] + xyz[c + 1]) / 3;
                if (!footprint.TryGetHeightExtremes(x, y, Ground.CellSize * 1e-7, out _, out _)) continue;
                if (kept * 3 != f) Array.Copy(rebuilt.Faces, f, rebuilt.Faces, kept * 3, 3);
                kept++;
            }
            if (kept == 0 || !MeshBoundaryLoopBuilder.TryBuildBoundaryLoopsIndexed(rebuilt.Faces, kept, out var after)
                || !MeshBoundaryLoopBuilder.TryBuildBoundaryLoopsIndexed(Mesh.Faces, Mesh.FaceCount, out var before)
                || before.Count != after.Count)
                throw new InvalidOperationException("The selected rails changed the ground border. Skip the last wall.");
            if (kept == rebuilt.FaceCount) return rebuilt;
            var compact = IndexedMeshTools.Compact(rebuilt.VertexCount, rebuilt.Faces, kept);
            return IndexedTriMesh.FromArrays(IndexedMeshTools.CompactDoubleData(rebuilt.Vertices, 3,
                compact.NewToOld, compact.VertexCount), compact.Faces);
        }
    }

    private readonly ScanGround.Result _base;
    private readonly ScanGrid? _supplied;
    private readonly bool[]? _gaps;
    private readonly ScanGrid _lowered;

    public ScanGroundReview(ScanGrid surface, ScanGrid? supplied, bool[]? gaps, ScanTerrainPipeline.Options options)
    {
        if (gaps != null && gaps.Length != surface.NodeCount ||
            supplied != null && (supplied.Columns != surface.Columns || supplied.Rows != surface.Rows ||
            supplied.CellSize != surface.CellSize || supplied.OriginX != surface.OriginX || supplied.OriginY != surface.OriginY))
            throw new ArgumentException("Scan evidence must use the same grid.");
        _base = ScanGround.FromSurface(surface, options.Ground);
        if (supplied != null)
            _base = ScanGround.WithClassifiedGround(_base, supplied, options.Ground);
        _supplied = supplied;
        _gaps = gaps;
        _lowered = ScanGroundCleaner.Lower(_base, Array.Empty<double[]>(), options.StandingObjectWidth,
            options.StandingObjectHeight, options.StandingObjectMaximumHeight, options.Ground.CancellationToken).Grid;
    }

    public static ScanGroundReview Capture(IndexedTriMesh mesh, ScanColourSource? colours, ScanPointCloud? cloud,
        ScanTerrainPipeline.Options options)
    {
        var filter = options.Ground;
        double cell = filter.CellSize > 0 ? filter.CellSize :
            cloud?.AutomaticCellSize() ?? ScanRasterizer.AutomaticCellSize(mesh);
        if (cloud != null)
        {
            var bins = cloud.Rasterize(cell, filter.CancellationToken);
            return new(bins.Top, bins.ClassifiedGround, null, options);
        }
        var raster = ScanRasterizer.Rasterize(mesh, cell, filter.CancellationToken, colours);
        return new(raster.Top, null, raster.Filled, options);
    }

    public Result Build(IReadOnlyList<Edit> edits, double spacing, ScanWalls.Options? walls = null,
        CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        var grid = _base.Ground;
        var domain = (bool[])_base.Domain.Clone();
        var known = new bool[grid.NodeCount];
        var observed = new bool[grid.NodeCount];
        var heights = (double[])grid.Values.Clone();
        var blocked = edits.Any(e => e.Kind is Action.Crop or Action.Exclude) ? new bool[grid.NodeCount] : null;
        bool Supplied(int i) => _supplied != null && double.IsFinite(_supplied.Values[i]);
        for (int i = 0; i < grid.NodeCount; i++)
        {
            observed[i] = _base.IsGround[i] && _gaps?[i] != true && _lowered.Values[i] == heights[i];
            known[i] = observed[i] || Supplied(i);
        }

        foreach (var edit in edits)
        {
            var p = edit.Plan;
            if (p.Length < 6 || p.Length % 2 != 0 || p.Any(v => !double.IsFinite(v)) ||
                Geometry2D.SignedArea(p, p.Length / 2) == 0 || Geometry2D.ClosedPolylineSelfIntersects(p, p.Length / 2))
                throw new ArgumentException("Draw a simple area in plan with at least three corners.");
            int hits = 0;
            // Intersect each row once. The half-open spans give shared boundaries one owner.
            var crossings = new List<double>();
            for (int row = 0; row < grid.Rows; row++)
            {
                token.ThrowIfCancellationRequested();
                crossings.Clear();
                double y = grid.NodeY(row);
                for (int a = p.Length - 2, b = 0; b < p.Length; a = b, b += 2)
                    if ((p[a + 1] > y) != (p[b + 1] > y))
                        crossings.Add(p[a] + (p[b] - p[a]) * ((y - p[a + 1]) / (p[b + 1] - p[a + 1])));
                crossings.Sort();
                int edge = 0;
                for (int col = 0; col < grid.Columns; col++)
                {
                    int i = row * grid.Columns + col;
                    if (!domain[i]) continue;
                    while (edge < crossings.Count && crossings[edge] <= grid.NodeX(col)) edge++;
                    bool inside = (edge & 1) != 0;
                    if (edit.Kind == Action.Crop ? inside : !inside) continue;
                    if (edit.Kind is Action.Crop or Action.Exclude)
                    {
                        domain[i] = false;
                        blocked![i] = true;
                    }
                    else
                    {
                        // Never replace a supplied ground return with the roof above it.
                        if (Supplied(i)) continue;
                        bool restore = edit.Kind == Action.Restore;
                        if (restore && (!double.IsFinite(_base.Surface.Values[i]) || _gaps?[i] == true)) continue;
                        known[i] = observed[i] = restore;
                        if (restore) heights[i] = _base.Surface.Values[i];
                    }
                    hits++;
                }
            }
            if (hits == 0 && edit.Kind != Action.Crop)
                throw new InvalidOperationException("No editable ground samples in this region. Undo the last edit.");
        }

        int total = 0, suppliedCount = 0, fills = 0;
        var inferred = new bool[grid.NodeCount];
        for (int i = 0; i < grid.NodeCount; i++)
        {
            if (!domain[i])
            {
                observed[i] = known[i] = false;
                continue;
            }
            total++;
            if (Supplied(i)) suppliedCount++;
            if (!known[i]) { inferred[i] = true; fills++; }
        }
        if (total == fills)
            throw new InvalidOperationException("No ground anchors remain. Undo the edit or increase the raster cell.");
        if (blocked != null)
        {
            GridMorphology.Label(domain, grid.Columns, grid.Rows, out var sizes, out _);
            if (sizes.Count > 1)
                throw new InvalidOperationException("This edit divides the site. Undo it and crop to one connected area first.");
        }
        var ground = grid.WithValues(HarmonicFill.Fill(heights, known, domain, grid.Columns, grid.Rows, token));
        token.ThrowIfCancellationRequested();
        var mesh = ScanGroundMesher.Mesh(ground, spacing, blocked);
        if (mesh.IsEmpty)
            throw new InvalidOperationException("No connected mesh at this spacing. Try a smaller ground spacing or undo the edit.");
        var candidates = walls == null ? Array.Empty<ScanWalls.Wall>() :
            ScanWalls.Trace(ground, walls with { CancellationToken = token }, mesh, observed);
        return new(_base.Surface, ground, inferred, mesh, total, fills, suppliedCount, candidates);
    }
}
