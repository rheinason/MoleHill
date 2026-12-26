using MoleHill.Core.Engine;
using MoleHill.Core.Geometry;

namespace MoleHill.Core.Scan;

/// <summary>Measure vertical runs on the original observations and test roof islands independently of the roof fit.</summary>
public static partial class ScanBuildings
{
    private readonly record struct WallPoint(double X, double Y, double Height);
    private readonly record struct Run(P2 Start, P2 End, P2 Inward, double Angle, int Support);

    // A rounded crown can have two apparently straight opposing edges at raster resolution.
    // Its tangent planes point in many directions. A hipped or crossed roof shares axes with its walls.
    private static bool RoofAxesAgree(List<PlaneRegion> planes, double angle)
    {
        double aligned = 0, total = 0;
        foreach (PlaneRegion region in planes)
        {
            RoofPlane p = region.Plane;
            total += region.Area;
            if (p.X * p.X + p.Y * p.Y < .01 ||
                Math.Cos(4 * (Math.Atan2(p.Y, p.X) - angle)) >= .5) // within 15 degrees of either axis
                aligned += region.Area;
        }
        return aligned > total * .6;
    }

    private sealed class FacadeEvidence
    {
        private readonly ScanGround.Result _ground;
        private readonly ScanGrid _grid;
        private readonly int[] _labels;
        private readonly Dictionary<int, Candidate> _candidates;
        private readonly Options _options;
        private readonly double _unit;
        private readonly double _station;
        private readonly bool[] _observed;
        private readonly List<(double[] XY, double Area, double X0, double Y0, double X1, double Y1)> _hints = new();

        public FacadeEvidence(ScanGround.Result ground, int[] labels, Dictionary<int, Candidate> candidates, Options options, int vertices)
        {
            _ground = ground;
            _grid = ground.Surface;
            _labels = labels;
            _candidates = candidates;
            _options = options;
            _observed = new bool[vertices];
            // All distances follow the model units. A station is half a metre at the default 2 m minimum height.
            _unit = options.MinimumHeight * .5;
            _station = Math.Max(_grid.CellSize, .5 * _unit);
            foreach (double[] xy in options.FootprintHints)
            {
                options.CancellationToken.ThrowIfCancellationRequested();
                if (xy.Length < 6 || xy.Length % 2 != 0 || xy.Any(p => !double.IsFinite(p))) continue;
                var loop = new List<P2>(xy.Length / 2);
                for (int i = 0; i < xy.Length; i += 2) loop.Add(new P2(xy[i], xy[i + 1]));
                double area = Math.Abs(SignedArea(loop));
                if (!(area > 0) || !LoopsAreSimple(new() { loop }, _grid.CellSize * 1e-6)) continue;
                _hints.Add((xy, area, loop.Min(p => p.X), loop.Min(p => p.Y), loop.Max(p => p.X), loop.Max(p => p.Y)));
            }
        }

        public void CaptureCloud(ScanPointCloud cloud)
        {
            // A jump in the top raster is not a measured wall. Count only actual returns at different elevations.
            for (int i = 0; i < cloud.Count; i++)
            {
                if ((i & 4095) == 0) _options.CancellationToken.ThrowIfCancellationRequested();
                if (cloud.Classes?[i] is >= 2 and <= 5) continue;
                double x = cloud.Xyz[3 * i], y = cloud.Xyz[3 * i + 1];
                int node = NodeAt(_grid, x, y);
                if (node < 0 || cloud.Xyz[3 * i + 2] - _ground.Ground.Values[node] < .4 * _unit) continue;
                if (Nearby(node % _grid.Columns, node / _grid.Columns) is Candidate candidate)
                    Add(candidate, x, y, cloud.Xyz[3 * i + 2]);
            }
        }

        private Candidate? Nearby(int col, int row)
        {
            if (_candidates.TryGetValue(_labels[row * _grid.Columns + col], out Candidate? direct)) return direct;
            for (int r = Math.Max(0, row - 1); r <= Math.Min(_grid.Rows - 1, row + 1); r++)
                for (int c = Math.Max(0, col - 1); c <= Math.Min(_grid.Columns - 1, col + 1); c++)
                    if (_candidates.TryGetValue(_labels[r * _grid.Columns + c], out Candidate? neighbour))
                        return neighbour;
            return null;
        }

        public void CaptureTriangle(double[] xyz, int a, int b, int c, int col, int row)
        {
            if (Nearby(col, row) is not Candidate candidate) return;
            // Include the interior of coarse triangles. Otherwise a whole facade represented by
            // two triangles would contribute just four vertices at the ends of the wall.
            double span = 0;
            for (int k = 0; k < 3; k++)
                span = Math.Max(span, Math.Max(xyz[a + k], Math.Max(xyz[b + k], xyz[c + k])) -
                    Math.Min(xyz[a + k], Math.Min(xyz[b + k], xyz[c + k])));
            int steps = (int)Math.Clamp(Math.Ceiling(span / _station), 1, 64);
            if (steps == 1)
            {
                Observe(a);
                Observe(b);
                Observe(c);
                return;
            }
            for (int i = 0; i <= steps; i++)
                for (int j = 0; j <= steps - i; j++)
                {
                    double At(int k) => xyz[a + k] + ((xyz[b + k] - xyz[a + k]) * i + (xyz[c + k] - xyz[a + k]) * j) / steps;
                    Add(candidate, At(0), At(1), At(2));
                }

            void Observe(int index)
            {
                if (_observed[index / 3]) return;
                _observed[index / 3] = true;
                Add(candidate, xyz[index], xyz[index + 1], xyz[index + 2]);
            }
        }

        private void Add(Candidate candidate, double x, double y, double z)
        {
            int node = NodeAt(_grid, x, y);
            if (node < 0) return;
            double height = z - _ground.Ground.Values[node];
            if (double.IsFinite(height) && height > .4 * _unit)
                candidate.WallPoints.Add(new WallPoint(x, y, height));
        }

        private struct Column
        {
            private double _low, _high;
            private ulong _bands;

            public void Add(double height)
            {
                _low = _bands == 0 ? height : Math.Min(_low, height);
                _high = Math.Max(_high, height);
                _bands |= 1UL << (int)Math.Min(63, Math.Floor(height * 2));
            }

            public readonly bool Vertical => _high - _low >= 1.5 && System.Numerics.BitOperations.PopCount(_bands) >= 3;
        }

        private List<Run> Sweep(Candidate candidate)
        {
            var runs = new List<Run>();
            if (candidate.WallPoints.Count == 0) return runs;
            double x0 = _grid.NodeX(candidate.Nodes[0] % _grid.Columns);
            double y0 = _grid.NodeY(candidate.Nodes[0] / _grid.Columns);
            var cells = new Dictionary<(int Strip, int Station), Column>();
            var vertical = new List<(int Strip, int Station)>();
            for (int degrees = 0; degrees < 180; degrees += 2)
            {
                _options.CancellationToken.ThrowIfCancellationRequested();
                double angle = degrees * Math.PI / 180;
                double ux = Math.Cos(angle), uy = Math.Sin(angle);
                cells.Clear();
                foreach (WallPoint p in candidate.WallPoints)
                {
                    double x = p.X - x0, y = p.Y - y0;
                    var key = ((int)Math.Round((y * ux - x * uy) / _station), (int)Math.Floor((x * ux + y * uy) / _station));
                    cells.TryGetValue(key, out Column column);
                    column.Add(p.Height / _unit);
                    cells[key] = column;
                }
                vertical.Clear();
                foreach (var pair in cells)
                    if (pair.Value.Vertical) vertical.Add(pair.Key);
                vertical.Sort();
                for (int i = 0; i < vertical.Count;)
                {
                    int start = i++;
                    while (i < vertical.Count && vertical[i].Strip == vertical[start].Strip &&
                        vertical[i].Station <= vertical[i - 1].Station + 2) i++;
                    int support = i - start;
                    double length = (vertical[i - 1].Station + 1 - vertical[start].Station) * _station;
                    if (length < 5 * _unit || support < 4 || support * _station < .75 * length) continue;
                    double offset = vertical[start].Strip * _station, along = vertical[start].Station * _station;
                    P2 a = new(x0 + along * ux - offset * uy, y0 + along * uy + offset * ux);
                    P2 b = new(a.X + length * ux, a.Y + length * uy);
                    // Check the same higher side along the central 80% of the run.
                    int positive = 0, negative = 0;
                    for (int j = 0; j < 17; j++)
                    {
                        double t = (.1 + j * .05) * length;
                        double x = a.X + ux * t, y = a.Y + uy * t, reach = 1.2 * _unit;
                        if (!ScanGridSampling.TryHeight(_grid, x - uy * reach, y + ux * reach, out double left) ||
                            !ScanGridSampling.TryHeight(_grid, x + uy * reach, y - ux * reach, out double right)) continue;
                        if (left - right > 1.5 * _unit) positive++;
                        if (right - left > 1.5 * _unit) negative++;
                    }
                    if (Math.Max(positive, negative) < 12) continue;
                    P2 inward = positive > negative ? new(-uy, ux) : new(uy, -ux);
                    runs.Add(new Run(a, b, inward, angle, support));
                }
            }
            candidate.WallPoints.Clear();
            candidate.WallPoints.TrimExcess();
            return runs.OrderByDescending(r => r.Support).ToList();
        }

        private double? SupportedAngle(List<Run> runs, HashSet<int> inside)
        {
            var seen = new List<Run>();
            foreach (Run run in runs)
            {
                int count = 0;
                for (int j = 1; j <= 9; j++)
                {
                    double x = run.Start.X + (run.End.X - run.Start.X) * j / 10 + run.Inward.X * 1.2 * _unit;
                    double y = run.Start.Y + (run.End.Y - run.Start.Y) * j / 10 + run.Inward.Y * 1.2 * _unit;
                    if (inside.Contains(NodeAt(_grid, x, y))) count++;
                }
                if (count < 6) continue;
                foreach (Run other in seen)
                {
                    double dot = run.Inward.X * other.Inward.X + run.Inward.Y * other.Inward.Y;
                    if (!Faces(run, other) || !Faces(other, run)) continue;
                    bool corner = Math.Abs(dot) <= .174 && (Near(run.Start, other.Start) || Near(run.Start, other.End) ||
                        Near(run.End, other.Start) || Near(run.End, other.End));
                    bool opposite = dot < -.985 && Across(run, other) && Across(other, run);
                    if (corner || opposite)
                        return Math.Atan2(Math.Sin(run.Angle * 4) + Math.Sin(other.Angle * 4),
                            Math.Cos(run.Angle * 4) + Math.Cos(other.Angle * 4)) / 4;
                }
                seen.Add(run);
            }
            return null;

            bool Near(P2 a, P2 b) => Math.Pow(a.X - b.X, 2) + Math.Pow(a.Y - b.Y, 2) <= 4 * _unit * _unit;
            static bool Faces(Run a, Run b) =>
                ((b.Start.X - a.Start.X) + (b.End.X - a.Start.X)) * a.Inward.X +
                ((b.Start.Y - a.Start.Y) + (b.End.Y - a.Start.Y)) * a.Inward.Y > 0;
            bool Across(Run a, Run b)
            {
                double dx = (b.Start.X + b.End.X - a.Start.X - a.End.X) * .5;
                double dy = (b.Start.Y + b.End.Y - a.Start.Y - a.End.Y) * .5;
                return dx * a.Inward.X + dy * a.Inward.Y > 3 * _unit &&
                    Math.Abs(dx * a.Inward.Y - dy * a.Inward.X) < a.Support * _station * .4;
            }
        }

        public List<Candidate> Analyse(Candidate candidate, IndexedTriMesh scan)
        {
            _options.CancellationToken.ThrowIfCancellationRequested();
            var parts = new List<Candidate>();
            // A clipped scan edge can masquerade as a wall. Leave those candidates to the roof-only fit.
            if (candidate.Nodes.Any(OnBorder)) return parts;
            List<Run> runs = Sweep(candidate);
            if (runs.Count == 0 && _hints.Count == 0) return parts;
            candidate.WallAngle = SupportedAngle(runs, candidate.Nodes.ToHashSet());
            candidate.HasHint = Hint(candidate) >= 0;
            if (candidate.Nodes.Count * _grid.NodeArea < 2 * _options.MinimumArea) return parts;
            int left = candidate.Nodes.Min(n => n % _grid.Columns), bottom = candidate.Nodes.Min(n => n / _grid.Columns);
            int width = candidate.Nodes.Max(n => n % _grid.Columns) - left + 1;
            int height = candidate.Nodes.Max(n => n / _grid.Columns) - bottom + 1;
            int Local(int n) => (n / _grid.Columns - bottom) * width + n % _grid.Columns - left;
            var smooth = new bool[width * height];
            int reach = (int)Math.Clamp(Math.Round(.8 * _unit / _grid.CellSize), 1, Math.Max(width, height));
            foreach (int node in candidate.Nodes)
            {
                int col = node % _grid.Columns, row = node / _grid.Columns;
                if (col < reach || col >= _grid.Columns - reach || row < reach || row >= _grid.Rows - reach) continue;
                double z = _grid.Values[node];
                int flat = 0;
                bool Check(int delta)
                {
                    double a = _grid.Values[node - delta], b = _grid.Values[node + delta];
                    if (Math.Abs(a + b - 2 * z) < .3 * _unit) flat++;
                    return Math.Abs(a - z) < 1.4 * _unit && Math.Abs(b - z) < 1.4 * _unit;
                }
                smooth[Local(node)] = Check(reach) && Check(reach * _grid.Columns) &&
                    Check(reach * (_grid.Columns + 1)) && Check(reach * (_grid.Columns - 1)) && flat >= 3;
            }
            // Remove tiny islands before growing back across ridges. Restrict growth to the original
            // raised mask so a gap of measured ground always remains a gap.
            int[] cores = GridMorphology.Label(smooth, width, height, out var sizes, out _);
            float[] distance = GridMorphology.SquaredDistance(i => cores[i] >= 0 &&
                sizes[cores[i]] * _grid.NodeArea >= 1.5 * _unit * _unit, width, height, _options.CancellationToken);
            Array.Clear(smooth);
            foreach (int node in candidate.Nodes)
                smooth[Local(node)] = distance[Local(node)] <= (reach + .25) * (reach + .25);
            int[] islands = GridMorphology.Label(smooth, width, height, out var areas, out _);
            var byIsland = new Dictionary<int, Candidate>();
            foreach (int n in candidate.Nodes)
            {
                int island = islands[Local(n)];
                if (island < 0 || areas[island] * _grid.NodeArea < _options.MinimumArea) continue;
                if (!byIsland.TryGetValue(island, out Candidate? part))
                    byIsland.Add(island, part = new Candidate { Label = candidate.Label, Separated = true });
                part.Nodes.Add(n);
            }
            if (byIsland.Count < 2) return parts;
            var hints = new HashSet<int>();
            var accepted = new Dictionary<int, Candidate>();
            foreach (var pair in byIsland)
            {
                Candidate part = pair.Value;
                part.WallAngle = SupportedAngle(runs, part.Nodes.ToHashSet());
                int hint = Hint(part);
                part.HasHint = hint >= 0 && hints.Add(hint);
                if (part.WallAngle.HasValue || part.HasHint)
                {
                    accepted.Add(pair.Key, part);
                    parts.Add(part);
                }
            }
            if (parts.Count < 2) return parts;
            double adjoining = reach + .85 * _unit / _grid.CellSize;
            foreach (int n in candidate.Nodes)
                smooth[Local(n)] = distance[Local(n)] <= adjoining * adjoining;
            int[] extended = GridMorphology.Label(smooth, width, height, out _, out _);
            candidate.Adjoining = parts.Select(p => extended[Local(p.Nodes[0])]).Distinct().Count() < parts.Count;
            foreach (int face in candidate.Faces)
            {
                int a = scan.Faces[3 * face] * 3, b = scan.Faces[3 * face + 1] * 3, c = scan.Faces[3 * face + 2] * 3;
                int n = NodeAt(_grid, (scan.Vertices[a] + scan.Vertices[b] + scan.Vertices[c]) / 3,
                    (scan.Vertices[a + 1] + scan.Vertices[b + 1] + scan.Vertices[c + 1]) / 3);
                if (accepted.TryGetValue(islands[Local(n)], out Candidate? part)) part.Faces.Add(face);
            }
            return parts;
        }

        private bool OnBorder(int n) => n < _grid.Columns || n >= _grid.NodeCount - _grid.Columns ||
            n % _grid.Columns == 0 || n % _grid.Columns == _grid.Columns - 1 ||
            !_ground.Domain[n - 1] || !_ground.Domain[n + 1] || !_ground.Domain[n - _grid.Columns] || !_ground.Domain[n + _grid.Columns];

        // A hint can corroborate a measured roof, never supply elevation or introduce a new region.
        private int Hint(Candidate candidate)
        {
            if (_hints.Count == 0) return -1;
            double area = candidate.Nodes.Count * _grid.NodeArea;
            double left = _grid.NodeX(candidate.Nodes.Min(n => n % _grid.Columns));
            double right = _grid.NodeX(candidate.Nodes.Max(n => n % _grid.Columns));
            double bottom = _grid.NodeY(candidate.Nodes.Min(n => n / _grid.Columns));
            double top = _grid.NodeY(candidate.Nodes.Max(n => n / _grid.Columns));
            for (int i = 0; i < _hints.Count; i++)
            {
                var (xy, planArea, x0, y0, x1, y1) = _hints[i];
                if (left > x1 || right < x0 || bottom > y1 || top < y0) continue;
                if (planArea < area * .65 || planArea > area / .65) continue;
                int overlap = candidate.Nodes.Count(n => Geometry2D.PointInPolygon(_grid.NodeX(n % _grid.Columns),
                    _grid.NodeY(n / _grid.Columns), xy, xy.Length / 2));
                if (overlap * _grid.NodeArea >= Math.Max(area, planArea) * .65) return i;
            }
            return -1;
        }
    }
}
