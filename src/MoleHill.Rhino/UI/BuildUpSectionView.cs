using Eto.Drawing;
using Eto.Forms;
using MoleHill.Rhino.Model;

namespace MoleHill.Rhino.UI;

/// <summary>
/// A build-up drawn as a detail drawing shows it: its layers to scale on the left, filled as a section fills
/// them, each led out to a line with its name and thickness. It is what a zone shows of its
/// build-up, which is edited on its own card.
/// Clicking it (or Enter/Space) raises <see cref="Activated"/>.
/// </summary>
internal sealed class BuildUpSectionView : Drawable
{
    private readonly IReadOnlyList<BuildUpLayer> _layers;
    private readonly Func<double, string> _formatLength;
    private readonly Font _font = SystemFonts.Default();
    private bool _hover;

    public BuildUpSectionView(IReadOnlyList<BuildUpLayer> layers, Func<double, string> formatLength)
    {
        _layers = layers;
        _formatLength = formatLength;
        Height = Math.Max(1, layers.Count) * SwatchList.RowHeight;
        CanFocus = true;
        Cursor = Cursors.Pointer;
        Paint += (_, e) => Draw(e.Graphics);
        MouseEnter += (_, _) => SetHover(true);
        MouseLeave += (_, _) => SetHover(false);
        MouseDown += (_, e) =>
        {
            if (e.Buttons != MouseButtons.Primary)
                return;

            e.Handled = true;
            Activated?.Invoke(this, EventArgs.Empty);
        };
        KeyDown += (_, e) =>
        {
            if (e.Key is not (Keys.Enter or Keys.Space))
                return;

            e.Handled = true;
            Activated?.Invoke(this, EventArgs.Empty);
        };
        GotFocus += (_, _) => Invalidate();
        LostFocus += (_, _) => Invalidate();
    }

    /// <summary>Raised when the user clicks the drawing.</summary>
    public event EventHandler? Activated;

    private void SetHover(bool hover)
    {
        _hover = hover;
        Invalidate();
    }

    private void Draw(Graphics g)
    {
        if (_hover)
            g.FillRectangle(UiTheme.IconHover, 0, 0, Width, Height);

        float lineHeight = TextFit.LineHeight(_font);
        if (_layers.Count == 0)
        {
            g.DrawText(_font, UiTheme.MutedText, UiMetrics.SpaceSmall, (Height - lineHeight) / 2f, "No layers");
            return;
        }

        // Inset by a hairline so the frame is not clipped at the control's edge.
        float columnWidth = UiMetrics.BuildUpColumnWidth;
        float columnTop = UiMetrics.SpaceSmall, columnHeight = Height - 2 * UiMetrics.SpaceSmall;
        float elbow = 1 + columnWidth + UiMetrics.SpaceMedium;
        float textX = elbow + UiMetrics.SpaceLarge + UiMetrics.SpaceSmall;
        IReadOnlyList<float> bands = BuildUpBandHeights.Fit(
            _layers.Select(layer => layer.EffectiveThickness).ToList(), columnHeight, UiMetrics.SpaceXSmall);

        float top = columnTop;
        for (int index = 0; index < _layers.Count; index++)
        {
            BuildUpLayer layer = _layers[index];
            float middle = (index + 0.5f) * SwatchList.RowHeight;
            var band = new RectangleF(1, top, columnWidth, bands[index]);
            if (band.Height > 0)
            {
                HatchSwatch.Fill(g, band, Color.FromArgb(layer.SectionColorArgb), layer.SectionHatchPatternName);
                g.DrawRectangle(UiTheme.MutedText, band);
                float bandMiddle = top + band.Height / 2f;
                g.DrawLine(UiTheme.MutedText, 1 + columnWidth, bandMiddle, elbow, middle);
                g.DrawLine(UiTheme.MutedText, elbow, middle, elbow + UiMetrics.SpaceLarge, middle);
            }

            string value = _formatLength(layer.Thickness);
            float valueX = Width - UiMetrics.SpaceSmall - _font.MeasureString(value).Width;
            g.DrawText(_font, UiTheme.MutedText, valueX, middle - lineHeight / 2f, value);
            g.DrawText(_font, UiTheme.PrimaryText, textX, middle - lineHeight / 2f,
                TextFit.Ellipsize(_font, layer.Name, valueX - UiMetrics.SpaceMedium - textX));
            top += band.Height;
        }

        if (HasFocus)
            g.DrawRectangle(UiTheme.FocusRing, 0.5f, 0.5f, Width - 1f, Height - 1f);
    }
}
