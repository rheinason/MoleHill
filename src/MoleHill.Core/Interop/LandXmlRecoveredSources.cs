namespace MoleHill.Core.Interop;

/// <summary>What <see cref="LandXmlSourceRecovery.Recover"/> read back out of a surface's point order.</summary>
/// <param name="Contours">Level runs of three or more points.</param>
/// <param name="Breaklines">Corridor feature lines and every other recovered run.</param>
/// <param name="OrderedShare">Share of consecutive visible points joined by a TIN edge; below
/// <see cref="LandXmlSourceRecovery.MinimumOrderedShare"/> nothing is recovered.</param>
/// <param name="FeatureLineCount">Breaklines chained across corridor sections.</param>
/// <param name="SectionCount">Corridor sections that fed them (and are not returned themselves).</param>
public sealed record LandXmlRecoveredSources(
    IReadOnlyList<TinSurfaceSourceLine> Contours,
    IReadOnlyList<TinSurfaceSourceLine> Breaklines,
    double OrderedShare,
    int FeatureLineCount,
    int SectionCount)
{
    public bool IsEmpty => Contours.Count == 0 && Breaklines.Count == 0;
}
