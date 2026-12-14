using MoleHill.Rhino.Model;
using MoleHill.Rhino.Services;
using Xunit;

namespace MoleHill.Rhino.Tests;

public sealed class SurfaceImageModelTests
{
    [Fact]
    public void Serialize_SurfaceImage_RoundTripsObjectsAndLayers()
    {
        var frame = Guid.NewGuid();
        var terrain = new TerrainDefinition();
        terrain.SurfaceImage.ReplaceObjects(new[] { frame });
        terrain.SurfaceImage.AddLayer("Site::Orthophoto");

        TerrainDefinition restored = Assert.Single(TerrainSerializer.Deserialize(TerrainSerializer.Serialize(new[] { terrain })));

        Assert.Equal(new[] { frame }, restored.SurfaceImage.ObjectIds);
        Assert.Equal(new[] { "Site::Orthophoto" }, restored.SurfaceImage.LayerPaths);
    }

    [Fact]
    public void Deserialize_DocumentWithoutSurfaceImage_HasEmptySet()
    {
        string json = TerrainSerializer.Serialize(new[] { new TerrainDefinition() })
            .Replace("\"surfaceImage\"", "\"unusedSurfaceImage\"", StringComparison.OrdinalIgnoreCase);

        TerrainDefinition restored = Assert.Single(TerrainSerializer.Deserialize(json));

        Assert.NotNull(restored.SurfaceImage);
        Assert.False(restored.SurfaceImage.HasReferences);
    }

    [Fact]
    public void EnumerateSourceSets_ExcludesSurfaceImage_SoAFrameEditNeverRebuilds()
    {
        var terrain = new TerrainDefinition();
        terrain.SurfaceImage.ReplaceObjects(new[] { Guid.NewGuid() });

        Assert.DoesNotContain(terrain.SurfaceImage, terrain.EnumerateSourceSets());
        // Copy and transfer still find it, so a duplicated terrain keeps its photo and an exported one drops the ids.
        Assert.Contains(terrain.SurfaceImage, TerrainTransfer.SourceSets(terrain));
    }

    [Fact]
    public void References_MatchesObjectAndLayerCaseInsensitively()
    {
        var frame = Guid.NewGuid();
        var terrain = new TerrainDefinition();
        terrain.SurfaceImage.ReplaceObjects(new[] { frame });
        terrain.SurfaceImage.AddLayer("Site::Orthophoto");

        Assert.True(SurfaceImageService.References(terrain, frame, Array.Empty<string?>()));
        Assert.True(SurfaceImageService.References(terrain, Guid.NewGuid(), new string?[] { "site::orthophoto" }));
        Assert.False(SurfaceImageService.References(terrain, Guid.NewGuid(), new string?[] { "Site::Other", null }));
    }
}
