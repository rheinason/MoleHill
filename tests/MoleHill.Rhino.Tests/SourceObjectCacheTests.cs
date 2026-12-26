using MoleHill.Rhino.Model;
using MoleHill.Rhino.Services;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;
using Xunit;

namespace MoleHill.Rhino.Tests;

/// <summary>A snapshot read through <see cref="SourceObjectCache"/> must be the one a full read gives.</summary>
public class SourceObjectCacheTests
{
    private static readonly Guid A = Guid.Parse("0a000000-0000-0000-0000-00000000000a");
    private static readonly Guid B = Guid.Parse("0a000000-0000-0000-0000-00000000000b");

    [RhinoNativeFact]
    public void Resolve_WithCacheAfterEdits_EqualsAFullRead()
    {
        using RhinoDoc doc = RhinoDoc.CreateHeadless(null);
        int survey = doc.Layers.Add("Survey", System.Drawing.Color.Gray);
        int other = doc.Layers.Add("Other", System.Drawing.Color.Gray);
        Guid[] ids = Enumerable.Range(0, 20)
            .Select(i => doc.Objects.AddPoint(new Point3d(i, i * 0.5, 0), new ObjectAttributes { LayerIndex = survey }))
            .ToArray();
        var set = new SourceReferenceSet { LayerPaths = { "Survey" }, ObjectIds = { ids[3] } };
        var cache = new SourceObjectCache();
        AssertSame(doc, set, cache);
        AssertSame(doc, set, cache);

        doc.Objects.Transform(ids[4], Transform.Translation(0, 0, 2), true);
        doc.Objects.AddPoint(new Point3d(50, 50, 1), new ObjectAttributes { LayerIndex = survey });
        AssertSame(doc, set, cache);

        // The controller does this from Rhino's attribute event.
        RhinoObject remapped = doc.Objects.FindId(ids[5]);
        cache.Forget(remapped.RuntimeSerialNumber);
        ObjectAttributes attributes = remapped.Attributes.Duplicate();
        attributes.LayerIndex = other;
        doc.Objects.ModifyAttributes(ids[5], attributes, true);
        AssertSame(doc, set, cache);
    }

    [RhinoNativeFact]
    public void SetFingerprint_IgnoresTheOrderButNotTheContent()
    {
        var set = new SourceReferenceSet { LayerPaths = { "Survey" } };
        ResolvedSourceObject a = Source(A, 1), b = Source(B, 2);
        ulong expected = TerrainBuildSnapshotBuilder.ComputeSourceSetFingerprint(set, new[] { a, b });

        Assert.Equal(expected, TerrainBuildSnapshotBuilder.ComputeSourceSetFingerprint(set, new[] { b, a }));
        Assert.NotEqual(expected, TerrainBuildSnapshotBuilder.ComputeSourceSetFingerprint(set, new[] { a, Source(B, 3) }));
        Assert.NotEqual(expected, TerrainBuildSnapshotBuilder.ComputeSourceSetFingerprint(set, new[] { Source(B, 1), Source(A, 2) }));
        Assert.NotEqual(expected, TerrainBuildSnapshotBuilder.ComputeSourceSetFingerprint(set, new[] { a }));
    }

    private static ResolvedSourceObject Source(Guid id, double z)
    {
        var point = new Point(new Point3d(0, 0, z));
        BoundingBox bounds = point.GetBoundingBox(true);
        return new ResolvedSourceObject
        {
            ObjectId = id, LayerPath = "Survey", Geometry = point, LocalBoundingBox = bounds, WorldBoundingBox = bounds,
            GeometryDataCrc = point.DataCRC(0u)
        };
    }

    private static void AssertSame(RhinoDoc doc, SourceReferenceSet set, SourceObjectCache cache)
    {
        var cached = Read(doc, set, cache);
        cache.Complete();
        var full = Read(doc, set, null);
        Assert.NotEmpty(full.Objects);
        Assert.Equal(full.Objects, cached.Objects);
        Assert.Equal(full.Diagnostics, cached.Diagnostics);
        Assert.Equal(full.Fingerprint, cached.Fingerprint);
    }

    private static (List<(Guid, string?, uint, Point3d)> Objects, string Diagnostics, ulong Fingerprint) Read(
        RhinoDoc doc, SourceReferenceSet set, SourceObjectCache? cache)
    {
        List<ResolvedSourceObject> objects = RhinoSourceResolver.ResolveObjects(doc, set, out SourceResolutionDiagnostics diagnostics, cache)
            .Select(obj => TerrainBuildSnapshotBuilder.CreateResolvedSourceObject(doc, obj, cache)!)
            .ToList();
        return (
            objects.Select(item => (item.ObjectId, item.LayerPath, item.GeometryDataCrc, ((Point)item.Geometry).Location)).ToList(),
            diagnostics.Describe(),
            TerrainBuildSnapshotBuilder.ComputeSourceSetFingerprint(set, objects));
    }
}
