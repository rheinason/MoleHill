using Eto.Drawing;
using Eto.Forms;

namespace MoleHill.Rhino.UI;

/// <summary>
/// A library field, the way Blender picks a material: the chosen item's swatch and name in one flat field
/// with a chevron, which opens a searchable list (<see cref="SearchableMenu"/>) of the alternatives. It
/// replaces a drop-down where the choice is a thing in the document (a material, a build-up, a layer), so
/// the card shows what is used, with its colour, rather than a combo box. A default choice ("None", "Layer
/// material") is drawn muted, so an unset field reads as unset.
///
/// Drawn, like <see cref="SegmentedControl"/>: hover and focus feedback, Enter/Space/Down open the list.
/// The buttons beside it (New, Copy, x) belong to the row, not the field.
/// </summary>
internal sealed class PickerField : Drawable
{
    private readonly Font _font = SystemFonts.Default();
    private readonly string _text;
    private readonly bool _muted;
    private readonly Image? _swatch;
    private bool _hover;

    public PickerField(string text, bool muted, Image? swatch)
    {
        _text = text;
        _muted = muted;
        _swatch = swatch;
        Height = UiMetrics.ControlHeight;
        CanFocus = true;
        Cursor = Cursors.Pointer;
        Paint += (_, e) => Draw(e.Graphics);

        MouseEnter += (_, _) => SetHover(true);
        MouseLeave += (_, _) => SetHover(false);
        MouseDown += (_, e) =>
        {
            e.Handled = true;
            if (!Enabled || e.Buttons != MouseButtons.Primary)
                return;

            Focus();
            Browse?.Invoke(this, EventArgs.Empty);
        };
        KeyDown += (_, e) =>
        {
            if (!Enabled || e.Key is not (Keys.Enter or Keys.Space or Keys.Down))
                return;

            e.Handled = true;
            Browse?.Invoke(this, EventArgs.Empty);
        };
        GotFocus += (_, _) => Invalidate();
        LostFocus += (_, _) => Invalidate();
        EnabledChanged += (_, _) => Invalidate();
    }

    /// <summary>The text the field shows: the chosen item's name.</summary>
    public string Text => _text;

    /// <summary>Raised when the user asks for the list (a click, Enter, Space or Down).</summary>
    public event EventHandler? Browse;

    private void SetHover(bool hover)
    {
        if (_hover == hover)
            return;

        _hover = hover;
        Invalidate();
    }

    private void Draw(Graphics g)
    {
        var box = new RectangleF(0, 0, Width, Height);
        g.FillRectangle(Enabled && _hover ? UiTheme.IconHover : UiTheme.SegmentBackground, box);

        float x = UiMetrics.SpaceSmall;
        if (_swatch != null)
        {
            float size = Math.Min(UiMetrics.IconSize, Height - 2 * UiMetrics.SpaceSmall);
            g.DrawImage(_swatch, x, (Height - size) / 2f, size, size);
            x += size + UiMetrics.SpaceSmall;
        }

        Image chevron = PanelButtonIcons.Get(PanelButtonIcon.ChevronDown, muted: true);
        float chevronSize = Math.Min(UiMetrics.IconSize, Height - 2 * UiMetrics.SpaceSmall);
        float chevronX = Width - UiMetrics.SpaceSmall - chevronSize;
        g.DrawImage(chevron, chevronX, (Height - chevronSize) / 2f, chevronSize, chevronSize);

        float lineHeight = TextFit.LineHeight(_font);
        string text = TextFit.Ellipsize(_font, _text, chevronX - UiMetrics.SpaceSmall - x);
        Color ink = !Enabled || _muted ? UiTheme.MutedText : UiTheme.PrimaryText;
        g.DrawText(_font, ink, x, (Height - lineHeight) / 2f, text);

        g.DrawRectangle(UiTheme.SegmentBorder, 0.5f, 0.5f, Width - 1f, Height - 1f);
        if (HasFocus)
            g.DrawRectangle(UiTheme.FocusRing, 1.5f, 1.5f, Width - 3f, Height - 3f);
    }
}
