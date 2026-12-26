using Eto.Drawing;
using MoleHill.Rhino.Services;
using Rhino;
using Rhino.DocObjects;
using Rhino.Geometry;

namespace MoleHill.Rhino.UI;

/// <summary>
/// Draws a small area the way a section fills it: a solid in its colour, or a hatch pattern's lines in that
/// colour on paper. One painter for the build-up section, its layer list and the pattern pickers, so a layer
/// looks the same in the panel as on the drawing.
/// </summary>
internal static class HatchSwatch
{
    /// <summary>Pattern geometry is asked for this much larger than drawn, so a few repeats fit a small swatch.</summary>
    private const int PatternReduction = 4;

    /// <summary>Fills <paramref name="area"/> with the pattern in <paramref name="color"/>; no frame.</summary>
    public static void Fill(Graphics g, RectangleF area, Color color, string? patternName)
    {
        IReadOnlyList<Line>? lines = PatternLines(patternName, area.Size);
        if (lines == null)
        {
            g.FillRectangle(color, area);
            return;
        }

        g.FillRectangle(UiTheme.SwatchPaper, area);
        g.SaveTransform();
        g.SetClip(area);
        foreach (Line line in lines)
        {
            // Rhino's preview box hangs below its origin: x to the right, y from 0 down to minus the height.
            g.DrawLine(
                color,
                area.X + (float)(line.FromX / PatternReduction),
                area.Y - (float)(line.FromY / PatternReduction),
                area.X + (float)(line.ToX / PatternReduction),
                area.Y - (float)(line.ToY / PatternReduction));
        }

        g.ResetClip();
        g.RestoreTransform();
    }

    /// <summary>A framed square of the pattern, for picker fields and their lists.</summary>
    public static Image Image(Color color, string? patternName)
    {
        int size = UiMetrics.IconSize;
        var bitmap = new Bitmap(size, size, PixelFormat.Format32bppRgba);
        using var g = new Graphics(bitmap);
        g.FillRectangle(UiTheme.MutedText, 0, 0, size, size);
        Fill(g, new RectangleF(1, 1, size - 2, size - 2), color, patternName);
        return bitmap;
    }

    /// <summary>The pattern's lines, or null for a fill drawn solid (Solid, or a pattern that is not there).</summary>
    private static IReadOnlyList<Line>? PatternLines(string? patternName, SizeF size)
    {
        if (RhinoDoc.ActiveDoc is not { } doc ||
            HatchPatternService.FindPattern(doc, patternName) is not { FillType: HatchPatternFillType.Lines } pattern)
            return null;

        int width = (int)Math.Ceiling(size.Width) * PatternReduction, height = (int)Math.Ceiling(size.Height) * PatternReduction;
        Line[]? lines = width > 0 && height > 0 ? pattern.CreatePreviewGeometry(width, height, 0.0) : null;
        return lines is { Length: > 0 } ? lines : null;
    }
}
