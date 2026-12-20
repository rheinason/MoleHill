using Eto.Drawing;
using Eto.Forms;
using MoleHill.Rhino.Registry;
using Rhino;
using Rhino.Render;

namespace MoleHill.Rhino.UI;

// Library fields (Blender's material picker): a choice of a document thing shown as its swatch and name in
// one flat field that opens a searchable list, with an x back to the default. Rows declared with
// ChoicePicker get one; every other choice keeps its segments or drop-down.
public sealed partial class MoleHillPanel
{
    private static readonly Dictionary<int, Bitmap> SwatchImages = new();

    /// <summary>A one-line row: a short label, then the control, then any buttons. Used by the picker rows.</summary>
    private Control CreateInlineRow(string label, string help, Control field, params Control?[] trailing)
    {
        var text = UiControls.Label(label);
        text.Width = UiMetrics.ShortLabel;
        ApplyHelp(text, help);
        var row = new StackLayout
        {
            Orientation = Orientation.Horizontal,
            Spacing = UiMetrics.SpaceSmall,
            VerticalContentAlignment = VerticalAlignment.Center,
            Items = { text, new StackLayoutItem(field, expand: true) }
        };
        foreach (Control? control in trailing)
        {
            if (control != null)
                row.Items.Add(control);
        }

        return row;
    }

    /// <summary>
    /// A choice as a library field. Picking from the list calls <paramref name="choose"/>; the x (shown only
    /// when the options have a default and something else is chosen) chooses the default.
    /// <paramref name="trailing"/> buttons go after the x (a build-up's New/Copy); <paramref name="swatchFor"/>
    /// draws an option's swatch where the picker kind cannot (a build-up's stack).
    /// </summary>
    private Control CreatePickerEditor(
        string label,
        IReadOnlyList<(string Key, string Label)> options,
        string selected,
        Action<string> choose,
        string help,
        ChoicePicker picker,
        Func<string, Image?>? swatchFor = null,
        params Control?[] trailing)
    {
        var field = CreatePickerField(options, selected, choose, picker, swatchFor);
        ApplyHelp(field, help);

        bool hasDefault = options.Any(option => option.Key == ZoneParameterCatalog.DefaultKey);
        IconButton? clear = hasDefault && selected != ZoneParameterCatalog.DefaultKey
            ? MakeIconButton(PanelButtonIcon.Clear, (_, _) => choose(ZoneParameterCatalog.DefaultKey),
                $"Clear: {options.First(option => option.Key == ZoneParameterCatalog.DefaultKey).Label}.")
            : null;

        return CreateInlineRow(label, help, field, new Control?[] { clear }.Concat(trailing).ToArray());
    }

    /// <summary>The field alone: the chosen option with its swatch, opening the list of every option.</summary>
    private static PickerField CreatePickerField(
        IReadOnlyList<(string Key, string Label)> options,
        string selected,
        Action<string> choose,
        ChoicePicker picker,
        Func<string, Image?>? swatchFor = null)
    {
        swatchFor ??= key => PickerSwatch(picker, key);
        (string Key, string Label)? current = options
            .Cast<(string Key, string Label)?>()
            .FirstOrDefault(option => string.Equals(option!.Value.Key, selected, StringComparison.OrdinalIgnoreCase));
        string text = current?.Label ?? (string.IsNullOrEmpty(selected) ? "None" : selected);
        bool muted = current == null || current.Value.Key == ZoneParameterCatalog.DefaultKey;

        var field = new PickerField(text, muted, current == null ? null : swatchFor(current.Value.Key));
        field.Browse += (_, _) =>
        {
            var images = new Dictionary<AddMenuEntry, Image?>();
            var entries = new List<AddMenuEntry>();
            foreach ((string key, string optionLabel) in options)
            {
                string chosen = key;
                var entry = new AddMenuEntry(optionLabel, null, null, null, () => choose(chosen));
                entries.Add(entry);
                images[entry] = swatchFor(key);
            }

            SearchableMenu.Show(field, entries, entry => images.TryGetValue(entry, out Image? image) ? image : null, text);
        };
        return field;
    }

    /// <summary>A picker option's swatch: a material's or a layer's colour; none for the default or a plain picker.</summary>
    private static Image? PickerSwatch(ChoicePicker picker, string key)
    {
        if (string.IsNullOrEmpty(key) || RhinoDoc.ActiveDoc is not { } doc)
            return null;

        int? argb = picker switch
        {
            ChoicePicker.MaterialSwatch => MaterialColorArgb(doc, key),
            ChoicePicker.LayerSwatch => AnalysisFormatting.ResolveLayerColorArgb(key),
            _ => null,
        };
        return argb is int value ? SwatchImage(value) : null;
    }

    private static int? MaterialColorArgb(RhinoDoc doc, string name)
    {
        foreach (RenderMaterial material in doc.RenderMaterials)
        {
            if (string.Equals(material.Name, name, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(material.DisplayName, name, StringComparison.OrdinalIgnoreCase))
                return material.ToMaterial(RenderTexture.TextureGeneration.Skip).DiffuseColor.ToArgb();
        }

        return null;
    }

    /// <summary>A small framed square of one colour, for picker fields and their lists. Cached per colour.</summary>
    private static Image SwatchImage(int argb)
    {
        if (SwatchImages.TryGetValue(argb, out Bitmap? cached))
            return cached;

        int size = UiMetrics.IconSize;
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppRgba);
        using (var g = new Graphics(bitmap))
        {
            g.FillRectangle(UiTheme.MutedText, 0, 0, size, size);
            g.FillRectangle(ToEtoColor(System.Drawing.Color.FromArgb(argb)), 1, 1, size - 2, size - 2);
        }

        SwatchImages[argb] = bitmap;
        return bitmap;
    }

    /// <summary>A checkbox that carries its own label, on one line.</summary>
    private Control CreateInlineCheckEditor(string label, bool value, Action<bool> commit, string help)
    {
        var check = new CheckBox { Text = label, Checked = value };
        ApplyHelp(check, help);
        check.CheckedChanged += (_, _) => commit(check.Checked == true);
        return check;
    }
}
