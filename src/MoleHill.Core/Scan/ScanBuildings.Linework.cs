using MoleHill.Core.Engine;

namespace MoleHill.Core.Scan;

/// <summary>Roof faces from few straight lines: ridges, hips, valleys, steps and carried-on facades compete,
/// and a line stays only while the measured roof is worse without it.</summary>
public static partial class ScanBuildings
{
    private const int MaximumRoofLines = 48;

    private readonly record struct RoofLine(int Priority, double A, double B, double C, double Support)
    {
        public bool Positive(double x, double y) => A * x + B * y + C >= 0;
        public double Cost => Priority == 3 ? 0.4 : 1.3;
    }

    /// <summary>The roof as measured planes over the cells of an arrangement of the kept lines, or null when no
    /// line-based reading exists.</summary>
    private static RoofModel? LineworkRoof(List<RoofSample> samples, List<List<P2>> footprints,
        double facadeAngle, Options options)
    {
        double metre = options.Metre;
        samples = SmoothedSlopes(samples, metre);
        // The template search accepts normals 18 degrees apart, which reads a 13-degree hip as one flat roof.
        List<PlaneRegion> regions = FindRoofPlanes(samples, new Options
        {
            MinimumArea = options.MinimumArea, MinimumHeight = options.MinimumHeight, FootprintTolerance = options.FootprintTolerance,
            RoofTolerance = options.RoofTolerance * 0.5, PlaneAngleDegrees = Math.Min(options.PlaneAngleDegrees, 9),
            MaximumPlanes = options.MaximumPlanes, CancellationToken = options.CancellationToken,
        });
        double axis = RoofAxis(regions, facadeAngle);
        (RoofPlane[] planes, int[] planeOf) = AxisPlanes(samples, regions, axis, options, metre);
        if (planes.Length == 0)
            return null;
        var home = Enumerable.Repeat(-1, samples.Count).ToArray();
        for (int region = 0; region < regions.Count; region++)
            foreach (int i in regions[region].Samples)
                home[i] = planeOf[region];

        List<RoofLine> lines = RoofLines(samples, regions, planes, planeOf, footprints, axis, options, metre);
        double[][] loops = footprints.Select(loop => loop.SelectMany(p => new[] { p.X, p.Y }).ToArray()).ToArray();
        double minX = footprints.Min(l => l.Min(p => p.X)), maxX = footprints.Max(l => l.Max(p => p.X));
        double minY = footprints.Min(l => l.Min(p => p.Y)), maxY = footprints.Max(l => l.Max(p => p.Y));
        double step = Math.Max(metre * 0.12, Math.Max(maxX - minX, maxY - minY) / 400);
        int columns = Math.Max(1, (int)Math.Ceiling((maxX - minX) / step)), rows = Math.Max(1, (int)Math.Ceiling((maxY - minY) / step));

        // A cell is the set of points on the same side of every line.
        var cellOf = new Dictionary<ulong, int>(IndexedMeshTools.PackedKeyComparer.Instance);
        var keys = new List<ulong>();
        var grid = Enumerable.Repeat(-1, columns * rows).ToArray();
        for (int row = 0; row < rows; row++)
        {
            options.CancellationToken.ThrowIfCancellationRequested();
            for (int column = 0; column < columns; column++)
            {
                double x = minX + (column + 0.5) * step, y = minY + (row + 0.5) * step;
                if (!InsideLoops(new P2(x, y), loops))
                    continue;
                ulong key = Side(x, y);
                if (!cellOf.TryGetValue(key, out int cell))
                {
                    cellOf.Add(key, cell = keys.Count);
                    keys.Add(key);
                }
                grid[row * columns + column] = cell;
            }
        }
        if (keys.Count == 0)
            return null;

        // Shared edge length per pair of cells, from the crossings of the sampling grid.
        var shared = new Dictionary<(int A, int B), double>();
        for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
            {
                int a = grid[row * columns + column];
                if (a < 0)
                    continue;
                if (column + 1 < columns)
                    Cross(a, grid[row * columns + column + 1], true);
                if (row + 1 < rows)
                    Cross(a, grid[(row + 1) * columns + column], false);
            }

        // What each plane would cost over each cell: height error, and sloping the wrong way.
        var misfit = new double[keys.Count, planes.Length];
        double cap = options.RoofTolerance * 7 / 3;
        for (int i = 0; i < samples.Count; i++)
        {
            RoofSample sample = samples[i];
            if (!cellOf.TryGetValue(Side(sample.X, sample.Y), out int cell))
                continue;
            for (int p = 0; p < planes.Length; p++)
            {
                double error = Math.Min(Math.Abs(planes[p].Height(sample.X, sample.Y) - sample.Z), cap);
                {
                    // The slope says which plane a cell belongs to long before the height does on a low hip.
                    RoofPlane own = home[i] >= 0 ? planes[home[i]] : sample.FacePlane;
                    double turn = Math.Sqrt(Square(own.X - planes[p].X) + Square(own.Y - planes[p].Y));
                    error += 0.8 * metre * Math.Clamp(turn - 0.08, 0, 0.5);
                }
                misfit[cell, p] += error * sample.Weight;
            }
        }

        ulong every = lines.Count == 0 ? 0 : ulong.MaxValue >> (64 - lines.Count);
        var best = Solve(every);
        best = Better(best, Solve(best.Used));
        best = Prune(best);
        for (int round = 0; round < 3; round++)                 // bring a line back, prune again
        {
            double before = best.Cost;
            for (int line = 0; line < lines.Count; line++)
                if ((best.Used & (1UL << line)) == 0)
                    best = Better(best, Prune(Solve(best.Used | (1UL << line))));
            if (best.Cost >= before - 1e-9)
                break;
        }

        ulong mask = best.Used;
        var choice = new Dictionary<ulong, int>(IndexedMeshTools.PackedKeyComparer.Instance);
        for (int cell = 0; cell < keys.Count; cell++)
            choice[keys[cell] & mask] = best.Plane[cell];
        // A scrap too thin for the sampling grid takes the nearest sampled cell's plane.
        var anchors = new List<(double X, double Y, int Plane)>();
        for (int row = 0; row < rows; row += 2)
            for (int column = 0; column < columns; column += 2)
                if (grid[row * columns + column] is int cell and >= 0)
                    anchors.Add((minX + (column + 0.5) * step, minY + (row + 0.5) * step, best.Plane[cell]));
        int[] used = best.Plane.Distinct().Order().ToArray();
        RoofPlane[] kept = used.Select(p => planes[p]).ToArray();
        // A hip is wherever the lowest of its planes; a cross gable is not.
        bool envelope = anchors.Count(a => planes[a.Plane].Height(a.X, a.Y) <= kept.Min(p => p.Height(a.X, a.Y)) + options.RoofTolerance * 0.5) >= anchors.Count * 0.97;
        return new RoofModel
        {
            Kind = LineworkKind(kept, envelope),
            Planes = kept,
            Linework = true,
            ExtraCuts = lines.Where((_, i) => (mask & (1UL << i)) != 0).Select(line => new Cut(line.A, line.B, line.C)).ToArray(),
            Meets = (_, _) => false,
            Select = (x, y) => Array.IndexOf(used, choice.TryGetValue(Side(x, y) & mask, out int plane) ? plane
                : anchors.Count == 0 ? used[0] : anchors.MinBy(a => Square(a.X - x) + Square(a.Y - y)).Plane),
            Diagnostic = FormattableString.Invariant($"Linework: {kept.Length} planes on {System.Numerics.BitOperations.PopCount(mask)} of {lines.Count} lines."),
        };

        ulong Side(double x, double y)
        {
            ulong key = 0;
            for (int i = 0; i < lines.Count; i++)
                if (lines[i].Positive(x, y))
                    key |= 1UL << i;
            return key;
        }

        void Cross(int a, int b, bool horizontal)
        {
            if (b < 0 || a == b)
                return;
            ulong differs = keys[a] ^ keys[b];
            RoofLine line = lines[System.Numerics.BitOperations.TrailingZeroCount(differs)];
            (int, int) pair = (Math.Min(a, b), Math.Max(a, b));
            shared[pair] = shared.GetValueOrDefault(pair) + step * Math.Abs(horizontal ? line.A : line.B);
        }

        (double Cost, int[] Plane, ulong Used) Better((double Cost, int[] Plane, ulong Used) a, (double Cost, int[] Plane, ulong Used) b) =>
            b.Cost < a.Cost - 1e-9 ? b : a;

        (double Cost, int[] Plane, ulong Used) Prune((double Cost, int[] Plane, ulong Used) current)
        {
            while (current.Used != 0)
            {
                options.CancellationToken.ThrowIfCancellationRequested();
                var next = current;
                for (int line = 0; line < lines.Count; line++)
                    if ((current.Used & (1UL << line)) != 0)
                        next = Better(next, Solve(current.Used & ~(1UL << line)));
                if (next.Cost >= current.Cost)
                    break;
                current = next;
            }
            return current;
        }

        // Label the cells the enabled lines leave: misfit, plus the length and number of the lines that show.
        (double Cost, int[] Plane, ulong Used) Solve(ulong enabled)
        {
            var groups = new Dictionary<ulong, int>(IndexedMeshTools.PackedKeyComparer.Instance);
            var group = new int[keys.Count];
            for (int cell = 0; cell < keys.Count; cell++)
            {
                if (!groups.TryGetValue(keys[cell] & enabled, out int id))
                    groups.Add(keys[cell] & enabled, id = groups.Count);
                group[cell] = id;
            }
            var data = new double[groups.Count, planes.Length];
            for (int cell = 0; cell < keys.Count; cell++)
                for (int p = 0; p < planes.Length; p++)
                    data[group[cell], p] += misfit[cell, p];
            var near = new List<(int Other, double Length)>[groups.Count];
            for (int i = 0; i < near.Length; i++)
                near[i] = new();
            foreach (((int a, int b), double length) in shared)
                if (group[a] != group[b])
                {
                    near[group[a]].Add((group[b], length));
                    near[group[b]].Add((group[a], length));
                }
            double perLength = 0.25 * metre * metre;
            var label = new int[groups.Count];
            for (int i = 0; i < label.Length; i++)
                for (int p = 1; p < planes.Length; p++)
                    if (data[i, p] < data[i, label[i]])
                        label[i] = p;
            for (int round = 0, changed = 1; round < 12 && changed > 0; round++)
            {
                changed = 0;
                for (int i = 0; i < label.Length; i++)
                {
                    int lowest = label[i];
                    double least = Total(i, lowest);
                    for (int p = 0; p < planes.Length; p++)
                        if (p != label[i] && Total(i, p) is double total && total < least - 1e-9)
                            (lowest, least) = (p, total);
                    if (lowest != label[i])
                    {
                        label[i] = lowest;
                        changed++;
                    }
                }
            }
            double cost = 0;
            for (int i = 0; i < label.Length; i++)
                cost += data[i, label[i]];
            ulong showing = 0;
            foreach (((int a, int b), double length) in shared)
                if (label[group[a]] != label[group[b]])
                {
                    cost += perLength * length;
                    showing |= 1UL << System.Numerics.BitOperations.TrailingZeroCount(keys[a] ^ keys[b]);
                }
            for (int line = 0; line < lines.Count; line++)
                if ((showing & (1UL << line)) != 0)
                    cost += 1.2 * lines[line].Cost * metre * metre * metre;
            return (cost, group.Select(id => label[id]).ToArray(), showing);

            double Total(int cell, int plane)
            {
                double total = data[cell, plane];
                foreach ((int other, double length) in near[cell])
                    if (label[other] != plane)
                        total += perLength * length;
                return total;
            }
        }
    }

    /// <summary>The samples with each slope averaged over its neighbours within about 0.4 m that slope alike: single
    /// scan triangles are too noisy to tell a 9-degree hip from a gable, and averaging across a ridge would flatten it.</summary>
    private static List<RoofSample> SmoothedSlopes(List<RoofSample> samples, double metre)
    {
        double edge = Math.Sqrt(2 * samples.Average(sample => sample.Weight));
        int rounds = Math.Clamp((int)Math.Ceiling(Square(0.4 * metre / edge)), 0, 12);
        var slope = samples.Select(sample => (sample.FacePlane.X, sample.FacePlane.Y)).ToArray();
        for (int round = 0; round < rounds; round++)
        {
            var next = new (double X, double Y)[slope.Length];
            for (int i = 0; i < slope.Length; i++)
            {
                double x = slope[i].X * samples[i].Weight, y = slope[i].Y * samples[i].Weight, weight = samples[i].Weight;
                foreach (int other in samples[i].Neighbours)
                {
                    if (other < 0)
                        continue;
                    double alike = samples[other].Weight / (1 + (Square(slope[other].X - slope[i].X) + Square(slope[other].Y - slope[i].Y)) / 0.09);
                    x += slope[other].X * alike; y += slope[other].Y * alike; weight += alike;
                }
                next[i] = (x / weight, y / weight);
            }
            slope = next;
        }
        return samples.Select((s, i) => new RoofSample
        {
            X = s.X, Y = s.Y, Z = s.Z, MaximumZ = s.MaximumZ, Weight = s.Weight, XX = s.XX, XY = s.XY, YY = s.YY, XZ = s.XZ, YZ = s.YZ,
            FacePlane = new RoofPlane(slope[i].X, slope[i].Y, s.Z - slope[i].X * s.X - slope[i].Y * s.Y), Vertices = s.Vertices, Neighbours = s.Neighbours,
        }).ToList();
    }

    /// <summary>The direction the roof slopes, folded to a quarter turn; the facades' when the roof does not agree on one.</summary>
    private static double RoofAxis(List<PlaneRegion> regions, double facadeAngle)
    {
        double x = 0, y = 0, area = 0;
        foreach (PlaneRegion region in regions)
        {
            area += region.Area;
            if (Math.Sqrt(Square(region.Plane.X) + Square(region.Plane.Y)) <= 0.12)
                continue;
            double turn = 4 * Math.Atan2(region.Plane.Y, region.Plane.X);
            x += region.Area * Math.Cos(turn);
            y += region.Area * Math.Sin(turn);
        }
        return Math.Sqrt(x * x + y * y) > area * 0.35 ? Math.Atan2(y, x) / 4 : facadeAngle;
    }

    /// <summary>Planes turned square to the house where they nearly are, refitted, and repeats merged.</summary>
    private static (RoofPlane[] Planes, int[] PlaneOf) AxisPlanes(List<RoofSample> samples, List<PlaneRegion> regions,
        double axis, Options options, double metre)
    {
        double centreX = samples.Average(s => s.X), centreY = samples.Average(s => s.Y);
        var planes = new List<RoofPlane>();
        var planeOf = new int[regions.Count];
        for (int region = 0; region < regions.Count; region++)
        {
            RoofPlane plane = regions[region].Plane;
            double slope = Math.Sqrt(plane.X * plane.X + plane.Y * plane.Y), dx = 0, dy = 0;
            bool level = slope < 0.05, square = level;
            for (int quarter = 0; quarter < 2 && !level && !square; quarter++)
            {
                (dx, dy) = (Math.Cos(axis + quarter * Math.PI / 2), Math.Sin(axis + quarter * Math.PI / 2));
                square = Math.Abs(dx * plane.X + dy * plane.Y) / slope > 0.974; // 13 degrees
            }
            if (square)
                for (int round = 0; round < 3; round++)
                {
                    double w = 0, t = 0, z = 0, tt = 0, tz = 0;
                    foreach (int i in regions[region].Samples)
                    {
                        RoofSample s = samples[i];
                        double weight = s.Weight / Math.Max(Math.Abs(plane.Height(s.X, s.Y) - s.Z), options.RoofTolerance * 0.2);
                        double along = dx * s.X + dy * s.Y;
                        w += weight; t += weight * along; z += weight * s.Z; tt += weight * along * along; tz += weight * along * s.Z;
                    }
                    double spread = tt - t * t / w, rise = level || spread < 1e-12 ? 0 : (tz - t * z / w) / spread;
                    plane = new RoofPlane(rise * dx, rise * dy, (z - rise * t) / w);
                }
            int same = planes.FindIndex(p => Math.Sqrt(Square(p.X - plane.X) + Square(p.Y - plane.Y)) < 0.05 &&
                Math.Abs(p.Height(centreX, centreY) - plane.Height(centreX, centreY)) < metre * 0.18);
            if (same < 0)
            {
                same = planes.Count;
                planes.Add(plane);
            }
            planeOf[region] = same;
        }
        return (planes.ToArray(), planeOf);
    }

    /// <summary>Where the roof may fold or step, most trustworthy first and one candidate per real edge.</summary>
    private static List<RoofLine> RoofLines(List<RoofSample> samples, List<PlaneRegion> regions, RoofPlane[] planes, int[] planeOf,
        List<List<P2>> footprints, double axis, Options options, double metre)
    {
        double centreX = samples.Average(s => s.X), centreY = samples.Average(s => s.Y);
        var found = new List<RoofLine>();
        int[][] members = Enumerable.Range(0, planes.Length)
            .Select(p => Enumerable.Range(0, regions.Count).Where(r => planeOf[r] == p).SelectMany(r => regions[r].Samples).ToArray()).ToArray();
        for (int i = 0; i < planes.Length; i++)
            for (int j = 0; j < i; j++)
            {
                double a = planes[i].X - planes[j].X, b = planes[i].Y - planes[j].Y, c = planes[i].Z - planes[j].Z, length = Math.Sqrt(a * a + b * b);
                if (length < 0.08)
                    continue;
                (a, b, c) = (a / length, b / length, c / length);
                // Both planes must have been measured along the same stretch of the line.
                HashSet<int> Stretch(int plane) => members[plane].Where(s => Math.Abs(a * samples[s].X + b * samples[s].Y + c) < metre * 0.8)
                    .Select(s => (int)Math.Floor((a * samples[s].Y - b * samples[s].X) / (metre * 0.5))).ToHashSet();
                HashSet<int> both = Stretch(i);
                both.IntersectWith(Stretch(j));
                if (both.Count >= 2)
                    found.Add(new RoofLine(3, a, b, c, both.Count));
            }
        P2[][] boundaries = regions.Select(region =>
        {
            var inside = region.Samples.ToHashSet();
            return region.Samples.Where(i => samples[i].Neighbours.Any(n => n < 0 || !inside.Contains(n))).Select(i => new P2(samples[i].X, samples[i].Y)).ToArray();
        }).ToArray();
        foreach (Cut cut in SpatialCuts(boundaries, options))
        {
            double a = cut.A, b = cut.B;
            for (int quarter = 0; quarter < 2; quarter++)
            {
                double nx = Math.Cos(axis + quarter * Math.PI / 2), ny = Math.Sin(axis + quarter * Math.PI / 2), dot = nx * a + ny * b;
                if (Math.Abs(dot) > 0.961) // 16 degrees
                    (a, b) = (nx * Math.Sign(dot), ny * Math.Sign(dot));
            }
            // Turn about the point of the line nearest the middle of the roof.
            double off = cut.A * centreX + cut.B * centreY + cut.C, px = centreX - cut.A * off, py = centreY - cut.B * off;
            found.Add(new RoofLine(2, a, b, -a * px - b * py, 0));
        }
        foreach (List<P2> loop in footprints)
            for (int i = 0; i < loop.Count; i++)
            {
                P2 p = loop[i], q = loop[(i + 1) % loop.Count];
                double length = Math.Sqrt(Square(q.X - p.X) + Square(q.Y - p.Y));
                if (length < metre * 0.8)
                    continue;
                double a = -(q.Y - p.Y) / length, b = (q.X - p.X) / length;
                found.Add(new RoofLine(1, a, b, -a * p.X - b * p.Y, length / metre));
            }
        var kept = new List<RoofLine>();
        foreach (RoofLine line in found.OrderByDescending(l => l.Priority).ThenByDescending(l => l.Support))
        {
            if (kept.Count == MaximumRoofLines)
                break;
            bool repeat = kept.Any(other =>
            {
                double dot = line.A * other.A + line.B * other.B;
                double gap = line.A * centreX + line.B * centreY + line.C - Math.Sign(dot) * (other.A * centreX + other.B * centreY + other.C);
                return Math.Abs(dot) > 0.98 && Math.Abs(gap) < metre * (line.Priority == 3 ? 0.2 : 0.35);
            });
            if (!repeat)
                kept.Add(line);
        }
        return kept;
    }

    private static ScanRoofKind LineworkKind(RoofPlane[] planes, bool envelope)
    {
        bool Level(RoofPlane p) => Math.Sqrt(p.X * p.X + p.Y * p.Y) <= 0.05;
        bool Opposite(RoofPlane p, RoofPlane q) => !Level(p) && !Level(q) &&
            (p.X * q.X + p.Y * q.Y) / Math.Sqrt((p.X * p.X + p.Y * p.Y) * (q.X * q.X + q.Y * q.Y)) < -0.97;
        if (planes.Length == 1)
            return Level(planes[0]) ? ScanRoofKind.Flat : ScanRoofKind.Shed;
        if (planes.Length == 2 && Opposite(planes[0], planes[1]))
            return ScanRoofKind.Gable;
        return envelope && planes.Length == 4 && planes.All(p => planes.Count(q => Opposite(p, q)) == 1)
            ? ScanRoofKind.Hip : ScanRoofKind.PlaneArrangement;
    }
}
