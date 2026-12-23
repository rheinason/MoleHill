using Rhino.DocObjects;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

/// <summary>
/// The source objects one terrain's last build snapshot read, so the next one measures only what changed.
/// A snapshot is taken on Rhino's thread, at the start of every drag and after every edit; measuring 22,801
/// unchanged survey points again held Rhino up for a tenth of a second each time.
/// </summary>
/// <remarks>
/// Rhino gives an object a new runtime serial number whenever it is replaced, so id and serial together say it
/// is unchanged. A point is handed out again as it is, since reading one is only reading a location. Any other
/// geometry is copied afresh and only its measurements are reused: an earlier snapshot may still be read by a
/// worker, and Rhino's curves must not be queried from two threads.
/// </remarks>
internal sealed class SourceObjectCache
{
    private Dictionary<Guid, (uint Serial, ResolvedSourceObject Source)> _last = new();
    private Dictionary<Guid, (uint Serial, ResolvedSourceObject Source)> _reading = new();

    public static bool Holds(ResolvedSourceObject source) =>
        !source.HasSourceTransform && !source.Geometry.HasUserData;

    public ResolvedSourceObject? Find(RhinoObject obj) =>
        (_reading.TryGetValue(obj.Id, out var entry) || _last.TryGetValue(obj.Id, out entry)) &&
        entry.Serial == obj.RuntimeSerialNumber
            ? entry.Source
            : null;

    public void Keep(RhinoObject obj, ResolvedSourceObject source)
    {
        if (Holds(source))
            _reading[obj.Id] = (obj.RuntimeSerialNumber, source);
    }

    /// <summary>The snapshot is complete: what it did not read is forgotten.</summary>
    public void Complete()
    {
        _last = _reading;
        _reading = new Dictionary<Guid, (uint, ResolvedSourceObject)>(_last.Count);
    }
}
