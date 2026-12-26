using MoleHill.Core.Scan;

namespace MoleHill.ScanTruth;

/// <summary>
/// Random sites with exact answers, a family per situation that is hard to read from a scan. Every size, slope,
/// direction and defect is drawn from the seed, so a method is judged on the situation and not on an example.
/// </summary>
public static class SiteFactory
{
    private const double Cell = 0.25;
    private const int Size = 361; // 90 m

    /// <summary>Whether the family holds a building; the rest must come back as ground.</summary>
    public static readonly (string Name, Action<Site> Build)[] Families =
    {
        ("open house", site => site.House()),
        ("dug into slope", site => { site.Slope(.12, .35); site.House(dugIn: true); }),
        ("blurred wall", site => { site.Slope(.05, .25); site.House(blurredSides: 1); }),
        ("blurred wall, large", site => { site.Slope(.05, .2); site.House(large: true, blurredSides: 1, wing: true); }),
        ("house at terrace", site => { site.Terrace(); site.House(atTerrace: true); }),
        ("turf roof", site => { site.Slope(.02, .25); site.House(turf: true); }),
        ("trees at house", site => { site.House(); site.Trees(5, againstHouse: true); }),
        ("row on steep slope", site => { site.Slope(.25, .45); for (int i = 0; i < 4; i++) site.House(row: i, dugIn: i % 2 == 0); }),
        ("terraces only", site => { site.Terrace(); site.Terrace(); }),
        ("smooth bank only", site => site.Bank()),
        ("mound and rock only", site => { site.Mound(rough: false); site.Mound(rough: true); }),
        ("walled garden", site => { site.Slope(.03, .2); site.Garden(); site.House(); }),
        ("walled garden, hedges", site => { site.Slope(.03, .2); site.Garden(); site.House(); site.Hedges(); }),
        ("walled garden, cars", site => { site.Slope(.03, .2); site.Garden(); site.House(); site.Cars(8); }),
        ("trees only", site => { site.Slope(0, .3); site.Trees(9, againstHouse: false); }),
        // New families go last: a family's place in the list is part of its seed.
        ("rocky shore only", site => { site.Slope(.05, .25); site.Shore(); }),
        ("terrace above shore", site => { site.Slope(.02, .12); site.Terrace(); site.Shore(); }),
        ("garden beside outcrops", site => { site.Slope(.03, .2); site.Garden(); site.Outcrops(4); site.House(); }),
    };

    public static TruthSite Create(string family, int seed)
    {
        int index = Array.FindIndex(Families, f => f.Name == family);
        var site = new Site(new Random(unchecked(seed * 7919 + index * 104729)));
        Families[index].Build(site);
        return site.Finish(family, seed);
    }

    /// <summary>One site under construction. Ground first, then what stands on it.</summary>
    public sealed class Site
    {
        private readonly Random _random;
        private readonly double[] _ground = new double[Size * Size], _top = new double[Size * Size];
        private readonly TruthClass[] _classes = new TruthClass[Size * Size];
        private readonly int[] _colours = new int[Size * Size];
        private readonly double _downhill;
        private bool _standing;
        private (double X, double Y, double Angle, double HalfLength, double HalfWidth) _house;
        private (double X, double Y, double Angle)? _terrace;
        private readonly List<TruthWall> _walls = new();

        public Site(Random random)
        {
            _random = random;
            _downhill = Between(0, 2 * Math.PI);
            double a = Between(0, 6), b = Between(0, 6), swell = Between(.1, .6), length = Between(18, 40);
            Ground((x, y) => swell * Math.Sin(x / length * 3 + a) * Math.Cos(y / length * 3 + b));
        }

        private double Between(double low, double high) => low + _random.NextDouble() * (high - low);
        private static double Smooth(double t) => (t = Math.Clamp(t, 0, 1)) * t * (3 - 2 * t);
        private static (double U, double V) Local(double x, double y, double cx, double cy, double angle) =>
            ((x - cx) * Math.Cos(angle) + (y - cy) * Math.Sin(angle), -(x - cx) * Math.Sin(angle) + (y - cy) * Math.Cos(angle));

        private void Ground(Func<double, double, double> add)
        {
            for (int node = 0; node < _ground.Length; node++)
                _ground[node] += add(node % Size * Cell, node / Size * Cell);
        }

        public void Slope(double low, double high)
        {
            double slope = Between(low, high);
            Ground((x, y) => -slope * ((x - 45) * Math.Cos(_downhill) + (y - 45) * Math.Sin(_downhill)));
        }

        /// <summary>A retaining wall across part of the site: level above and below, running out at its ends.</summary>
        public void Terrace()
        {
            double x0 = Between(32, 58), y0 = Between(32, 58), angle = _downhill + Between(-.3, .3), height = Between(1, 3.5);
            double half = Between(14, 32), depth = Between(8, 22), fade = Between(4, 12);
            _terrace ??= (x0, y0, angle);
            Wall(x0, y0, angle, -half - fade, half + fade, v => height * (1 - Smooth((Math.Abs(v) - half) / fade)));
            Ground((x, y) =>
            {
                (double u, double v) = Local(x, y, x0, y0, angle);
                if (u > 0)
                    return 0;
                double back = 1 - Smooth((-u - depth) / (fade * 3)), ends = 1 - Smooth((Math.Abs(v) - half) / fade);
                return height * back * ends;
            });
        }

        /// <summary>A garden levelled into the slope: walls on up to three sides, each as high as the ground it holds.</summary>
        public void Garden()
        {
            double cx = Between(38, 52), cy = Between(38, 52), angle = _downhill + Between(-.2, .2), halfU = Between(9, 15), halfV = Between(10, 18);
            double height = Between(.7, 2.2), back = Between(6, 14), side = Between(.4, 1);
            // Highest at the downhill wall, running out uphill where the garden meets the ground behind it.
            double Rise(double u) => height * (1 - Smooth((halfU - u - 2 * halfU * side) / back));
            Ground((x, y) =>
            {
                (double u, double v) = Local(x, y, cx, cy, angle);
                return u > halfU || Math.Abs(v) > halfV ? 0 : Rise(u);
            });
            Wall(cx + halfU * Math.Cos(angle), cy + halfU * Math.Sin(angle), angle, -halfV, halfV, _ => height);
            foreach (int sign in new[] { -1, 1 })
                Wall(cx - sign * halfV * Math.Sin(angle), cy + sign * halfV * Math.Cos(angle), angle + sign * Math.PI / 2, -halfU - back, halfU + back,
                    along => Rise(-sign * along) * (Math.Abs(along) <= halfU ? 1 : 0));
        }

        private void Wall(double x, double y, double facing, double from, double to, Func<double, double> height)
        {
            for (double v = from; v <= to; v += Cell)
                _walls.Add(new TruthWall(x - v * Math.Sin(facing), y + v * Math.Cos(facing), facing, height(v)));
        }

        /// <summary>Hedges along runs of the walls, on the high side as they are planted.</summary>
        public void Hedges()
        {
            Stand();
            double height = Between(.7, 2), width = Between(.6, 1.6), gap = Between(0, .4), a = Between(0, 6), share = Between(-.4, .6);
            foreach (TruthWall wall in _walls.Where(w => w.Height > .2 && Math.Sin(w.X * .35 + a) + Math.Sin(w.Y * .3 - a) > share - .6))
                Put(wall.X - (gap + width / 2) * Math.Cos(wall.Facing), wall.Y - (gap + width / 2) * Math.Sin(wall.Facing), wall.Facing, width / 2, .3,
                    (x, y) => height + .12 * Math.Sin(4 * x + a) + .12 * Math.Sin(3.7 * y - a), TruthClass.Vegetation, 0x3C5A28);
        }

        /// <summary>Cars, half of them parked against a wall on its low side.</summary>
        public void Cars(int count)
        {
            Stand();
            TruthWall[] walls = _walls.Where(w => w.Height > .5).ToArray();
            for (int car = 0; car < count; car++)
            {
                double x = Between(8, 82), y = Between(8, 82), angle = Between(0, 3), low = Between(.9, 1.1), high = Between(1.4, 2);
                if (car % 2 == 0 && walls.Length > 0)
                {
                    TruthWall wall = walls[_random.Next(walls.Length)];
                    double off = .9 + Between(.2, 1.2);
                    (x, y, angle) = (wall.X + off * Math.Cos(wall.Facing), wall.Y + off * Math.Sin(wall.Facing), wall.Facing);
                }
                int colour = new[] { 0x202226, 0xC8CACC, 0x8C2B2E, 0x30507A }[_random.Next(4)];
                double cx = x, cy = y, turn = angle;
                Put(cx, cy, turn, .9, 2.2, (px, py) => Math.Abs(Local(px, py, cx, cy, turn).V) < 1.2 ? high : low, TruthClass.Other, colour);
            }
        }

        private void Put(double cx, double cy, double angle, double halfU, double halfV, Func<double, double, double> height, TruthClass kind, int colour)
        {
            double floor = _ground[Math.Clamp((int)Math.Round(cy / Cell), 0, Size - 1) * Size + Math.Clamp((int)Math.Round(cx / Cell), 0, Size - 1)];
            int reach = (int)Math.Ceiling((halfU + halfV) / Cell), atX = (int)Math.Round(cx / Cell), atY = (int)Math.Round(cy / Cell);
            for (int row = Math.Max(0, atY - reach); row <= Math.Min(Size - 1, atY + reach); row++)
                for (int column = Math.Max(0, atX - reach); column <= Math.Min(Size - 1, atX + reach); column++)
                {
                    int node = row * Size + column;
                    (double u, double v) = Local(column * Cell, row * Cell, cx, cy, angle);
                    // Stands on its own ground only: nothing hangs over the far side of a wall.
                    if (Math.Abs(u) > halfU || Math.Abs(v) > halfV || Math.Abs(_ground[node] - floor) > .45 || floor + height(column * Cell, row * Cell) <= _top[node])
                        continue;
                    (_top[node], _classes[node], _colours[node]) = (floor + height(column * Cell, row * Cell), kind, colour);
                }
        }

        public void Bank()
        {
            double x0 = Between(35, 55), y0 = Between(35, 55), height = Between(2.5, 6), run = height / Between(.35, .8), half = Between(12, 30), top = Between(4, 14);
            Ground((x, y) =>
            {
                (double u, double v) = Local(x, y, x0, y0, _downhill);
                double across = u > 0 ? 1 - u / run : 1 - Math.Max(0, -u - top) / (run * 1.5), along = 1 - Math.Max(0, Math.Abs(v) - half) / (run * 1.3);
                return height * Math.Clamp(Math.Min(across, along), 0, 1);
            });
        }

        public void Mound(bool rough)
        {
            double cx = Between(20, 70), cy = Between(20, 70), radius = Between(5, 13), height = Between(1.5, 4.5), a = Between(0, 6);
            Ground((x, y) =>
            {
                double r = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / radius;
                if (r >= 1)
                    return 0;
                double dome = rough ? Math.Pow(1 - r * r, .35) : Math.Pow(1 - r * r, 1.6);
                double broken = rough ? .3 * Math.Sin(2.3 * x + a) * Math.Sin(1.9 * y - a) + .15 * Math.Sin(5.3 * x + 3.1 * y) : 0;
                return height * dome + broken * (1 - r);
            });
        }

        /// <summary>Bare rock in a band down to water, clear of any wall. The scan of the water itself is guesswork: bumps where it is flat.</summary>
        public void Shore()
        {
            double start = Between(8, 20), width = Between(14, 24), drop = Between(2, 6), a = Between(0, 6), b = Between(0, 6), chop = Between(.15, .7);
            Func<double, double, double> rock = Rock(), swell = Bumps(Between(1.5, 4));
            foreach (TruthWall wall in _walls.Where(w => w.Height > .1))
                start = Math.Max(start, (wall.X - 45) * Math.Cos(_downhill) + (wall.Y - 45) * Math.Sin(_downhill) + 4);
            Ground((x, y) =>
            {
                (double u, double v) = Local(x, y, 45, 45, _downhill);
                double inland = u - start - 2.5 * Math.Sin(v / 7 + a) - 1.2 * Math.Sin(v / 2.6 + b);
                double onRock = Smooth(inland / 2) * (1 - Smooth((inland - width) / 2)), onWater = Smooth((inland - width) / 2);
                return -drop * Smooth(inland / width) + onRock * rock(x, y) + onWater * chop * swell(x, y);
            });
        }

        /// <summary>Rock breaking through the ground, clear of any wall.</summary>
        public void Outcrops(int count)
        {
            Func<double, double, double> rock = Rock();
            for (int i = 0; i < count; i++)
            {
                double cx = Between(8, 82), cy = Between(8, 82), radius = Between(3, 9), stretch = Between(1, 2.5), angle = Between(0, 3), rise = Between(.2, 1.5);
                if (_walls.Any(w => w.Height > .1 && (w.X - cx) * (w.X - cx) + (w.Y - cy) * (w.Y - cy) < (radius * stretch + 3) * (radius * stretch + 3)))
                    continue;
                Ground((x, y) =>
                {
                    (double u, double v) = Local(x, y, cx, cy, angle);
                    double inside = Smooth((1 - Math.Sqrt(u * u / (stretch * stretch) + v * v) / radius) * 3);
                    return inside == 0 ? 0 : inside * (rise + rock(x, y));
                });
            }
        }

        /// <summary>Broken rock: blocks between joints, each at its own height and lean, with smaller blocks on them. Its ledges are as high as walls.</summary>
        private Func<double, double, double> Rock()
        {
            double large = Between(2, 6), small = Between(.7, 1.8), height = Between(.5, 1.4), lean = Between(.05, .35), turn = Between(0, 3), stretch = Between(1, 2.5);
            int seed = _random.Next();
            return (x, y) =>
            {
                (double u, double v) = Local(x, y, 0, 0, turn);
                return Block(u / stretch, v, large, height, lean, seed) + Block(u / stretch, v, small, height * .3, lean, seed + 1);
            };
        }

        /// <summary>The block a place belongs to is that of the nearest joint centre, one to a square of the given size.</summary>
        private static double Block(double x, double y, double size, double height, double lean, int seed)
        {
            int column = (int)Math.Floor(x / size), row = (int)Math.Floor(y / size);
            double nearest = double.PositiveInfinity, z = 0;
            for (int j = row - 1; j <= row + 1; j++)
                for (int i = column - 1; i <= column + 1; i++)
                {
                    double dx = x - (i + Chance(i, j, seed)) * size, dy = y - (j + Chance(i, j, seed + 7)) * size, d = dx * dx + dy * dy;
                    if (d < nearest)
                        (nearest, z) = (d, height * (2 * Chance(i, j, seed + 13) - 1) + lean * (dx * (2 * Chance(i, j, seed + 19) - 1) + dy * (2 * Chance(i, j, seed + 23) - 1)));
                }
            return z;
        }

        private Func<double, double, double> Bumps(double size)
        {
            int seed = _random.Next();
            return (x, y) =>
            {
                int column = (int)Math.Floor(x / size), row = (int)Math.Floor(y / size);
                double tx = Smooth(x / size - column), ty = Smooth(y / size - row);
                double At(int i, int j) => 2 * Chance(column + i, row + j, seed) - 1;
                return (At(0, 0) * (1 - tx) + At(1, 0) * tx) * (1 - ty) + (At(0, 1) * (1 - tx) + At(1, 1) * tx) * ty;
            };
        }

        /// <summary>A number from 0 to 1 that is always the same for the same square.</summary>
        private static double Chance(int i, int j, int seed)
        {
            unchecked
            {
                uint h = (uint)(i * 374761393 + j * 668265263) ^ (uint)seed * 2654435761u;
                h = (h ^ h >> 13) * 1274126177u;
                h = (h ^ h >> 15) * 2246822519u;
                return (h ^ h >> 16) / 4294967296.0;
            }
        }

        private void Stand()
        {
            if (_standing)
                return;
            _standing = true;
            Array.Copy(_ground, _top, _top.Length);
            Array.Fill(_classes, TruthClass.Ground);
            // Lawn with paving patches, so colour alone never gives the answer away.
            double a = Between(0, 6), b = Between(0, 6);
            for (int node = 0; node < _colours.Length; node++)
            {
                double x = node % Size * Cell, y = node / Size * Cell;
                bool paved = Math.Sin(x / 9 + a) + Math.Cos(y / 11 + b) > 1.1;
                _colours[node] = paved ? 0x6E6E70 : 0x5F7A45;
            }
        }

        public void House(bool dugIn = false, bool large = false, int blurredSides = 0, bool wing = false, bool turf = false, bool atTerrace = false, int row = -1)
        {
            Stand();
            double halfLength = large ? Between(16, 27) : Between(5, 9), halfWidth = large ? Between(8, 14) : Between(3.5, 5.5);
            double cx = Between(35, 55), cy = Between(35, 55), angle = _downhill + Math.PI / 2 + Between(-.15, .15);
            if (row >= 0)
            {
                double along = (row - 1.5) * 20;
                (halfLength, cx, cy) = (Between(5, 7.5), 45 + along * Math.Cos(_downhill + Math.PI / 2), 45 + along * Math.Sin(_downhill + Math.PI / 2));
            }
            else if (atTerrace && _terrace is { } wall)
            {
                // Its back against the wall, on the lower ground.
                double off = halfWidth + Between(0, .6);
                (cx, cy, angle) = (wall.X + off * Math.Cos(wall.Angle), wall.Y + off * Math.Sin(wall.Angle), wall.Angle + Math.PI / 2);
            }
            else if (!dugIn)
                angle = Between(0, Math.PI);
            _house = (cx, cy, angle, halfLength, halfWidth);
            double low = double.PositiveInfinity, high = double.NegativeInfinity;
            Each((node, u, v) =>
            {
                if (Math.Abs(u) <= halfLength && Math.Abs(v) <= halfWidth)
                    (low, high) = (Math.Min(low, _ground[node]), Math.Max(high, _ground[node]));
            });
            double eave = dugIn ? Math.Max(high + Between(.1, .5), low + 2.2) : Math.Max(low + Between(2.4, 5.5), high + Between(1.2, 2.5));
            double pitch = Between(.15, .9) * (large ? .5 : 1), overhang = Between(0, .4);
            int kind = _random.Next(5);
            double wingU = Between(-.6, .6) * halfLength, wingHalf = halfWidth * Between(.5, .8), wingOut = halfWidth * Between(.8, 1.5);
            double Roof(double u, double v) => eave + kind switch
            {
                0 => 0,
                1 => pitch * .4 * (v + halfWidth),
                2 => pitch * Math.Min(halfWidth - Math.Abs(v), halfLength - Math.Abs(u)),
                _ => pitch * (halfWidth - Math.Abs(v)),
            };
            bool Covers(double u, double v) => Math.Abs(u) <= halfLength + overhang && Math.Abs(v) <= halfWidth + overhang ||
                wing && Math.Abs(u - wingU) <= wingHalf && v >= 0 && v <= halfWidth + wingOut;
            int colour = turf ? 0x5C7A3E : new[] { 0x2E3034, 0x8C3B2E, 0x9A9DA0, 0x3F7A5A, 0x55504A }[_random.Next(5)];
            Each((node, u, v) =>
            {
                if (!Covers(u, v))
                    return;
                bool main = Math.Abs(u) <= halfLength + overhang && Math.Abs(v) <= halfWidth + overhang;
                double z = main ? Roof(u, v) : eave - Math.Min(1, (eave - high) * .4);
                if (z <= _ground[node] + .05)
                    return;
                (_top[node], _classes[node], _colours[node]) = (z, TruthClass.Building, colour);
            });
            // The camera never saw this wall: the mesh runs from the eave out to the ground.
            for (int side = 0; side < blurredSides; side++)
            {
                int which = _random.Next(3), sign = _random.Next(2) * 2 - 1;
                double reach = Between(3, 11);
                Each((node, u, v) =>
                {
                    double outside = which == 0 ? sign * u - halfLength - overhang : -v - halfWidth - overhang;
                    double across = which == 0 ? Math.Abs(v) - halfWidth : Math.Abs(u) - halfLength;
                    if (outside <= 0 || outside >= reach || across > 0 || _classes[node] != TruthClass.Ground)
                        return;
                    double edge = Roof(which == 0 ? sign * (halfLength + overhang) : u, which == 0 ? v : -halfWidth - overhang);
                    _top[node] = Math.Max(_ground[node], edge + (_ground[node] - edge) * Smooth(outside / reach));
                    _classes[node] = TruthClass.Unknown;
                });
            }

            void Each(Action<int, double, double> visit)
            {
                for (int node = 0; node < _top.Length; node++)
                {
                    (double u, double v) = Local(node % Size * Cell, node / Size * Cell, cx, cy, angle);
                    visit(node, u, v);
                }
            }
        }

        public void Trees(int count, bool againstHouse)
        {
            Stand();
            for (int tree = 0; tree < count; tree++)
            {
                double radius = Between(1.2, 4.5), height = radius * Between(1, 2) + 1, x0 = Between(8, 82), y0 = Between(8, 82);
                if (againstHouse && tree < 3)
                {
                    double u = Between(-1, 1) * _house.HalfLength, v = (_random.Next(2) * 2 - 1) * (_house.HalfWidth + radius * Between(.6, 1));
                    (x0, y0) = (_house.X + u * Math.Cos(_house.Angle) - v * Math.Sin(_house.Angle), _house.Y + u * Math.Sin(_house.Angle) + v * Math.Cos(_house.Angle));
                }
                double a = Between(0, 6), b = Between(0, 6), direction = Between(0, 3);
                bool bare = _random.Next(3) == 0;
                for (int node = 0; node < _top.Length; node++)
                {
                    double dx = node % Size * Cell - x0, dy = node / Size * Cell - y0, r = Math.Sqrt(dx * dx + dy * dy) / radius;
                    if (r > 1 + .15 * Math.Sin(5 * Math.Atan2(dy, dx) + a))
                        continue;
                    (double p, double q) = Local(dx, dy, 0, 0, direction);
                    double z = _ground[node] + height * (.55 + .45 * Math.Sqrt(Math.Max(0, 1 - r * r))) + .3 * (Math.Sin(4.1 * p + a) + Math.Sin(3.3 * q + b) + Math.Sin(2.9 * p - 3.7 * q));
                    if (z > _top[node])
                        (_top[node], _classes[node], _colours[node]) = (z, TruthClass.Vegetation, bare ? 0x6A5A48 : 0x3C5A28);
                }
            }
        }

        public TruthSite Finish(string family, int seed)
        {
            Stand();
            // A photogrammetric mesh rounds every edge a little and carries low waves as well as grain.
            double[] top = Blur(_top, Between(.5, 1.6));
            double wave = Between(.01, .05), grain = Between(.005, .02), a = Between(0, 6);
            for (int node = 0; node < top.Length; node++)
            {
                double x = node % Size * Cell, y = node / Size * Cell;
                top[node] += wave * Math.Sin(1.9 * x + a) * Math.Sin(1.6 * y - a) + grain * (Between(-1, 1) + Between(-1, 1));
                int shade = _random.Next(-9, 10);
                _colours[node] = Channel(16) << 16 | Channel(8) << 8 | Channel(0);
                int Channel(int shift) => Math.Clamp((_colours[node] >> shift & 255) + shade, 0, 255);
            }
            return new TruthSite(family, seed, new ScanGrid(0, 0, Cell, Size, Size, top), _colours, _classes, _ground, _walls);
        }

        private static double[] Blur(double[] values, double sigma)
        {
            int reach = (int)Math.Ceiling(sigma * 3);
            double[] kernel = Enumerable.Range(-reach, 2 * reach + 1).Select(i => Math.Exp(-i * i / (2 * sigma * sigma))).ToArray();
            double sum = kernel.Sum();
            foreach (int stride in new[] { 1, Size })
            {
                var next = new double[values.Length];
                for (int node = 0; node < values.Length; node++)
                {
                    int at = stride == 1 ? node % Size : node / Size;
                    for (int k = -reach; k <= reach; k++)
                        next[node] += kernel[k + reach] / sum * values[node + (Math.Clamp(at + k, 0, Size - 1) - at) * stride];
                }
                values = next;
            }
            return values;
        }
    }
}
