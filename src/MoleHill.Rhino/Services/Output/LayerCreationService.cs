using Rhino;
using Rhino.DocObjects;

namespace MoleHill.Rhino.Services;

/// <summary>
/// The one place layers are created in the document, and the one place they are restyled.
///
/// Everything that writes MoleHill output goes through here — the build pipeline, applying a layer
/// template, and interactive commands like the curve inspector's labelling — so a layer looks the
/// same however it came to exist. There used to be two implementations with opposite rules about
/// existing layers, and which one you got depended on whether you had run a command.
///
/// The rule is <b>seed once</b>: a newly created layer takes its appearance from the template, and
/// after that the layer owns it. Edits in Rhino's Layers panel and per-detail print overrides
/// survive every rebuild and bake. Only the user applying the template (<see cref="ApplyTemplateToDocument"/>)
/// puts its appearance back on layers that already exist.
/// </summary>
internal static class LayerCreationService
{
    /// <summary>
    /// Creates a <c>::</c>-delimited layer path, seeding each layer it creates from that layer's own
    /// entry in <paramref name="table"/>.
    ///
    /// Appearance is matched per segment rather than applied wholesale down the path. Applying the
    /// leaf's appearance to its ancestors meant creating <c>Annotation::Sections::CutFill::Fill</c>
    /// restyled <c>Annotation</c> and <c>Annotation::Sections</c> to look like the fill, so a
    /// document ended up styled by whichever child happened to be written last.
    /// </summary>
    /// <param name="sourceLayer">Optional layer whose colour the leaf should copy — zone output
    /// takes its colour from the layer its boundary was read from, which identifies the zone.</param>
    /// <param name="leafAppearance">How a new leaf looks when the table does not declare it: a layer mirrored
    /// below a role (<c>Zones::Formation::Site::Lawn</c>) is only known once a boundary is read.</param>
    public static int EnsureLayerPath(
        RhinoDoc doc,
        string fullPath,
        LayerRoleTable table,
        Layer? sourceLayer = null,
        LayerAppearance? leafAppearance = null)
    {
        if (string.IsNullOrWhiteSpace(fullPath))
            return doc.Layers.CurrentLayerIndex;

        int parentIndex = -1;
        string currentPath = string.Empty;

        foreach (var segment in fullPath.Split(new[] { "::" }, StringSplitOptions.None))
        {
            currentPath = string.IsNullOrEmpty(currentPath) ? segment : $"{currentPath}::{segment}";
            bool isLeaf = string.Equals(currentPath, fullPath, StringComparison.OrdinalIgnoreCase);
            int index = doc.Layers.FindByFullPath(currentPath, -1);

            if (index >= 0)
            {
                parentIndex = index;
                continue;
            }

            var layer = new Layer { Name = segment };
            if (parentIndex >= 0)
                layer.ParentLayerId = doc.Layers[parentIndex].Id;

            LayerAppearance? appearance = table.TryGetLayerAppearance(currentPath) ?? (isLeaf ? leafAppearance : null);
            ApplyAppearance(doc, layer, appearance, isLeaf ? sourceLayer : null);
            parentIndex = doc.Layers.Add(layer);
        }

        return parentIndex >= 0 ? parentIndex : doc.Layers.CurrentLayerIndex;
    }

    /// <summary>
    /// What the user's Apply does, from the panel or <c>mhApplyLayerTemplate</c>: creates the missing layers and
    /// makes the existing ones look like the template again. One undo step, since it replaces edits made in
    /// the Layers panel.
    /// </summary>
    public static (int Created, int Restyled) ApplyTemplateToDocument(RhinoDoc doc, IEnumerable<LayerRoleTable> tables)
    {
        int created = 0;
        int restyled = 0;
        uint undoRecord = doc.BeginUndoRecord("Apply Layer Template");
        try
        {
            foreach (LayerRoleTable table in tables)
            {
                var counts = ApplyTemplate(doc, table, restyleExisting: true);
                created += counts.Created;
                restyled += counts.Restyled;
            }
        }
        finally
        {
            doc.EndUndoRecord(undoRecord);
        }

        return (created, restyled);
    }

    /// <summary>
    /// Creates every layer the template declares. Run when a document is first built, so the Layers panel
    /// shows where output is going before anything is baked — and so preview can resolve real layer colours
    /// instead of falling back to grey.
    /// </summary>
    /// <param name="restyleExisting">Also re-applies appearance to layers that already exist, discarding the
    /// user's Layers-panel edits. Never set by a build.</param>
    /// <returns>Layers created, and existing layers whose appearance changed.</returns>
    public static (int Created, int Restyled) ApplyTemplate(
        RhinoDoc doc,
        LayerRoleTable table,
        bool restyleExisting = false)
    {
        int restyled = 0;
        if (restyleExisting)
        {
            // Before creating anything, so only layers that were already there are counted.
            foreach (Layer layer in doc.Layers.Where(layer => !layer.IsDeleted).ToList())
            {
                string path = layer.FullPath;
                LayerAppearance? appearance = table.TryGetLayerAppearance(path) ?? table.MirroredLayerAppearance(path);
                if (appearance != null && RestyleLayer(doc, layer.Index, appearance))
                    restyled++;
            }
        }

        int created = 0;
        foreach (var (path, _) in table.AllLayers)
        {
            if (string.IsNullOrWhiteSpace(path) || doc.Layers.FindByFullPath(path, -1) >= 0)
                continue;

            created++;
            EnsureLayerPath(doc, path, table);
        }

        return (created, restyled);
    }

    private static void ApplyAppearance(
        RhinoDoc doc,
        Layer layer,
        LayerAppearance? appearance,
        Layer? sourceLayer)
    {
        if (appearance != null)
        {
            layer.Color = System.Drawing.Color.FromArgb(appearance.ColorArgb);
            layer.PlotColor = System.Drawing.Color.FromArgb(appearance.PrintColorArgb);

            // A null print width leaves Rhino's own default, which is what text layers want.
            if (appearance.PlotWeight.HasValue)
                layer.PlotWeight = appearance.PlotWeight.Value;

            // Only a linetype the document already has. Inventing one from a name would put a
            // definition in the user's document that they never asked for, and a template naming a
            // linetype this document has never heard of is better left continuous than guessed at.
            if (!string.IsNullOrWhiteSpace(appearance.LinetypeName))
            {
                int linetypeIndex = doc.Linetypes.Find(appearance.LinetypeName);
                if (linetypeIndex >= 0)
                    layer.LinetypeIndex = linetypeIndex;
            }
        }

        // An explicit source layer wins: it is carrying information (which zone this is) that the
        // template cannot know.
        if (sourceLayer != null)
        {
            layer.Color = sourceLayer.Color;
            layer.PlotColor = sourceLayer.PlotColor;
        }
    }

    /// <summary>
    /// Makes a layer look as if the template had just created it. False when it already did.
    ///
    /// The change is made on a copy and written back once. Setting a value on a document layer takes effect
    /// at once, and Rhino then undoes only the last of several such changes.
    /// </summary>
    private static bool RestyleLayer(RhinoDoc doc, int layerIndex, LayerAppearance appearance)
    {
        // What the template leaves open stays Rhino's default for a new layer.
        var target = new Layer();
        ApplyAppearance(doc, target, appearance, sourceLayer: null);

        Layer existing = doc.Layers[layerIndex];
        if (existing.Color.ToArgb() == target.Color.ToArgb() &&
            existing.PlotColor.ToArgb() == target.PlotColor.ToArgb() &&
            Math.Abs(existing.PlotWeight - target.PlotWeight) < 1e-9 &&
            existing.LinetypeIndex == target.LinetypeIndex)
        {
            return false;
        }

        var restyled = new Layer();
        restyled.CopyAttributesFrom(existing);
        restyled.Color = target.Color;
        restyled.PlotColor = target.PlotColor;
        restyled.PlotWeight = target.PlotWeight;
        restyled.LinetypeIndex = target.LinetypeIndex;
        return doc.Layers.Modify(restyled, layerIndex, quiet: true);
    }
}
