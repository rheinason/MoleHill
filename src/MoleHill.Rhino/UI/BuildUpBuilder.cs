using Eto.Drawing;
using Eto.Forms;
using MoleHill.Rhino.Model;
using Rhino;
using Rhino.UI;

namespace MoleHill.Rhino.UI;

/// <summary>
/// The layer builder: a small window under the control that asked for a new build-up, holding its name and
/// layers as a draft. Nothing reaches the document until Create, which is then one undo step; Cancel or Esc
/// drops the draft. It is only for making a build-up. An existing one is edited on its card in the Zones tab's
/// Build-ups section, so there is one place to look for that.
///
/// <para>It closes with the document it was opened for. It does not close when it loses focus, unlike the
/// panel's list menus: its own pattern and material lists take the focus, and a click in the viewport must
/// not throw a half-made build-up away.</para>
/// </summary>
internal sealed class BuildUpBuilder : Form
{
    private const int BuilderWidth = 300;

    private readonly BuildUpDefinition _draft;
    private readonly Func<BuildUpDefinition, Action<Action<BuildUpDefinition>>, Control> _createEditor;
    private readonly Panel _editor = new();
    private readonly TextBox _name;
    private readonly Button _create;
    private bool _refreshing;

    /// <param name="draft">The build-up to start from; the builder owns it.</param>
    /// <param name="createEditor">Builds the layer editor for the draft; its second argument applies an edit.</param>
    /// <param name="create">Called once with the finished build-up.</param>
    public BuildUpBuilder(
        RhinoDoc doc,
        string createHelp,
        BuildUpDefinition draft,
        Func<BuildUpDefinition, Action<Action<BuildUpDefinition>>, Control> createEditor,
        Action<BuildUpDefinition> create)
    {
        _draft = draft;
        _createEditor = createEditor;
        Title = "New Build-up";
        ShowInTaskbar = false;
        Resizable = false;
        Minimizable = false;
        Maximizable = false;
        Owner = RhinoEtoApp.MainWindowForDocument(doc);
        this.UseRhinoStyle();

        _name = new TextBox { Text = draft.Name };
        UiControls.StyleInput(_name);
        _name.ToolTip = "The build-up's name, as zones list it.";

        _create = UiDialogs.Button("Create", (_, _) =>
        {
            // Focus leaves the field being typed in first, which commits it to the draft.
            _create!.Focus();
            _draft.Name = string.IsNullOrWhiteSpace(_name.Text) ? "Build-up" : _name.Text.Trim();
            Close();
            create(_draft);
        }, createHelp);
        Button cancel = UiDialogs.Button("Cancel", (_, _) => Close(), "Close without making a build-up.");

        KeyDown += (_, e) =>
        {
            if (e.Key != Keys.Escape)
                return;

            e.Handled = true;
            Close();
        };

        Content = new StackLayout
        {
            Orientation = Orientation.Vertical,
            Width = BuilderWidth,
            Padding = UiMetrics.DialogPadding,
            Spacing = UiMetrics.DialogSpacing,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Items =
            {
                _name,
                _editor,
                new StackLayout
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = UiMetrics.SpaceMedium,
                    Items = { new StackLayoutItem(null, expand: true), _create, cancel }
                }
            }
        };
        RefreshEditor();

        // The draft is for this document. Left open past it, Create would write to a closed document.
        uint docSerial = doc.RuntimeSerialNumber;
        void OnCloseDocument(object? sender, DocumentEventArgs e)
        {
            if (e.DocumentSerialNumber == docSerial)
                Close();
        }
        RhinoDoc.CloseDocument += OnCloseDocument;
        Closed += (_, _) => RhinoDoc.CloseDocument -= OnCloseDocument;

        Shown += (_, _) =>
        {
            _name.Focus();
            _name.SelectAll();
        };
    }

    /// <summary>Opens the builder under <paramref name="anchor"/>, moved to stay on the screen.</summary>
    public void ShowUnder(Control anchor)
    {
        PointF below = anchor.PointToScreen(new PointF(0, anchor.Height));
        Location = new Point((int)below.X, (int)below.Y);
        Show();
        FitContent();
    }

    private void Edit(Action<BuildUpDefinition> apply)
    {
        apply(_draft);
        // After the event that made the edit: replacing the control that raised it would lose the click.
        if (_refreshing)
            return;

        _refreshing = true;
        Application.Instance.AsyncInvoke(() =>
        {
            if (!IsDisposed)
                RefreshEditor();
            _refreshing = false;
        });
    }

    /// <summary>Rebuilds the editor from the draft and puts the focus back in the field it was in, so Tab
    /// still walks through a layer's fields while each one commits.</summary>
    private void RefreshEditor()
    {
        int focused = Inputs().FindIndex(input => input.HasFocus);
        Control editor = _createEditor(_draft, Edit);
        UiControls.StyleInputs(editor);
        _editor.Content = editor;
        List<TextBox> inputs = Inputs();
        if (focused >= 0 && focused < inputs.Count)
        {
            inputs[focused].Focus();
            inputs[focused].SelectAll();
        }

        if (Visible)
            Application.Instance.AsyncInvoke(FitContent);
    }

    private List<TextBox> Inputs() => _editor.Children.OfType<TextBox>().ToList();

    /// <summary>
    /// Sizes the window to its content, since every added layer makes the list a row taller, and keeps it on
    /// the screen. The window does not follow its content by itself, even with AutoSize: the buttons were
    /// clipped after an added layer. Found live.
    /// </summary>
    private void FitContent()
    {
        if (IsDisposed)
            return;

        SizeF wanted = Content.GetPreferredSize(new SizeF(BuilderWidth, float.PositiveInfinity));
        ClientSize = new Size(BuilderWidth, (int)Math.Ceiling(wanted.Height));

        RectangleF area = (Screen.FromPoint(Location) ?? Screen.PrimaryScreen).WorkingArea;
        int x = (int)Math.Clamp(Location.X, area.Left, Math.Max(area.Left, area.Right - Size.Width));
        int y = (int)Math.Clamp(Location.Y, area.Top, Math.Max(area.Top, area.Bottom - Size.Height));
        if (x != Location.X || y != Location.Y)
            Location = new Point(x, y);
    }
}
