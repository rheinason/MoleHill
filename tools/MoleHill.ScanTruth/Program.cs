using System.Globalization;
using MoleHill.ScanTruth;

// dotnet run --project tools/MoleHill.ScanTruth -c Release -- [--seeds=12] [--first=0] [--dump=folder] [--cut] [--see-past] [--sort] [--part]
// Seeds 0-999 are for working on a method; 1000 and up are only for judging a finished one.
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int Value(string name, int fallback) => int.TryParse(args.FirstOrDefault(a => a.StartsWith($"--{name}="))?.Split('=')[1], out int value) ? value : fallback;
int seeds = Value("seeds", 12), first = Value("first", 0);
Score.Cut = args.Contains("--cut");
Score.Sort = args.Contains("--sort");
Score.Part = args.Contains("--part");
Score.SeePast = args.Contains("--see-past");
string? dump = args.FirstOrDefault(a => a.StartsWith("--dump="))?.Split('=', 2)[1];
var jobs = SiteFactory.Families.SelectMany(f => Enumerable.Range(first, seeds).Select(seed => (f.Name, Seed: seed))).ToArray();
var scores = new Score[jobs.Length];
Parallel.For(0, jobs.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount * 2 / 3) }, i =>
{
    TruthSite site = SiteFactory.Create(jobs[i].Name, jobs[i].Seed);
    scores[i] = Score.Measure(site);
    if (dump != null && jobs[i].Seed < first + 3)
        Dump(site, Path.Combine(dump, $"{jobs[i].Name.Replace(' ', '-').Replace(",", "")}-{jobs[i].Seed}.bin"));
});
Console.WriteLine(Score.Header);
var total = new Score();
foreach (var family in jobs.Select((job, i) => (job.Name, Score: scores[i])).GroupBy(entry => entry.Name))
{
    var sum = new Score();
    foreach (var entry in family) sum.Add(entry.Score);
    Console.WriteLine(sum.Row(family.Key));
    total.Add(sum);
}
Console.WriteLine(total.Row("all"));

static void Dump(TruthSite site, string path)
{
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    using var writer = new BinaryWriter(File.Create(path));
    writer.Write(site.Surface.Columns); writer.Write(site.Surface.Rows); writer.Write(site.Surface.CellSize);
    foreach (double z in site.Surface.Values) writer.Write((float)z);
    foreach (int colour in site.Colours) writer.Write(colour);
    foreach (TruthClass c in site.Classes) writer.Write((byte)c);
}
