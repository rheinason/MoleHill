using System.Runtime.CompilerServices;
using MoleHill.Rhino.Model;
using Rhino.Geometry;

namespace MoleHill.Rhino.Services;

internal sealed class GeneratedRhinoObject
{
    private readonly Dictionary<(int SourceIdentity, string DisplayText), TextEntity> _previewTextCache = new();
    private Brep? _previewBrepSource;
    private Mesh[]? _previewBrepMeshes;
    private Hatch? _previewHatchSource;
    private Curve[]? _previewHatchCurves;
    private readonly Dictionary<object, TextEntity?> _resolvedPreviewText = new(ReferenceEqualityComparer.Instance);
    private bool _previewDisplayTextInitialized;
    private string? _previewDisplayText;

    /// <summary>
    /// Where this output belongs. Required and non-nullable on purpose: it makes the compiler ask
    /// every producer the question, which is how markers, marker labels, scatter instances and
    /// grading auxiliary output stopped silently baking onto whatever layer the user happened to be
    /// working on. The layer path and the appearance are both resolved from it.
    /// </summary>
    public required LayerRole Role { get; init; }

    public GeometryBase? Geometry { get; init; }

    public required string Name { get; init; }

    public GeneratedObjectKind Kind { get; init; }

    public Guid? AnalysisId { get; init; }

    public Guid? ZoneId { get; init; }

    public int? ColorArgb { get; init; }

    /// <summary>
    /// Whether this output's colour and plot weight come from its layer or from the object itself.
    /// Drawing output (section lines, grid, ticks, labels, hatches, contours) is <see
    /// cref="GeneratedAppearanceSource.Layer"/> so a drawing's appearance is governed by the layer table
    /// the office controls. Output whose colour carries meaning — zone colours, analysis colour ramps —
    /// stays <see cref="GeneratedAppearanceSource.Object"/>.
    /// </summary>
    public GeneratedAppearanceSource AppearanceSource { get; init; } = GeneratedAppearanceSource.Object;

    public string? LayerPath { get; init; }

    public string? SourceLayerPath { get; init; }

    public string? MaterialName { get; init; }

    /// <summary>How Rhino fills the object where it is cut; null leaves that to its layer.</summary>
    public GeneratedSectionFill? SectionFill { get; init; }

    public string? InstanceDefinitionName { get; init; }

    public MarkerBlockTemplate MarkerBlockTemplate { get; init; }

    public IReadOnlyDictionary<string, string>? InstanceUserStrings { get; init; }

    public Transform InstanceTransform { get; init; } = Transform.Identity;

    public double? PlotWeight { get; init; }

    /// <summary>
    /// Stacking order within a section drawing: lower draws first, so higher wins where lines coincide.
    ///
    /// Sections are flat, and their pieces overlap constantly — existing ground runs under the proposed
    /// profile wherever nothing was graded, and both run over the cut/fill tint. Left to chance, whichever
    /// happened to be drawn last won, and the subject of the drawing could end up hidden behind its own
    /// context. Rhino honours this per object, so it survives baking as well as preview.
    /// </summary>
    public int DisplayOrder { get; init; }

    /// <summary>When set, this is a scatter instance owned by the given scatter definition; the display
    /// conduit uses the definition's preview mode/cap to decide how to draw it. Bake ignores this.</summary>
    public Guid? ScatterDefinitionId { get; init; }

    /// <summary>
    /// Builds the transient Brep render mesh once and reuses it for every conduit frame. Drawing a
    /// naked Brep directly asks the display pipeline to tessellate it opportunistically; on long,
    /// thin wall faces that can produce a different corner from the document object's render mesh.
    ///
    /// The per-face meshes are appended into one (unwelded, so creases stay sharp): each is a separate
    /// draw call in every display pass, and a stair's or wall's faces are many and small. Measured on a
    /// terrain whose 198 wall and stair Breps tessellated into 1,177 meshes of 36k triangles in all,
    /// drawing them took ~330 ms of each seven-pass Shaded frame.
    /// </summary>
    internal IReadOnlyList<Mesh> GetPreviewBrepMeshes(Brep source, MeshingParameters? meshingParameters = null)
    {
        if (ReferenceEquals(_previewBrepSource, source) && _previewBrepMeshes != null)
            return _previewBrepMeshes;

        _previewBrepSource = source;
        MeshingParameters parameters = meshingParameters ?? MeshingParameters.QualityRenderMesh;
        var kept = new List<Mesh>();
        foreach (Mesh mesh in Mesh.CreateFromBrep(source, parameters) ?? Array.Empty<Mesh>())
        {
            if (mesh.IsValid && mesh.Faces.Count > 0)
                kept.Add(mesh);
            else
                mesh.Dispose();
        }

        if (kept.Count > 1)
        {
            var joined = new Mesh();
            joined.Append(kept);
            foreach (Mesh part in kept)
                part.Dispose();
            if (joined.Normals.Count != joined.Vertices.Count)
                joined.Normals.ComputeNormals();
            kept = new List<Mesh> { joined };
        }

        _previewBrepMeshes = kept.ToArray();
        return _previewBrepMeshes;
    }

    /// <summary>
    /// The pattern lines of a hatch, for drawing it in the viewport the way it will bake.
    ///
    /// The display pipeline can only fill a hatch with a flat colour — there is no call that renders
    /// its pattern, and DrawObject needs a real document object, which a preview by definition does
    /// not have. Exploding gives the pattern geometry directly, and needs no document access, so it
    /// can happen off the document thread like the rest of the preview geometry.
    ///
    /// Returns empty for a solid fill, which is the common case and is drawn faster as a fill, and
    /// for a pattern that explodes into more curves than is worth drawing per frame — a hatch scaled
    /// far too fine can produce tens of thousands of segments, and a flat tint is a better outcome
    /// than a stalled viewport.
    /// </summary>
    internal IReadOnlyList<Curve> GetPreviewHatchCurves(Hatch source)
    {
        const int MaxPreviewCurves = 5000;

        if (ReferenceEquals(_previewHatchSource, source) && _previewHatchCurves != null)
            return _previewHatchCurves;

        _previewHatchSource = source;
        _previewHatchCurves = Array.Empty<Curve>();

        try
        {
            GeometryBase[]? exploded = source.Explode();
            if (exploded != null)
            {
                var curves = exploded.OfType<Curve>().ToArray();
                if (curves.Length > 0 && curves.Length <= MaxPreviewCurves)
                    _previewHatchCurves = curves;

                // Whatever is not kept for drawing was never seen by anyone; release it now.
                foreach (GeometryBase piece in exploded)
                {
                    if (piece is not Curve || !ReferenceEquals(_previewHatchCurves, curves))
                        piece.Dispose();
                }
            }
        }
        catch (Exception)
        {
            // A pattern Rhino cannot explode previews as a flat fill rather than not at all.
        }

        return _previewHatchCurves;
    }

    /// <summary>
    /// The text <paramref name="source"/> shows in preview: a copy with each block field filled from this
    /// object's payload, or the source itself when it has none (fixed text in a block draws as written).
    /// </summary>
    internal TextEntity GetResolvedPreviewText(TextEntity source)
    {
        if (_resolvedPreviewText.TryGetValue(source, out TextEntity? cached))
            return cached ?? source;

        TextEntity? resolved = null;
        if (AnnotationBlockLibrary.TryResolveFields(source.RichText, InstanceUserStrings, out string text) &&
            source.Duplicate() is TextEntity clone)
        {
            clone.RichText = text;
            resolved = clone;
        }

        _resolvedPreviewText[source] = resolved;
        return resolved ?? source;
    }

    internal TextEntity? GetPreviewTextEntity(TextEntity source, string displayText)
    {
        var key = (RuntimeHelpers.GetHashCode(source), displayText);
        if (_previewTextCache.TryGetValue(key, out TextEntity? cached))
            return cached;

        if (source.Duplicate() is not TextEntity clone)
            return null;

        clone.RichText = displayText;
        _previewTextCache[key] = clone;
        return clone;
    }

    internal bool TryGetPreviewDisplayText(out string displayText)
    {
        if (!_previewDisplayTextInitialized)
        {
            _previewDisplayTextInitialized = true;
            if (InstanceUserStrings is { Count: > 0 } userStrings)
            {
                string prefix = GetUserString(userStrings, GeneratedBlockCatalog.PrefixToken);
                string value = GetUserString(userStrings, GeneratedBlockCatalog.ValueToken);
                string suffix = GetUserString(userStrings, GeneratedBlockCatalog.SuffixToken);
                string combined = string.Concat(prefix, value, suffix);
                _previewDisplayText = !string.IsNullOrWhiteSpace(combined)
                    ? combined
                    : GetUserString(userStrings, GeneratedBlockCatalog.DisplayToken);
            }
        }

        displayText = _previewDisplayText ?? string.Empty;
        return !string.IsNullOrWhiteSpace(displayText);
    }

    private static string GetUserString(IReadOnlyDictionary<string, string> userStrings, string key)
    {
        return userStrings.TryGetValue(key, out string? value) && value != null
            ? value
            : string.Empty;
    }
}

/// <summary>Where a generated object's colour and plot weight come from. See
/// <see cref="GeneratedRhinoObject.AppearanceSource"/>.</summary>
internal enum GeneratedAppearanceSource
{
    /// <summary>Colour/plot weight are set on the object (the colour carries information).</summary>
    Object,

    /// <summary>Colour/plot weight stay ByLayer so the layer table governs the printed result.</summary>
    Layer
}
