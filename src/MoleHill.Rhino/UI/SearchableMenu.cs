using Eto.Drawing;
using Eto.Forms;
using MoleHill.Rhino.Registry;
using Rhino;
using Rhino.UI;

namespace MoleHill.Rhino.UI;

/// <summary>
/// A list that opens under a control, with a search box on top: the Add Modifier / Analysis / Annotation /
/// Object menus, and the list behind every picker field (<see cref="PickerField"/>). A context menu cannot
/// host a text box, so this is a small borderless window under the anchor: type to filter
/// (<see cref="AddMenuSearch"/>), Up/Down to move, Enter or click to choose, Esc or clicking away to close.
/// The highlighted entry's description shows under the list when entries have one. A short list (a few
/// build-ups) drops the search box, since there is nothing to search.
/// </summary>
internal sealed class SearchableMenu : Form
{
    /// <summary>Lists this long or shorter show no search box.</summary>
    private const int SearchThreshold = 8;

    private const int MenuWidth = 240;
    private const int RowHeight = 22;
    private const int MaxVisibleRows = 14;

    private readonly IReadOnlyList<AddMenuEntry> _entries;
    private IReadOnlyList<AddMenuEntry> _visible;
    private readonly TextBox _search;
    private readonly ListBox _list;
    private readonly Label _detail;
    private readonly Func<AddMenuEntry, Image?>? _imageFor;
    private readonly string? _selectedLabel;
    private bool _closing;

    private SearchableMenu(IReadOnlyList<AddMenuEntry> entries, Func<AddMenuEntry, Image?>? imageFor, string? selectedLabel, int width)
    {
        _entries = entries;
        _visible = entries;
        _imageFor = imageFor;
        _selectedLabel = selectedLabel;
        int menuWidth = Math.Max(MenuWidth, width);
        bool searchable = entries.Count > SearchThreshold;
        bool details = entries.Any(entry => !string.IsNullOrEmpty(entry.Detail));

        WindowStyle = WindowStyle.None;
        Resizable = false;
        Maximizable = false;
        Minimizable = false;
        ShowInTaskbar = false;
        Topmost = true;
        var doc = RhinoDoc.ActiveDoc;
        if (doc != null)
            Owner = RhinoEtoApp.MainWindowForDocument(doc);
        this.UseRhinoStyle();
        BackgroundColor = UiTheme.RampPopup;

        _search = new TextBox { PlaceholderText = "Search…", Width = menuWidth - 8, Visible = searchable };
        UiControls.StyleInput(_search);
        _search.TextChanged += (_, _) => ApplyFilter();
        _search.KeyDown += OnSearchKeyDown;

        int rows = Math.Clamp(entries.Count, 1, MaxVisibleRows);
        _list = new ListBox
        {
            Width = menuWidth - 8,
            Height = rows * RowHeight + 4,
            BackgroundColor = UiTheme.RampPopup,
            TextColor = UiTheme.PrimaryText,
        };
        _list.SelectedIndexChanged += (_, _) => UpdateDetail();
        _list.Activated += (_, _) => Choose(_list.SelectedIndex);
        _list.MouseUp += (_, e) =>
        {
            if (e.Buttons == MouseButtons.Primary)
                Choose(_list.SelectedIndex);
        };
        _list.KeyDown += (_, e) =>
        {
            if (e.Key == Keys.Escape)
            {
                e.Handled = true;
                CloseOnce();
            }
        };

        _detail = UiControls.Label(string.Empty, UiLabelRole.Meta, WrapMode.Word);
        _detail.Width = menuWidth - 2 * UiMetrics.SpaceSmall;
        _detail.Height = 30;
        _detail.Visible = details;

        // A borderless dark window over a dark panel has no visible edge, so frame it with a 1 px rule.
        Content = new Panel
        {
            Padding = UiMetrics.SpaceHairline,
            BackgroundColor = UiTheme.RampControl,
            Content = new StackLayout
            {
                Orientation = Orientation.Vertical,
                Padding = UiMetrics.SpaceSmall,
                Spacing = UiMetrics.SpaceSmall,
                BackgroundColor = UiTheme.RampPopup,
                Items = { _search, _list, _detail },
            },
        };

        Shown += (_, _) =>
        {
            StyleList();
            if (searchable)
                _search.Focus();
            else
                _list.Focus();
        };
        LostFocus += (_, _) => Application.Instance.AsyncInvoke(() =>
        {
            if (!HasFocus && !_search.HasFocus && !_list.HasFocus)
                CloseOnce();
        });

        ApplyFilter();
    }

    /// <summary>
    /// Opens the menu just below <paramref name="anchor"/>, at least as wide as it. <paramref name="imageFor"/>
    /// draws an entry's swatch (a picker's colours) instead of its named icon; <paramref name="selectedLabel"/>
    /// starts the highlight on the current choice.
    /// </summary>
    public static void Show(
        Control anchor,
        IReadOnlyList<AddMenuEntry> entries,
        Func<AddMenuEntry, Image?>? imageFor = null,
        string? selectedLabel = null)
    {
        if (entries.Count == 0)
            return;

        var menu = new SearchableMenu(entries, imageFor, selectedLabel, anchor.Width);
        PointF below = anchor.PointToScreen(new PointF(0, anchor.Height));
        PointF above = anchor.PointToScreen(new PointF(0, 0));
        menu.Location = new Point((int)below.X, (int)below.Y);
        menu.Show();

        // The panel docks anywhere, so the button may sit near a screen edge: open above it when the list
        // would run off the bottom, and keep it on screen sideways. The size is only known once shown.
        RectangleF area = Screen.FromPoint(below).WorkingArea;
        Size size = menu.Size;
        float y = below.Y + size.Height > area.Bottom && above.Y - size.Height >= area.Top
            ? above.Y - size.Height
            : below.Y;
        float x = Math.Clamp(below.X, area.Left, Math.Max(area.Left, area.Right - size.Width));
        if ((int)x != menu.Location.X || (int)y != menu.Location.Y)
            menu.Location = new Point((int)x, (int)y);
    }

    /// <summary>
    /// Rhino's styling repaints the list mid-grey when the window loads, over the colours set at
    /// construction, and its native border is a light box. Set the colours again once shown, and drop the
    /// border through the native handler, as <see cref="UiControls"/> does for flat buttons. Found live.
    /// </summary>
    private void StyleList()
    {
        _list.BackgroundColor = UiTheme.RampPopup;
        _list.TextColor = UiTheme.PrimaryText;

        object? native = _list.ControlObject;
        var border = native?.GetType().GetProperty("BorderThickness");
        if (border == null || !border.CanWrite)
            return;
        try
        {
            border.SetValue(native, Activator.CreateInstance(border.PropertyType, 0.0));
        }
        catch (Exception)
        {
            // Another backend without a WPF-style thickness keeps its border.
        }
    }

    private void ApplyFilter()
    {
        _visible = AddMenuSearch.Filter(_entries, _search.Text);
        _list.Items.Clear();
        foreach (AddMenuEntry entry in _visible)
        {
            Image? image = _imageFor?.Invoke(entry) ?? (entry.IconName == null ? null : PanelIcons.Load(entry.IconName));
            _list.Items.Add(new ImageListItem { Text = entry.Label, Image = image });
        }

        int current = string.IsNullOrEmpty(_search.Text) && _selectedLabel != null
            ? _visible.ToList().FindIndex(entry => entry.Label == _selectedLabel)
            : -1;
        _list.SelectedIndex = _visible.Count == 0 ? -1 : Math.Max(0, current);
        UpdateDetail();
    }

    private void UpdateDetail()
    {
        int index = _list.SelectedIndex;
        _detail.Text = _visible.Count == 0
            ? "No match."
            : index >= 0 && index < _visible.Count ? _visible[index].Detail ?? string.Empty : string.Empty;
    }

    private void OnSearchKeyDown(object? sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Keys.Down:
                MoveSelection(+1);
                e.Handled = true;
                break;
            case Keys.Up:
                MoveSelection(-1);
                e.Handled = true;
                break;
            case Keys.Enter:
                Choose(_list.SelectedIndex);
                e.Handled = true;
                break;
            case Keys.Escape:
                CloseOnce();
                e.Handled = true;
                break;
        }
    }

    private void MoveSelection(int delta)
    {
        if (_visible.Count == 0)
            return;
        int index = _list.SelectedIndex < 0 ? 0 : _list.SelectedIndex + delta;
        _list.SelectedIndex = Math.Clamp(index, 0, _visible.Count - 1);
    }

    private void Choose(int index)
    {
        if (index < 0 || index >= _visible.Count)
            return;

        AddMenuEntry entry = _visible[index];
        CloseOnce();
        // After the window has gone, so the card rebuild does not race the popup's own teardown.
        Application.Instance.AsyncInvoke(() =>
        {
            try
            {
                entry.Invoke();
            }
            catch (Exception ex)
            {
                RhinoApp.WriteLine($"MoleHill: could not choose {entry.Label}: {ex.Message}");
            }
        });
    }

    private void CloseOnce()
    {
        if (_closing)
            return;
        _closing = true;
        Close();
    }
}
