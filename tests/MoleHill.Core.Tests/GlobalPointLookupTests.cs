using MoleHill.Core.Grading;
using Xunit;

namespace MoleHill.Core.Tests;

public class GlobalPointLookupTests
{
    /// <summary>
    /// The first lookups read through the vertices and later ones use the index. Both must name the same vertex:
    /// the points sit on a grid of half a tolerance, so equal distances, duplicate positions and cell borders are
    /// common, and a private vertex must never be named.
    /// </summary>
    [Fact]
    public void Resolve_BeforeAndAfterTheIndexIsMade_NamesTheSameVertex()
    {
        const double tolerance = 0.01;
        var random = new Random(71);
        int found = 0;
        for (int run = 0; run < 300; run++)
        {
            double origin = run % 3 == 0 ? 350_000.0 : run % 3 == 1 ? 0.0 : -12.5;
            Point2D At() => new(origin + (random.Next(12) * tolerance * 0.5), origin + (random.Next(12) * tolerance * 0.5));
            var vertices = new List<double>();
            for (int i = 0; i < 25; i++)
            {
                Point2D p = At();
                vertices.AddRange(new[] { p.X, p.Y, i });
            }

            var scanned = new GlobalPointLookup(new List<double>(vertices), tolerance);
            var indexed = new GlobalPointLookup(new List<double>(vertices), tolerance);
            for (int i = 0; i < 40; i++)
                indexed.Resolve(new Point2D(vertices[0], vertices[1]), 0); // found every time, so it adds nothing
            Point2D hidden = At();
            Assert.Equal(scanned.AppendPrivate(hidden.X, hidden.Y, 99) >= 0, indexed.AppendPrivate(hidden.X, hidden.Y, 99) >= 0);
            for (int i = 0; i < 10; i++)
            {
                Point2D query = At();
                int fromIndex = indexed.Resolve(query, 0), fromScan = scanned.Resolve(query, 0);
                if (fromIndex < 25 || fromScan < 25)
                {
                    Assert.Equal(fromIndex, fromScan);
                    found++;
                }
                else
                    break; // both added a vertex, and the two lists now number theirs differently
            }
        }

        Assert.True(found > 500, $"only {found} lookups found a vertex");
    }
}
