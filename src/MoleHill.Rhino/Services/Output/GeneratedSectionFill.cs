namespace MoleHill.Rhino.Services;

/// <summary>
/// How Rhino fills a closed solid where a clipping plane or <c>ClippingDrawings</c> cuts it. Baked as a section
/// style on the object. The pattern is named, not indexed, because indices belong to a document.
/// </summary>
internal sealed record GeneratedSectionFill(string? HatchPatternName, double HatchScale, int ColorArgb);
