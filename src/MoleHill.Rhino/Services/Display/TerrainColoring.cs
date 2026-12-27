using System.Text.Json;
using MoleHill.Core.Analysis;
using MoleHill.Core.Engine;
using MoleHill.Rhino.Model;
using MoleHill.Rhino.Registry;
using MoleHill.Shared;
using Rhino;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

/// <summary>
/// What colouring a terrain reads besides its mesh and its card: from the document when a colour setting is
/// edited, or from the build's snapshot when the worker colours the terrain it has just finished.
/// </summary>
internal sealed record TerrainColoringInputs(
    double NorthAzimuthDegrees,
    double Tolerance,
    Func<SourceReferenceSet, List<Curve>> ResolveCurves,
    Func<SourceReferenceSet, List<Mesh>> ResolveMeshes,
    Func<Guid, Mesh?> ResolveReferenceTerrain)
{
    public static TerrainColoringInputs FromDocument(RhinoDoc doc, Func<Guid, Mesh?>? resolveReferenceTerrain) => new(
        DocumentNorth.AzimuthDegrees(doc),
        doc.ModelAbsoluteTolerance,
        set => RhinoSourceResolver.ResolveCurves(doc, set),
        set => RhinoSourceResolver.ResolveMeshes(doc, set),
        resolveReferenceTerrain ?? (_ => null));

    /// <summary>For a worker: everything the card compares with is read from the document now.</summary>
    public static TerrainColoringInputs ReadNow(
        RhinoDoc doc, TerrainDefinition card, IReadOnlyDictionary<Guid, Mesh> referenceTerrains)
    {
        var curves = new Dictionary<SourceReferenceSet, List<Curve>>(ReferenceEqualityComparer.Instance);
        var meshes = new Dictionary<SourceReferenceSet, List<Mesh>>(ReferenceEqualityComparer.Instance);
        if (TerrainColoring.ReadsOtherGeometry(card))
        {
            foreach (SourceReferenceSet set in TerrainAnalysisPreviewBuilder.FindColoringAnalysis(card)!.EnumerateSourceSets())
            {
                curves[set] = RhinoSourceResolver.ResolveCurves(doc, set);
                meshes[set] = RhinoSourceResolver.ResolveMeshes(doc, set);
            }
        }

        return new TerrainColoringInputs(
            DocumentNorth.AzimuthDegrees(doc),
            doc.ModelAbsoluteTolerance,
            set => curves[set],
            set => meshes[set],
            id => referenceTerrains.GetValueOrDefault(id));
    }

    /// <summary>Only until the build ends: the snapshot's reference terrains are disposed with it.</summary>
    public static TerrainColoringInputs FromSnapshot(TerrainBuildSnapshot snapshot) => new(
        snapshot.NorthAzimuthDegrees,
        snapshot.ModelAbsoluteTolerance,
        set => TerrainBuildSnapshotResolver.ResolveCurves(snapshot, set),
        set => TerrainBuildSnapshotResolver.ResolveMeshes(snapshot, set),
        id => snapshot.SectionTerrains.TryGetValue(id, out TerrainSectionReferenceSnapshot? reference) ? reference.Mesh : null);
}

/// <summary>
/// A terrain coloured by its active analysis: the mesh to draw and what the legend and card say about it.
/// A finished build brings one along, made on the worker, because colouring half a million faces on Rhino's
/// thread froze it for most of a second after every edit. <see cref="Key"/> says which settings it shows, so
/// one overtaken by a colour edit is not used.
/// </summary>
internal sealed record TerrainColoring(
    string Key,
    Mesh? PreviewMesh,
    Guid? AnalysisId,
    string? Label,
    AnalysisRange? Range,
    double[]? Distribution,
    DrainagePreviewCache Drainage)
{
    public static bool HasColors(TerrainDefinition terrain) =>
        terrain.ShowAnalysisOutputs && TerrainAnalysisPreviewBuilder.FindColoringAnalysis(terrain) != null;

    /// <summary>The terrain in its own colour.</summary>
    public static TerrainColoring Plain(string key, DrainagePreviewCache drainage) =>
        new(key, null, null, null, null, null, drainage);

    /// <summary>Everything but the ground that decides the colours.</summary>
    public static string KeyOf(TerrainDefinition terrain, double northAzimuthDegrees, double tolerance)
    {
        AnalysisDefinition? analysis = TerrainAnalysisPreviewBuilder.FindColoringAnalysis(terrain);
        string card = analysis == null || !HasColors(terrain)
            ? "plain"
            : JsonSerializer.Serialize(analysis, analysis.GetType(), TerrainSerializer.SharedOptions);
        return FormattableString.Invariant(
            $"{System.Drawing.Color.FromArgb(terrain.TerrainColorArgb).A}|{northAzimuthDegrees:R}|{tolerance:R}|{card}");
    }

    /// <summary>What <see cref="TerrainAnalysisPreviewBuilder.Color"/> reads of a terrain, copied, so a worker can
    /// colour by it while the card is edited.</summary>
    public static TerrainDefinition CardOf(TerrainDefinition terrain)
    {
        var card = new TerrainDefinition
        {
            TerrainColorArgb = terrain.TerrainColorArgb,
            ShowAnalysisOutputs = terrain.ShowAnalysisOutputs
        };
        if (TerrainAnalysisPreviewBuilder.FindColoringAnalysis(terrain) is { } analysis)
        {
            string json = JsonSerializer.Serialize(analysis, analysis.GetType(), TerrainSerializer.SharedOptions);
            card.Analyses.Add((AnalysisDefinition)JsonSerializer.Deserialize(json, analysis.GetType(), TerrainSerializer.SharedOptions)!);
        }

        return card;
    }

    /// <summary>
    /// Colours the mesh a build has just finished and readies what the first redraw would otherwise compute on
    /// Rhino's thread: the shading copy and the bounds. Runs on the build's worker.
    /// </summary>
    public static TerrainColoring Prepare(
        TerrainBuildSnapshot snapshot, Mesh terrainMesh, Mesh baseMesh, IReadOnlyList<ConstraintPolyline> designLines)
    {
        TerrainColoring coloring = TerrainAnalysisPreviewBuilder.Color(
            snapshot.Terrain, terrainMesh, baseMesh, new DrainagePreviewCache(), TerrainColoringInputs.FromSnapshot(snapshot));
        ReadyForDrawing(coloring.PreviewMesh ?? terrainMesh, designLines, snapshot.ModelAbsoluteTolerance);
        return coloring;
    }

    /// <remarks>The copy is kept per mesh, so one made without the designed lines would hide their creases for good.</remarks>
    public static void ReadyForDrawing(Mesh mesh, IReadOnlyList<ConstraintPolyline> designLines, double tolerance)
    {
        TerrainPresentationMesh.CreateForDisplay(mesh, designLines, tolerance);
        mesh.GetBoundingBox(accurate: true);
    }

    /// <summary>True when the active card compares with other geometry, which the build's own analysis stage
    /// may be reading at the same moment. Rhino curves are not safe to query from two threads.</summary>
    public static bool ReadsOtherGeometry(TerrainDefinition terrain) =>
        TerrainAnalysisPreviewBuilder.FindColoringAnalysis(terrain) is { } analysis &&
        AnalysisTypeRegistry.ForType(analysis.GetType())?.ColoringReadsOtherGeometry == true;
}
