using System.Text.Json;
using MoleHill.Rhino.Model;

namespace MoleHill.Rhino.Services;

/// <summary>
/// The document's build-up library as JSON. Kept beside the terrain list, not inside it, because the
/// library belongs to the document: every terrain shares it.
/// </summary>
internal static class BuildUpLibrarySerializer
{
    internal const int SchemaVersion = 1;

    public static string Serialize(IReadOnlyList<BuildUpDefinition> buildUps) =>
        JsonSerializer.Serialize(
            new Envelope { SchemaVersion = SchemaVersion, BuildUps = buildUps.ToList() },
            TerrainSerializer.SharedOptions);

    /// <summary>Reads a library. Null or blank is an empty library; a library from a newer build throws
    /// <see cref="NotSupportedException"/>, so the caller refuses to overwrite it.</summary>
    public static List<BuildUpDefinition> Deserialize(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return new List<BuildUpDefinition>();

        Envelope? envelope = JsonSerializer.Deserialize<Envelope>(json, TerrainSerializer.SharedOptions);
        if (envelope == null)
            return new List<BuildUpDefinition>();

        if (envelope.SchemaVersion > SchemaVersion)
        {
            throw new NotSupportedException(
                $"this document's build-up library uses version {envelope.SchemaVersion}, but this build of " +
                $"MoleHill reads up to version {SchemaVersion}. Update MoleHill to edit it.");
        }

        List<BuildUpDefinition> buildUps = envelope.BuildUps ?? new List<BuildUpDefinition>();
        buildUps.RemoveAll(item => item == null);
        foreach (BuildUpDefinition buildUp in buildUps)
        {
            buildUp.Name ??= "Build-up";
            buildUp.Layers ??= new List<BuildUpLayer>();
            buildUp.Layers.RemoveAll(layer => layer == null);
            foreach (BuildUpLayer layer in buildUp.Layers)
                layer.Name ??= "Layer";
        }

        return buildUps;
    }

    /// <summary>A deep copy, for a build snapshot that must not see later edits.</summary>
    public static BuildUpDefinition Clone(BuildUpDefinition buildUp) => new()
    {
        Id = buildUp.Id,
        Name = buildUp.Name,
        Layers = buildUp.Layers.Select(layer => new BuildUpLayer
        {
            Id = layer.Id,
            Name = layer.Name,
            Thickness = layer.Thickness,
            MaterialName = layer.MaterialName,
            SectionHatchPatternName = layer.SectionHatchPatternName,
            SectionColorArgb = layer.SectionColorArgb
        }).ToList()
    };

    private sealed class Envelope
    {
        public int SchemaVersion { get; set; }

        public List<BuildUpDefinition>? BuildUps { get; set; } = new();
    }
}
