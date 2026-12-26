namespace MoleHill.Rhino.Model;

/// <summary>One layer of a <see cref="BuildUpDefinition"/>: a thickness of one material.</summary>
public sealed class BuildUpLayer
{
    public const int DefaultSectionColorArgb = unchecked((int)0xFF8C8C8C);

    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "Layer";

    /// <summary>Thickness straight down in Z.</summary>
    [ModelLength]
    public double Thickness { get; set; } = 0.1;

    /// <summary>The Rhino render material the layer is made of, by name; null for none. It names the
    /// material for quantities, and is the material of the layer's solid when those are built.</summary>
    public string? MaterialName { get; set; }

    /// <summary>The hatch pattern the layer is drawn with in a section; null is Solid.</summary>
    public string? SectionHatchPatternName { get; set; }

    /// <summary>The colour of the layer's band in a section.</summary>
    public int SectionColorArgb { get; set; } = DefaultSectionColorArgb;

    /// <summary>The thickness the build uses: a negative or non-finite value counts as none.</summary>
    public double EffectiveThickness => double.IsFinite(Thickness) && Thickness > 0.0 ? Thickness : 0.0;
}
