using MoleHill.Core.Scan;

namespace MoleHill.ScanTruth;

/// <summary>What a method got right on one site, in cells, metres and buildings.</summary>
public sealed class Score
{
    public long BuildingCells, BuildingAsGround, GroundCells, GroundAsObject, PlantCells, PlantAsGround;
    public int Buildings, Found, FoundCertain, FalseCertain, FalseReview;
    /// <summary>Metres of wall: standing clear of buildings, traced, traced in all, and traced where none stands.</summary>
    public double WallTrue, WallTraced, WallLines, WallFalse;
    public readonly List<double> GroundError = new();

    public void Add(Score other)
    {
        BuildingCells += other.BuildingCells; BuildingAsGround += other.BuildingAsGround; GroundCells += other.GroundCells;
        GroundAsObject += other.GroundAsObject; PlantCells += other.PlantCells; PlantAsGround += other.PlantAsGround;
        Buildings += other.Buildings; Found += other.Found; FoundCertain += other.FoundCertain;
        FalseCertain += other.FalseCertain; FalseReview += other.FalseReview; WallTrue += other.WallTrue; WallTraced += other.WallTraced; WallLines += other.WallLines; WallFalse += other.WallFalse; GroundError.AddRange(other.GroundError);
    }

    public static bool Cut { get; set; }
    public static bool Sort { get; set; }
    public static bool Part { get; set; }
    public static bool SeePast { get; set; }

    public static ScanGround.Options GroundOptions => new()
    {
        SmallestObject = 2, LargestObject = 48, InitialThreshold = .3, MaximumThreshold = 4, Margin = .5, MinimumObjectArea = 20, CutMetre = Cut ? 1 : 0, SortPieces = Sort,
    };

    public static ScanWalls.Options WallOptions => new() { MinimumHeight = .6, MinimumLength = 3, PlanTolerance = .25, VerticalTolerance = .1, BorderMargin = 2, MaximumWidth = 1, SeePast = SeePast };

    public static Score Measure(TruthSite site)
    {
        ScanGrid grid = site.Surface;
        ScanGround.Result ground = ScanGround.FromSurface(grid, GroundOptions, site.Colours);
        ScanBuildings.Result buildings = ScanBuildings.Extract(site.Mesh(), ground, site.Colours, new ScanBuildings.Options
        {
            FindRoofs = true, PartAtSteps = Part, MinimumArea = 20, MinimumHeight = 2, FootprintTolerance = .5, RoofTolerance = .3, MaximumRoofFaces = 12,
        });
        Score score = Measure(site, ground, buildings);
        score.AddWalls(site, ScanWalls.Trace(ground, WallOptions));
        return score;
    }

    public static Score Measure(TruthSite site, ScanGround.Result ground, ScanBuildings.Result buildings)
    {
        ScanGrid grid = site.Surface;
        var score = new Score();
        // Cells beside a change of class are nobody's fault: the raster puts them on either side.
        var sure = new bool[grid.NodeCount];
        int reach = Math.Max(1, (int)Math.Round(.5 / grid.CellSize));
        for (int node = 0; node < sure.Length; node++)
        {
            int column = node % grid.Columns, row = node / grid.Columns;
            sure[node] = column >= reach && row >= reach && column < grid.Columns - reach && row < grid.Rows - reach &&
                new[] { -reach, reach, -reach * grid.Columns, reach * grid.Columns }.All(d => site.Classes[node + d] == site.Classes[node]);
        }
        for (int node = 0; node < sure.Length; node++)
        {
            if (site.Ground != null && ground.Domain[node] && node % 7 == 0)
                score.GroundError.Add(Math.Abs(ground.Ground.Values[node] - site.Ground[node]));
            if (!sure[node] || !ground.Domain[node])
                continue;
            switch (site.Classes[node])
            {
                case TruthClass.Building: score.BuildingCells++; if (ground.IsGround[node]) score.BuildingAsGround++; break;
                case TruthClass.Ground: score.GroundCells++; if (!ground.IsGround[node]) score.GroundAsObject++; break;
                case TruthClass.Vegetation: score.PlantCells++; if (ground.IsGround[node]) score.PlantAsGround++; break;
            }
        }

        // A building is found when the outline and the true footprint overlap by half of their union.
        int[] labels = Label(site.Classes, grid.Columns, grid.Rows, out List<int> sizes);
        int smallest = (int)(20 / grid.NodeArea);
        score.Buildings = sizes.Count(size => size >= smallest);
        var found = new HashSet<int>();
        foreach (ScanBuildings.Building building in buildings.Buildings)
        {
            var hits = new Dictionary<int, int>();
            int inside = 0, unknown = 0;
            foreach (int node in Covered(building, grid))
            {
                inside++;
                if (site.Classes[node] == TruthClass.Unknown) unknown++;
                if (labels[node] >= 0) hits[labels[node]] = hits.GetValueOrDefault(labels[node]) + 1;
            }
            int best = hits.Count == 0 ? -1 : hits.MaxBy(hit => hit.Value).Key;
            bool matches = best >= 0 && hits[best] >= .5 * (inside - unknown + sizes[best] - hits[best]);
            if (matches && found.Add(best) && sizes[best] >= smallest)
            {
                score.Found++;
                if (!building.NeedsReview) score.FoundCertain++;
            }
            else if (!matches && hits.Values.Sum() + unknown < .5 * inside)
            {
                if (building.NeedsReview) score.FalseReview++; else score.FalseCertain++;
            }
        }
        return score;
    }

    private void AddWalls(TruthSite site, IReadOnlyList<ScanWalls.Wall> walls)
    {
        const double step = .25, near = 1;
        ScanGrid grid = site.Surface;
        int reach = (int)Math.Ceiling(1.5 / grid.CellSize);
        bool Clear(TruthWall wall)
        {
            int column = (int)Math.Round((wall.X - grid.OriginX) / grid.CellSize), row = (int)Math.Round((wall.Y - grid.OriginY) / grid.CellSize);
            for (int y = row - reach; y <= row + reach; y++)
                for (int x = column - reach; x <= column + reach; x++)
                    if (x < 0 || y < 0 || x >= grid.Columns || y >= grid.Rows || site.Classes[y * grid.Columns + x] is TruthClass.Building or TruthClass.Unknown)
                        return false;
            return true;
        }
        var traced = new List<(double X, double Y)>();
        foreach (double[] top in walls.Select(wall => wall.Top))
            for (int i = 3; i < top.Length; i += 3)
            {
                double dx = top[i] - top[i - 3], dy = top[i + 1] - top[i - 2];
                int count = Math.Max(1, (int)Math.Round(Math.Sqrt(dx * dx + dy * dy) / step));
                for (int k = 0; k < count; k++)
                    traced.Add((top[i - 3] + dx * (k + .5) / count, top[i - 2] + dy * (k + .5) / count));
            }
        bool Close(double ax, double ay, double bx, double by) => (ax - bx) * (ax - bx) + (ay - by) * (ay - by) <= near * near;
        TruthWall[] real = site.Walls.Where(wall => wall.Height >= WallOptions.MinimumHeight * 1.2 && Clear(wall)).ToArray();
        WallTrue = real.Length * step;
        WallTraced = real.Count(wall => traced.Any(p => Close(p.X, p.Y, wall.X, wall.Y))) * step;
        WallLines = traced.Count * step;
        // Low ends of a true wall are not false, only short of the length asked for.
        WallFalse = traced.Count(p => !site.Walls.Any(wall => wall.Height > .1 && Close(p.X, p.Y, wall.X, wall.Y))) * step;
    }

    private static IEnumerable<int> Covered(ScanBuildings.Building building, ScanGrid grid)
    {
        double[] xs = building.Footprints.SelectMany(loop => loop.Where((_, i) => i % 3 == 0)).ToArray(), ys = building.Footprints.SelectMany(loop => loop.Where((_, i) => i % 3 == 1)).ToArray();
        for (int row = Math.Max(0, (int)((ys.Min() - grid.OriginY) / grid.CellSize)); row < grid.Rows && grid.NodeY(row) <= ys.Max(); row++)
            for (int column = Math.Max(0, (int)((xs.Min() - grid.OriginX) / grid.CellSize)); column < grid.Columns && grid.NodeX(column) <= xs.Max(); column++)
            {
                double x = grid.NodeX(column), y = grid.NodeY(row);
                bool inside = false;
                foreach (double[] loop in building.Footprints)
                    for (int i = 0, j = loop.Length - 3; i < loop.Length; j = i, i += 3)
                        if (loop[i + 1] > y != loop[j + 1] > y && x < (loop[j] - loop[i]) * (y - loop[i + 1]) / (loop[j + 1] - loop[i + 1]) + loop[i])
                            inside = !inside;
                if (inside)
                    yield return row * grid.Columns + column;
            }
    }

    private static int[] Label(TruthClass[] classes, int columns, int rows, out List<int> sizes)
    {
        var labels = new int[classes.Length];
        Array.Fill(labels, -1);
        sizes = new List<int>();
        var queue = new Queue<int>();
        for (int seed = 0; seed < classes.Length; seed++)
        {
            if (classes[seed] != TruthClass.Building || labels[seed] >= 0)
                continue;
            int label = sizes.Count, size = 0;
            labels[seed] = label;
            queue.Enqueue(seed);
            while (queue.TryDequeue(out int node))
            {
                size++;
                int column = node % columns;
                foreach (int next in new[] { column > 0 ? node - 1 : -1, column + 1 < columns ? node + 1 : -1, node - columns, node + columns })
                    if (next >= 0 && next < classes.Length && classes[next] == TruthClass.Building && labels[next] < 0)
                    {
                        labels[next] = label;
                        queue.Enqueue(next);
                    }
            }
            sizes.Add(size);
        }
        return labels;
    }

    public static string Header => $"{"",-22}{"bldg=ground",12}{"ground=obj",12}{"plant=ground",13}{"ground p95",12}{"found",9}{"certain",9}{"false",7}{"f.review",9}{"walls traced",20}{"false wall",12}";

    public string Row(string name)
    {
        GroundError.Sort();
        string Share(long part, long whole) => whole == 0 ? "-" : (100.0 * part / whole).ToString("F1") + "%";
        return $"{name,-22}{Share(BuildingAsGround, BuildingCells),12}{Share(GroundAsObject, GroundCells),12}{Share(PlantAsGround, PlantCells),13}" +
            $"{(GroundError.Count == 0 ? "-" : GroundError[(int)(GroundError.Count * .95)].ToString("F2") + " m"),12}{$"{Found}/{Buildings}",9}{FoundCertain,9}{FalseCertain,7}{FalseReview,9}{$"{WallTraced:F0}/{WallTrue:F0} m {Share((long)WallTraced, (long)WallTrue)}",20}{$"{WallFalse:F0} m",12}";
    }
}
