namespace MoleHill.Rhino.Registry;

/// <summary>
/// How a <see cref="ParameterKind.Choice"/> row is picked when it is not a drop-down: a library field in the
/// Blender manner, the chosen item's swatch and name in one flat field that opens a searchable list, with an
/// x to return to the default. The value says which swatch the field and its list draw; the panel resolves
/// it against the document (a material's colour, a layer's colour).
/// </summary>
internal enum ChoicePicker
{
    /// <summary>Not a picker: segments or a drop-down, as the option count decides.</summary>
    None,

    /// <summary>A picker with names only, or with swatches its row draws itself (build-ups).</summary>
    Plain,

    /// <summary>A picker of hatch patterns, each drawn in miniature.</summary>
    PatternSwatch,

    /// <summary>A picker of render materials, each with its colour.</summary>
    MaterialSwatch,

    /// <summary>A picker of document layers, each with its colour.</summary>
    LayerSwatch,
}
