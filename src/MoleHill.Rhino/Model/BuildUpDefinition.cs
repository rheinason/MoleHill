namespace MoleHill.Rhino.Model;

/// <summary>
/// A named, reusable build-up: the layers under a finished surface, top first (paving, bedding, sub-base),
/// like a Revit compound structure. Zones reference one by <see cref="Id"/>, so editing it changes every
/// zone that uses it. Build-ups belong to the document, not to a terrain, so every terrain in the file
/// shares one library.
///
/// <para>Thickness is measured straight down in Z, never along the surface normal: a layer's volume is its
/// plan area times its thickness, and where two zones' formation levels differ the step at the seam is
/// vertical (as Vectorworks' and Revit's excavations are).</para>
/// </summary>
public sealed class BuildUpDefinition
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public string Name { get; set; } = "Build-up";

    /// <summary>The layers, top (finished surface) first.</summary>
    public List<BuildUpLayer> Layers { get; set; } = new();

    /// <summary>The depth from finished surface to formation: every layer's thickness, negatives ignored.</summary>
    public double TotalThickness => Layers.Sum(layer => layer.EffectiveThickness);
}
