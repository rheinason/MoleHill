namespace MoleHill.Rhino.Services;

/// <summary>
/// The Earthworks figure measured at formation level, which only the zone stage can compute (it alone knows
/// which ground each zone owns). Applied to the Earthworks summary after the zone stage, fresh or cached, so
/// a cached Earthworks result is never patched in place.
/// </summary>
internal sealed record FormationEarthwork(Guid AnalysisId, double CutVolume, double FillVolume, bool IsEstimated);
