namespace MoleHill.Core.Interop;

/// <summary>What <see cref="LandXmlBreaklineJoiner.Join"/> made of a surface's breaklines.</summary>
/// <param name="Lines">The joined lines; a closed line repeats its first vertex last.</param>
/// <param name="InputLineCount">Breaklines read.</param>
/// <param name="InputSegmentCount">Segments read, counting a segment once per line that wrote it.</param>
/// <param name="UniqueSegmentCount">Segments left once a segment written twice counts once.</param>
/// <param name="GapJoinCount">End-to-end joins made across a gap.</param>
public sealed record LandXmlBreaklineJoinResult(
    IReadOnlyList<TinSurfaceSourceLine> Lines,
    int InputLineCount,
    int InputSegmentCount,
    int UniqueSegmentCount,
    int GapJoinCount);
