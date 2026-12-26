using Rhino.DocObjects;

namespace MoleHill.Rhino.Services;

/// <summary>
/// The source objects one terrain's last build snapshot read, so the next one reads only what changed.
/// A snapshot is taken on Rhino's thread after every edit. Asking Rhino about 90,601 unchanged survey points
/// again held it up for a third of a second each time, though no single question costs more than half a microsecond.
/// </summary>
/// <remarks>
/// Rhino gives an object a new runtime serial number whenever its geometry is replaced. Its attributes change
/// under the same number, so the controller calls <see cref="Forget"/> for every attribute edit, replacement and
/// delete, its own included. A point is handed out again as it is, since reading one is only reading a location.
/// Any other geometry is copied afresh and only its measurements are reused: an earlier snapshot may still be
/// read by a worker, and Rhino's curves must not be queried from two threads.
/// </remarks>
internal sealed class SourceObjectCache
{
    /// <summary>An accepted source and what was asked of its attributes.</summary>
    internal sealed record Entry(ResolvedSourceObject Source, int LayerIndex, bool IsHidden, bool IsLocked);

    private Dictionary<uint, Entry> _last = new();
    private Dictionary<uint, Entry> _reading = new();

    public static bool Holds(ResolvedSourceObject source) =>
        !source.HasSourceTransform && !source.Geometry.HasUserData;

    /// <summary>What is known of this object, or null when it is new or changed. The layer is asked for again:
    /// a layer index can change without an event.</summary>
    public Entry? Find(RhinoObject obj) =>
        (_reading.TryGetValue(obj.RuntimeSerialNumber, out Entry? entry) || _last.TryGetValue(obj.RuntimeSerialNumber, out entry)) &&
        entry.LayerIndex == obj.Attributes.LayerIndex
            ? entry
            : null;

    public void Keep(RhinoObject obj, ResolvedSourceObject source)
    {
        if (Holds(source))
            _reading[obj.RuntimeSerialNumber] = new Entry(source, obj.Attributes.LayerIndex, obj.IsHidden, obj.IsLocked);
    }

    /// <summary>Keeps a known object under <paramref name="source"/>, its latest reading.</summary>
    public void KeepKnown(RhinoObject obj, Entry known, ResolvedSourceObject source) =>
        _reading[obj.RuntimeSerialNumber] = ReferenceEquals(source, known.Source) ? known : known with { Source = source };

    /// <summary>The object was edited or deleted: read it in full next time.</summary>
    public void Forget(uint runtimeSerialNumber)
    {
        _last.Remove(runtimeSerialNumber);
        _reading.Remove(runtimeSerialNumber);
    }

    /// <summary>The snapshot is complete: what it did not read is forgotten.</summary>
    public void Complete()
    {
        _last = _reading;
        _reading = new Dictionary<uint, Entry>(_last.Count);
    }
}
