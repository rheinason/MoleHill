using Eto.Drawing;
using Eto.Forms;

namespace MoleHill.Rhino.UI;

/// <summary>
/// A compact list with one selected row, the way Blender lists material slots or vertex groups: each row a
/// colour, a name and a value (a build-up layer's thickness), and only the selected row edited, in one place
/// under the list. That replaces a stack of per-row editors, each with its own arrows and menus, with one
/// line per row.
///
/// Drawn, like <see cref="SegmentedControl"/>: click to select, Up/Down to move the selection, hover and
/// focus feedback. The buttons that add, remove and move rows sit beside it and belong to the caller.
/// </summary>
internal sealed class SwatchList : Drawable
{
    private readonly IReadOnlyList<SwatchListRow> _rows;
    private readonly Font _font = SystemFonts.Default();
    private readonly string _emptyText;
    private int _selected;
    private int _hover = -1;

    public SwatchList(IReadOnlyList<SwatchListRow> rows, int selectedIndex, string emptyText)
    {
        _rows = rows;
        _emptyText = emptyText;
        _selected = rows.Count == 0 ? -1 : Math.Clamp(selectedIndex, 0, rows.Count - 1);
        Height = Math.Max(1, rows.Count) * RowHeight + 2;
        CanFocus = true;
        Paint += (_, e) => Draw(e.Graphics);

        MouseMove += (_, e) => SetHover(RowAt(e.Location.Y));
        MouseLeave += (_, _) => SetHover(-1);
        MouseDown += (_, e) =>
        {
            e.Handled = true;
            if (!Enabled || e.Buttons != MouseButtons.Primary)
                return;

            Focus();
            Select(RowAt(e.Location.Y));
        };
        KeyDown += (_, e) =>
        {
            if (!Enabled || e.Key is not (Keys.Up or Keys.Down))
                return;

            Select(_selected + (e.Key == Keys.Down ? 1 : -1));
            e.Handled = true;
        };
        GotFocus += (_, _) => Invalidate();
        LostFocus += (_, _) => Invalidate();
        EnabledChanged += (_, _) => Invalidate();
    }

    /// <summary>A row's height: a line of text with room around it, tighter than an input field.</summary>
    public static int RowHeight => UiMetrics.IconSize + 2 * UiMetrics.SpaceSmall;

    public int SelectedIndex => _selected;

    /// <summary>Raised when the user selects a different row.</summary>
    public event EventHandler? SelectedIndexChanged;

    private void Select(int index)
    {
        if (index < 0 || index >= _rows.Count || index == _selected)
            return;

        _selected = index;
        Invalidate();
        SelectedIndexChanged?.Invoke(this, EventArgs.Empty);
    }

    private void SetHover(int index)
    {
        if (index == _hover)
            return;

        _hover = index;
        Invalidate();
    }

    private int RowAt(float y)
    {
        int index = (int)((y - 1) / RowHeight);
        return index >= 0 && index < _rows.Count ? index : -1;
    }

    private void Draw(Graphics g)
    {
        g.FillRectangle(UiTheme.SegmentBackground, 0, 0, Width, Height);
        float lineHeight = TextFit.LineHeight(_font);
        if (_rows.Count == 0)
        {
            g.DrawText(_font, UiTheme.MutedText, UiMetrics.SpaceMedium, 1 + (RowHeight - lineHeight) / 2f, _emptyText);
        }

        for (int index = 0; index < _rows.Count; index++)
        {
            SwatchListRow row = _rows[index];
            float top = 1 + index * RowHeight;
            bool selected = index == _selected;
            if (selected)
                g.FillRectangle(UiTheme.SegmentSelected, 1, top, Width - 2, RowHeight);
            else if (Enabled && index == _hover)
                g.FillRectangle(UiTheme.IconHover, 1, top, Width - 2, RowHeight);

            float swatch = UiMetrics.IconSize - 2 * UiMetrics.SpaceHairline;
            float x = UiMetrics.SpaceMedium;
            float swatchTop = top + (RowHeight - swatch) / 2f;
            g.FillRectangle(UiTheme.MutedText, x - 1, swatchTop - 1, swatch + 2, swatch + 2);
            HatchSwatch.Fill(g, new RectangleF(x, swatchTop, swatch, swatch), Color.FromArgb(row.Argb), row.PatternName);
            x += swatch + UiMetrics.SpaceMedium;

            Color ink = selected ? UiTheme.SegmentSelectedText : Enabled ? UiTheme.PrimaryText : UiTheme.MutedText;
            Color quiet = selected ? UiTheme.SegmentSelectedText : UiTheme.MutedText;
            float valueWidth = _font.MeasureString(row.Value).Width;
            float valueX = Width - UiMetrics.SpaceMedium - valueWidth;
            g.DrawText(_font, quiet, valueX, top + (RowHeight - lineHeight) / 2f, row.Value);

            string name = TextFit.Ellipsize(_font, row.Name, valueX - UiMetrics.SpaceMedium - x);
            g.DrawText(_font, ink, x, top + (RowHeight - lineHeight) / 2f, name);
        }

        g.DrawRectangle(UiTheme.SegmentBorder, 0.5f, 0.5f, Width - 1f, Height - 1f);
        if (HasFocus)
            g.DrawRectangle(UiTheme.FocusRing, 1.5f, 1.5f, Width - 3f, Height - 3f);
    }
}
