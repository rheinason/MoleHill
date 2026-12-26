namespace MoleHill.Core.Scan;

/// <summary>
/// Traces retaining walls as one centre line each: where the scan falls steepest, if the ground behind stands
/// higher than the ground in front. The two levels are read from ground up to <see cref="Settings.Reach"/> away
/// and carried to the line, so a hedge on a wall or a car in front of it hides neither the wall nor its height.
/// Both rails are set off from the one line, so they cannot disagree.
/// </summary>
internal static class ScanWallTracer
{
    public sealed record Settings
    {
        /// <summary>How far to look past what hides the ground on either side.</summary>
        public double Reach { get; init; } = 3.0;
        /// <summary>Length of ground a level is read from.</summary>
        public double Base { get; init; } = 1.25;
        /// <summary>Least fall per metre at the line: a gentler one is a bank.</summary>
        public double Steepest { get; init; } = 0.75;
        /// <summary>Widest band the step may be blurred over.</summary>
        public double Width { get; init; } = 2.0;
        /// <summary>Longest gap in a line that is carried across.</summary>
        public double Gap { get; init; } = 1.5;
        /// <summary>Ground a wall holds must stay up this far behind it: farther than a car is long.</summary>
        public double Holds { get; init; } = 5.0;
        /// <summary>Steepest the ground may lean back towards a wall's foot, or away behind its top.</summary>
        public double Lean { get; init; } = 0.1;
        /// <summary>A wall has made ground on one side at least: how uneven its smoother side may be. Rock is rougher on both.</summary>
        public double Uneven { get; init; } = 0.03;
        /// <summary>The same over a patch of ground <see cref="Patch"/> wide beside the line, which rock, rubble and the guesswork a scan makes of water do not pass.</summary>
        public double Rough { get; init; } = 0.06;
        /// <summary>Rough ground does hold walls, but there a line must prove itself: each metre it runs straight beyond the shortest wall allows this much more.</summary>
        public double RoughPerMetre { get; init; } = 0.01;
        /// <summary>Roughest ground a wall is believed in, however long the line.</summary>
        public double Roughest { get; init; } = 0.1;
        /// <summary>Width of the patch that roughness is read from.</summary>
        public double Patch { get; init; } = 2.5;
        /// <summary>Most a wall may turn, in radians per metre over its length: more is a rock ledge or the rim of a shrub.</summary>
        public double Turning { get; init; } = 0.5;
        /// <summary>Spacing the scan is read at, whatever its own: finer only adds noise to the line.</summary>
        public double Spacing { get; init; } = 0.25;
    }

    /// <summary>One place on a wall: position, unit direction downhill, levels behind and in front, plan width,
    /// and how uneven the smoother side's ground is.</summary>
    internal readonly record struct Spot(int Node, double X, double Y, double Nx, double Ny, double High, double Low, double Width, double Uneven)
    {
        public double Height => High - Low;
    }

    /// <summary>A wall's spots in order.</summary>
    internal static List<List<Spot>> Lines(ScanGround.Result ground, double minimumHeight, double minimumLength, Settings settings, CancellationToken token)
    {
        Spot?[] spots = Find(ground, minimumHeight, settings, token);
        List<List<Spot>> lines = Link(spots, ground.Surface, minimumLength, settings);
        lines.RemoveAll(line => Roughness(line, ground, settings) > Allowed(line, minimumLength, settings));
        return lines;
    }

    public static IReadOnlyList<ScanWalls.Wall> Trace(ScanGround.Result ground, ScanWalls.Options options, Settings? settings = null)
    {
        settings ??= new Settings();
        ground = Coarser(ground, (int)Math.Round(settings.Spacing / ground.Surface.CellSize));
        var walls = new List<ScanWalls.Wall>();
        foreach (List<Spot> line in Lines(ground, options.MinimumHeight, options.MinimumLength, settings, options.CancellationToken))
        {
            (double[] centre, double[] high, double[] low, double half) = Centre(line, ground.Surface.CellSize);
            if (!ScanAlignmentFitter.FitOffset(centre, high, low, half, ground.Surface.CellSize, options.PlanTolerance, options.VerticalTolerance,
                options.CancellationToken, out var topCurve, out var toeCurve, options.ReportRejected))
                continue;
            if (Turn(topCurve.PointsXyz) > settings.Turning * Length(topCurve.PointsXyz))
            {
                options.ReportRejected?.Invoke("Turns too much to be a wall");
                continue;
            }
            double length = (Length(topCurve.PointsXyz) + Length(toeCurve.PointsXyz)) / 2;
            if (length < options.MinimumLength)
                continue;
            walls.Add(new ScanWalls.Wall
            {
                TopCurve = topCurve, ToeCurve = toeCurve, Length = length,
                Top = Processing.TerrainCurveRecovery.SimplifyOpen(topCurve.PointsXyz, options.PlanTolerance * .1, options.VerticalTolerance * .1),
                Toe = Processing.TerrainCurveRecovery.SimplifyOpen(toeCurve.PointsXyz, options.PlanTolerance * .1, options.VerticalTolerance * .1),
                MeanHeight = line.Average(s => s.Height), MinimumHeight = line.Min(s => s.Height), MaximumHeight = line.Max(s => s.Height),
            });
        }
        return walls;
    }

    /// <summary>The same ground read every <paramref name="step"/> nodes, each the mean of its block.</summary>
    private static ScanGround.Result Coarser(ScanGround.Result ground, int step)
    {
        if (step <= 1)
            return ground;
        ScanGrid grid = ground.Surface;
        int columns = grid.Columns / step, rows = grid.Rows / step;
        var values = new double[columns * rows];
        bool[] isGround = new bool[values.Length], domain = new bool[values.Length];
        Parallel.For(0, rows, row =>
        {
            for (int column = 0; column < columns; column++)
            {
                double sum = 0;
                int count = 0, seen = 0, inside = 0;
                for (int j = row * step; j < (row + 1) * step; j++)
                    for (int i = column * step; i < (column + 1) * step; i++)
                    {
                        int node = j * grid.Columns + i;
                        if (double.IsFinite(grid.Values[node])) { sum += grid.Values[node]; count++; }
                        if (ground.IsGround[node]) seen++;
                        if (ground.Domain[node]) inside++;
                    }
                int at = row * columns + column;
                values[at] = count > 0 ? sum / count : double.NaN;
                isGround[at] = seen == step * step;
                domain[at] = inside == step * step;
            }
        });
        double shift = (step - 1) * .5 * grid.CellSize;
        var surface = new ScanGrid(grid.OriginX + shift, grid.OriginY + shift, grid.CellSize * step, columns, rows, values);
        return new ScanGround.Result
        {
            Surface = surface, Ground = surface, Domain = domain, IsGround = isGround, ObjectCount = ground.ObjectCount, StepCount = ground.StepCount,
            DomainArea = ground.DomainArea, FilledArea = ground.FilledArea,
        };
    }

    private static Spot?[] Find(ScanGround.Result ground, double minimumHeight, Settings settings, CancellationToken token)
    {
        ScanGrid grid = ground.Surface;
        int columns = grid.Columns, rows = grid.Rows;
        double cell = grid.CellSize;
        double[] z = Smooth(grid.Values, columns, rows, Math.Max(0, (int)Math.Round(.25 / cell)));
        var fall = new (double X, double Y, double Size)[z.Length];
        Parallel.For(1, rows - 1, new ParallelOptions { CancellationToken = token }, row =>
        {
            for (int column = 1; column < columns - 1; column++)
            {
                int node = row * columns + column;
                double gx = (z[node - 1] - z[node + 1]) / (2 * cell), gy = (z[node - columns] - z[node + columns]) / (2 * cell);
                double size = Math.Sqrt(gx * gx + gy * gy);
                if (double.IsFinite(size) && size > 0)
                    fall[node] = (gx / size, gy / size, size);
            }
        });
        var spots = new Spot?[z.Length];
        int margin = 2 + (int)Math.Ceiling(.5 / cell);
        Parallel.For(margin, Math.Max(margin, rows - margin), new ParallelOptions { CancellationToken = token }, row =>
        {
            for (int column = margin; column < columns - margin; column++)
            {
                int node = row * columns + column;
                (double nx, double ny, double size) = fall[node];
                if (size < settings.Steepest || !ground.Domain[node])
                    continue;
                double behind = Size(column - nx, row - ny), ahead = Size(column + nx, row + ny);
                if (!(size >= behind) || !(size > ahead))
                    continue;
                double bend = behind - 2 * size + ahead, shift = bend < 0 ? Math.Clamp(.5 * (behind - ahead) / bend, -.5, .5) : 0;
                double x = column + shift * nx, y = row + shift * ny;
                if (Levels(x, y, nx, ny, size) is (double high, double low, double width, double uneven))
                    spots[node] = new Spot(node, grid.OriginX + x * cell, grid.OriginY + y * cell, nx, ny, high, low, width, uneven);
            }
        });
        return spots;

        double Size(double x, double y)
        {
            int i = (int)x, j = (int)y, at = j * columns + i;
            double tx = x - i, ty = y - j;
            return (fall[at].Size * (1 - tx) + fall[at + 1].Size * tx) * (1 - ty) + (fall[at + columns].Size * (1 - tx) + fall[at + columns + 1].Size * tx) * ty;
        }

        // The ground's height at a place, or NaN where the scan shows something else (or nothing).
        double Height(double x, double y, bool anything = false)
        {
            int i = (int)Math.Floor(x), j = (int)Math.Floor(y);
            if (i < 0 || j < 0 || i + 1 >= columns || j + 1 >= rows)
                return double.NaN;
            int at = j * columns + i;
            if (!anything && !(ground.IsGround[at] && ground.IsGround[at + 1] && ground.IsGround[at + columns] && ground.IsGround[at + columns + 1]))
                return double.NaN;
            double tx = x - i, ty = y - j;
            return (z[at] * (1 - tx) + z[at + 1] * tx) * (1 - ty) + (z[at + columns] * (1 - tx) + z[at + columns + 1] * tx) * ty;
        }

        (double High, double Low, double Width, double Uneven)? Levels(double x, double y, double nx, double ny, double size)
        {
            // Off the step: where the fall has died down to a quarter of what it is at the line.
            double End(int side)
            {
                double last = Height(x, y, true);
                for (int k = 1; k * cell <= settings.Width; k++)
                {
                    double next = Height(x + side * k * nx, y + side * k * ny, true);
                    if (!double.IsFinite(next) || (last - next) * side / cell < Math.Max(size * .25, .2))
                        return (k - 1) * cell;
                    last = next;
                }
                return double.PositiveInfinity;
            }
            double back = End(-1), front = End(1);
            if (!(back + front <= settings.Width))
                return null;
            if (Side(-1, back) is not (double high, double highSlope, double roughBehind) || Side(1, front) is not (double low, _, double roughFront))
                return null;
            // A steady slope is not a step: both sides' own fall is carried to the line.
            if (high - low < minimumHeight)
                return null;
            // A wall holds ground up. What drops away again behind it is a car, a planter or a wall standing free.
            for (double d = back + cell; d <= settings.Holds; d += cell)
                if (Height(x - d / cell * nx, y - d / cell * ny, true) < high + d * Math.Min(0, highSlope) - (high - low) * .5)
                    return null;
            // Another rise between here and the ground behind is nearer to being the wall; this one is what stands before it.
            double from = Height(x - back / cell * nx, y - back / cell * ny, true), climbed = 0, lowest = from;
            for (int k = 1; back + k * cell <= settings.Reach; k++)
            {
                double px = x - (back / cell + k) * nx, py = y - (back / cell + k) * ny, here = Height(px, py, true);
                if (!double.IsFinite(here))
                    break;
                lowest = Math.Min(lowest, here);
                climbed = Math.Max(climbed, here - lowest - k * cell * Math.Max(0, highSlope));
                if (double.IsFinite(Height(px, py)))
                    break;
            }
            return climbed > minimumHeight * .5 ? null : (high, low, Math.Max(cell * .5, Math.Min(back + front, settings.Width) * .5), Math.Min(roughBehind, roughFront));

            (double Level, double Slope, double Rough)? Side(int side, double start)
            {
                // Least squares over the first stretch of ground met on this side.
                double datum = Height(x, y, true), n = 0, sd = 0, sh = 0, sdd = 0, sdh = 0, shh = 0, first = -1;
                for (double d = start + cell; d <= settings.Reach + settings.Base; d += cell)
                {
                    double h = Height(x + side * d / cell * nx, y + side * d / cell * ny) - datum;
                    if (!double.IsFinite(h))
                    {
                        if (first >= 0) break;
                        continue;
                    }
                    if (first < 0)
                    {
                        if (d > settings.Reach) return null;
                        first = d;
                    }
                    if (d - first > settings.Base) break;
                    n++; sd += d; sh += h; sdd += d * d; sdh += d * h; shh += h * h;
                }
                if (n < 2)
                    return null;
                double spread = n * sdd - sd * sd, slope = spread > 1e-9 ? (n * sdh - sd * sh) / spread : 0;
                double rough = Math.Sqrt(Math.Max(0, (shh - sh * sh / n - slope * (sdh - sd * sh / n)) / n));
                // Away from the wall, the ground behind may drop and the ground in front may climb only a little:
                // more is the edge of whatever stands there, and carried to the line it would invent a step.
                slope = side < 0 ? Math.Clamp(slope, -settings.Lean, .6) : Math.Clamp(slope, -.6, settings.Lean);
                // Downhill positive, on both sides.
                return (datum + (sh - slope * sd) / n, -slope * side, rough);
            }
        }
    }

    /// <summary>Chains spots along the wall, both ways from the longest unclaimed run, across short gaps.</summary>
    private static List<List<Spot>> Link(Spot?[] spots, ScanGrid grid, double minimumLength, Settings settings)
    {
        int columns = grid.Columns, rows = grid.Rows, reach = Math.Max(2, (int)Math.Round(settings.Gap / grid.CellSize));
        var used = new bool[spots.Length];
        var lines = new List<List<Spot>>();
        foreach (Spot seed in spots.Where(s => s.HasValue).Select(s => s!.Value).OrderByDescending(s => s.Height).ThenBy(s => s.Node))
        {
            if (used[seed.Node])
                continue;
            used[seed.Node] = true;
            var line = new List<Spot> { seed };
            Follow(1);
            line.Reverse();
            Follow(-1);
            if (line.Count < 3)
                continue;
            double length = 0;
            for (int i = 1; i < line.Count; i++)
                length += Math.Sqrt(Square(line[i].X - line[i - 1].X) + Square(line[i].Y - line[i - 1].Y));
            if (length >= minimumLength * .8 && Median(line.Select(s => s.Uneven)) <= settings.Uneven)
                lines.Add(line);

            void Follow(int way)
            {
                while (Next(line[^1], way) is Spot next)
                {
                    line.Add(next);
                    // What runs beside the line is the same wall.
                    Claim(next);
                }
            }
        }
        return lines;

        Spot? Next(Spot at, int way)
        {
            double tx = -at.Ny * way, ty = at.Nx * way, best = double.PositiveInfinity;
            Spot? found = null;
            int column = at.Node % columns, row = at.Node / columns;
            for (int j = Math.Max(0, row - reach); j <= Math.Min(rows - 1, row + reach); j++)
                for (int i = Math.Max(0, column - reach); i <= Math.Min(columns - 1, column + reach); i++)
                {
                    int node = j * columns + i;
                    if (used[node] || spots[node] is not Spot s)
                        continue;
                    double dx = s.X - at.X, dy = s.Y - at.Y, along = dx * tx + dy * ty, across = Math.Abs(dx * -ty + dy * tx), distance = Math.Sqrt(dx * dx + dy * dy);
                    // Ahead, facing much the same way (a corner turns by up to a right angle), and as high.
                    if (along < .3 * grid.CellSize || distance > settings.Gap || s.Nx * at.Nx + s.Ny * at.Ny < -.2 || across > along * 1.5 + grid.CellSize ||
                        Math.Abs(s.Height - at.Height) > .3 + .4 * Math.Min(s.Height, at.Height))
                        continue;
                    double cost = along + 2 * across + .5 * (1 - s.Nx * at.Nx - s.Ny * at.Ny);
                    if (cost < best)
                        (best, found) = (cost, s);
                }
            return found;
        }

        void Claim(Spot s)
        {
            int column = s.Node % columns, row = s.Node / columns;
            for (int j = Math.Max(0, row - 1); j <= Math.Min(rows - 1, row + 1); j++)
                for (int i = Math.Max(0, column - 1); i <= Math.Min(columns - 1, column + 1); i++)
                    if (spots[j * columns + i] is Spot other && Math.Abs((other.X - s.X) * -s.Ny + (other.Y - s.Y) * s.Nx) < .6 * grid.CellSize)
                        used[j * columns + i] = true;
            used[s.Node] = true;
        }
    }

    private static double Allowed(List<Spot> line, double minimumLength, Settings settings)
    {
        double length = 0, chord = Math.Sqrt(Square(line[^1].X - line[0].X) + Square(line[^1].Y - line[0].Y));
        for (int i = 1; i < line.Count; i++)
            length += Math.Sqrt(Square(line[i].X - line[i - 1].X) + Square(line[i].Y - line[i - 1].Y));
        // The chord, less again by as much as the line wanders from it.
        double straight = length > 0 ? chord * chord / length : 0;
        return Math.Clamp(settings.Rough + settings.RoughPerMetre * (straight - minimumLength), settings.Rough, settings.Roughest);
    }

    /// <summary>How far the ground beside a line lies off a plane, on its smoother side; 0 where too little ground is seen to tell.</summary>
    internal static double Roughness(List<Spot> line, ScanGround.Result ground, Settings settings)
    {
        double behind = Beside(-1), front = Beside(1);
        return double.IsNaN(behind) ? double.IsNaN(front) ? 0 : front : double.IsNaN(front) ? behind : Math.Min(behind, front);

        double Beside(int side)
        {
            double[] rough = line.Select(spot => OffPlane(spot, side)).Where(double.IsFinite).ToArray();
            return rough.Length == 0 ? double.NaN : Median(rough);
        }

        double OffPlane(Spot spot, int side)
        {
            ScanGrid grid = ground.Surface;
            double cell = grid.CellSize, half = settings.Patch / 2, off = side * (spot.Width + cell + half), datum = double.NaN;
            int reach = (int)Math.Round(half / cell), least = (2 * reach + 1) * (2 * reach + 1) / 3;
            double n = 0, a = 0, b = 0, aa = 0, ab = 0, bb = 0, h = 0, ah = 0, bh = 0, hh = 0;
            for (int i = -reach; i <= reach; i++)
                for (int j = -reach; j <= reach; j++)
                {
                    double u = i * cell, v = j * cell;
                    int column = (int)Math.Round((spot.X + (off + u) * spot.Nx - v * spot.Ny - grid.OriginX) / cell);
                    int row = (int)Math.Round((spot.Y + (off + u) * spot.Ny + v * spot.Nx - grid.OriginY) / cell);
                    if (column < 0 || row < 0 || column >= grid.Columns || row >= grid.Rows)
                        continue;
                    int node = row * grid.Columns + column;
                    if (!ground.IsGround[node] || !double.IsFinite(grid.Values[node]))
                        continue;
                    if (double.IsNaN(datum))
                        datum = grid.Values[node];
                    double z = grid.Values[node] - datum;
                    n++; a += u; b += v; aa += u * u; ab += u * v; bb += v * v; h += z; ah += u * z; bh += v * z; hh += z * z;
                }
            if (n < least)
                return double.NaN;
            (aa, ab, bb, ah, bh, hh) = (aa - a * a / n, ab - a * b / n, bb - b * b / n, ah - a * h / n, bh - b * h / n, hh - h * h / n);
            double spread = aa * bb - ab * ab;
            if (spread < 1e-9)
                return double.NaN;
            double alongU = (ah * bb - bh * ab) / spread, alongV = (bh * aa - ah * ab) / spread;
            return Math.Sqrt(Math.Max(0, hh - alongU * ah - alongV * bh) / n);
        }
    }

    /// <summary>The line with its high side on the left, its levels smoothed along it, and half its width.</summary>
    private static (double[] Centre, double[] High, double[] Low, double Half) Centre(List<Spot> line, double cell)
    {
        double turn = 0;
        for (int i = 1; i < line.Count; i++)
            turn += (line[i].X - line[i - 1].X) * line[i].Ny - (line[i].Y - line[i - 1].Y) * line[i].Nx;
        if (turn > 0)
            line.Reverse(); // Downhill was on the left.
        int reach = Math.Max(1, (int)Math.Round(.5 / cell));
        double half = Math.Max(cell * .25, Median(line.Select(s => s.Width)) / 2);
        double Along(int i, Func<Spot, double> value) => Median(line.Skip(Math.Max(0, i - reach)).Take(i - Math.Max(0, i - reach) + reach + 1).Select(value));
        return (line.SelectMany(s => new[] { s.X, s.Y, 0.0 }).ToArray(), line.Select((_, i) => Along(i, s => s.High)).ToArray(),
            line.Select((_, i) => Along(i, s => s.Low)).ToArray(), half);
    }

    private static double Median(IEnumerable<double> values)
    {
        double[] sorted = values.OrderBy(v => v).ToArray();
        return sorted[sorted.Length / 2];
    }

    private static double Square(double v) => v * v;

    private static double Length(double[] points)
    {
        double length = 0;
        for (int i = 3; i < points.Length; i += 3)
            length += Math.Sqrt(Square(points[i] - points[i - 3]) + Square(points[i + 1] - points[i - 2]));
        return length;
    }

    private static double Turn(double[] points)
    {
        double turn = 0, last = double.NaN;
        for (int i = 3; i < points.Length; i += 3)
        {
            double heading = Math.Atan2(points[i + 1] - points[i - 2], points[i] - points[i - 3]);
            if (double.IsFinite(last))
                turn += Math.Abs(Math.IEEERemainder(heading - last, 2 * Math.PI));
            last = heading;
        }
        return turn;
    }

    /// <summary>A light average that keeps gaps in the scan as gaps.</summary>
    private static double[] Smooth(double[] values, int columns, int rows, int reach)
    {
        if (reach == 0)
            return values;
        double[] from = values;
        foreach (bool along in new[] { true, false })
        {
            double[] source = from, next = new double[values.Length];
            Parallel.For(0, rows, row =>
            {
                for (int column = 0; column < columns; column++)
                {
                    int node = row * columns + column, stride = along ? 1 : columns, at = along ? column : row, last = (along ? columns : rows) - 1;
                    double sum = 0, count = 0;
                    for (int k = Math.Max(-reach, -at); k <= Math.Min(reach, last - at); k++)
                        if (double.IsFinite(source[node + k * stride])) { sum += source[node + k * stride]; count++; }
                    next[node] = double.IsFinite(source[node]) && count > 0 ? sum / count : double.NaN;
                }
            });
            from = next;
        }
        return from;
    }
}
