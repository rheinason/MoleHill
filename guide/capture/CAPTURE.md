# Capture toolkit

How a capture agent turns the `<!-- shot: ... -->` markers into images. Proven live on 2026-11-28 in a
disposable `rhino-mcp` slot. Read `guide/README.md` → Screenshots first, and
`docs/rhino-live-testing.md` §1–§5 for slot handling.

## Ground rules

- **One slot per agent**, spawned by `get_context` with no slot (auto-spawn) or `spawn_slot`; close it
  with `close_slot` when done. Never touch a Rhino you did not spawn.
- **Never change shared Rhino settings** (theme, toolbar layout, plug-in registry). Shots use the
  user's current Rhino theme. A closing slot saves appearance settings.
- **Change panel state through the panel's own objects or the document** (C# via `run_csharp`, commands
  via `run_command`), never simulated keystrokes or guessed mouse coordinates.
- Every file you write goes under `guide/docs/images/<section>/<slug>.webp`. Keep the raw PNGs in your
  scratch folder.
- Look at every image you produce (Read the PNG) before converting it. A blank, white or black image is a
  failed capture, not a result.

## 1. Viewport images — Rhino's own capture

`CopyFromScreen` sees OpenGL viewports as black. Use `ViewCapture`:

```csharp
var doc = __rhino_doc__;
var view = doc.Views.Find("Perspective", false);          // or "Top"
doc.Views.ActiveView = view;
view.ActiveViewport.DisplayMode = Rhino.Display.DisplayModeDescription.FindByName("Shaded");
view.MainViewport.ZoomBoundingBox(bbox);                  // frame what the shot needs
doc.Views.Redraw(); Rhino.RhinoApp.Wait();
var cap = new Rhino.Display.ViewCapture { Width = 1200, Height = 800, ScaleScreenItems = false,
    DrawAxes = false, DrawGrid = false, TransparentBackground = false };
using var bmp = cap.CaptureToBitmap(view);
bmp.Save(@"<scratch>\<slug>-view.png");
```

**House style for 3D shots** (chosen 2026-11-28 from a side-by-side of every display mode; Shaded on
white was too low-contrast for gentle terrain): **Rendered** mode on a document gradient background, the
terrain's mesh wires on, and a raised camera so the slope reads.

```csharp
var rs = doc.RenderSettings;
rs.BackgroundStyle = Rhino.Display.BackgroundStyle.Gradient;
rs.BackgroundColorTop = System.Drawing.Color.FromArgb(150, 160, 172);
rs.BackgroundColorBottom = System.Drawing.Color.FromArgb(225, 228, 232);
doc.RenderSettings = rs;
view.ActiveViewport.DisplayMode = Rhino.Display.DisplayModeDescription.FindByName("Rendered");
// wires: TerrainController.Instance.GetSelectedTerrain(doc).ShowMeshWires = true; then RefreshTerrainDisplay(doc, id)
```

Exceptions: analysis colouring shots keep wires off; plan (Top) shots of drawings (contours, labels,
tables) use Shaded on white so they read like a drawing.

Deselect everything first (`doc.Objects.UnselectAll()`) unless the shot is about a selection.
Terrain preview is conduit-drawn, which `ViewCapture` includes; `get_viewport_image` does not.

## 2. Panel images — a hosted panel captured with PrintWindow

The docked panel is 240 px wide and clips cards. Host a fresh `MoleHillPanel` in its own window at a fixed
size instead; `PrintWindow` captures it even when other windows overlap it, so agents can run in parallel.

Run once per slot, before the first panel capture (WPF otherwise paints captures white):

```csharp
var ro = Type.GetType("System.Windows.Media.RenderOptions, PresentationCore");
var rm = Type.GetType("System.Windows.Interop.RenderMode, PresentationCore");
ro.GetProperty("ProcessRenderMode").SetValue(null, Enum.Parse(rm, "SoftwareOnly"));
```

Open the capture window (keep it open across shots; the panel follows the document's selected terrain):

```csharp
var asm = AppDomain.CurrentDomain.GetAssemblies().First(a => a.GetType("MoleHill.Rhino.UI.MoleHillPanel") != null);
var panelType = asm.GetType("MoleHill.Rhino.UI.MoleHillPanel");
var panel = (Eto.Forms.Control)Activator.CreateInstance(panelType, true);
var form = new Eto.Forms.Form { Title = "MoleHill capture", ClientSize = new Eto.Drawing.Size(360, 1000),
    Content = panel, Resizable = true };
Rhino.UI.EtoExtensions.UseRhinoStyle(form);     // without it icons render blank
form.Owner = Rhino.UI.RhinoEtoApp.MainWindow;
form.Location = new Eto.Drawing.Point(40, 20);
form.Show();
```

Capture the window's **client area** (no title bar):

```csharp
using System.Drawing; using System.Runtime.InteropServices;
var form = Eto.Forms.Application.Instance.Windows.First(w => w.Title == "MoleHill capture");
form.ClientSize = new Eto.Drawing.Size(360, 1000);   // height to fit the shot
Rhino.RhinoApp.Wait();
var h = form.NativeHandle;
Win.GetWindowRect(h, out var wr); Win.GetClientRect(h, out var cr);
var origin = new Win.Pt { X = 0, Y = 0 }; Win.ClientToScreen(h, ref origin);
int w = wr.Right - wr.Left, ht = wr.Bottom - wr.Top;
using var full = new Bitmap(w, ht);
using (var g = Graphics.FromImage(full)) { var hdc = g.GetHdc(); Win.PrintWindow(h, hdc, 2); g.ReleaseHdc(hdc); }
var crop = new Rectangle(origin.X - wr.Left, origin.Y - wr.Top, cr.Right, cr.Bottom);
using var client = full.Clone(crop, full.PixelFormat);
client.Save(@"<scratch>\<slug>-panel.png");

public static class Win {
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out Rc r);
    [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out Rc r);
    [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref Pt p);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint f);
    public struct Rc { public int Left, Top, Right, Bottom; }
    public struct Pt { public int X, Y; }
}
```

To show one card: collapse the others and expand it through the panel's own card objects (find the
`CardStack` fields on the panel by reflection; `docs/rhino-live-testing.md` → "Panel design checks").
To crop to a card or section, read that control's bounds relative to the panel
(`control.PointToScreen` minus the panel's `PointToScreen`) and crop the client image to it. Prefer a
crop that shows the card header plus its body over the whole panel.

Dialogs and modeless forms (`mhInspectCurve`, Route Relax, Scan to Terrain, the Add menu window) are
separate top-level windows: find them by title with `EnumWindows` filtered to the slot PID, then
`PrintWindow` them the same way. A modal dialog blocks later `run_csharp` calls, so arm the capture with
a UI timer before opening it (`docs/rhino-live-testing.md` §4).

## 3. "both" shots

Save the panel and viewport images separately (`<slug>-panel.png`, `<slug>-view.png`) and compose them
side by side, panel on the left, scaled to the same height, 16 px gap:

```bash
python guide/capture/compose.py <scratch>/<slug>-panel.png <scratch>/<slug>-view.png guide/docs/images/<section>/<slug>.webp
```

A single image: `python guide/capture/compose.py <scratch>/<slug>.png guide/docs/images/<section>/<slug>.webp`.

## Field notes (from the first capture run)

- **Never use `CopyFromScreen`.** It copies whatever is on the physical screen, and one run captured the
  owner's terminal with private text in it. Capture only through `ViewCapture` (viewports) or
  `PrintWindow` on a window handle owned by the slot PID (panels, forms, popups, the Grasshopper editor).
  A WPF drop-down can be opened for a shot with `ControlObject.IsDropDownOpen = true`.
- **A panel capture right after a state change is stale.** Change state in one `run_csharp` call, then in
  a separate call resize the capture form by ±1 px and capture.
- Park the capture form at x ≤ 2600; past the screen edge it renders black.
- `doc.Layers.Add("A::B")` makes one layer literally named `A::B`; create the child with `ParentLayerId`.
- `run_csharp` scripts print with `Console.WriteLine` (a `return` does not compile). MoleHill's internal
  types are not visible at compile time: use reflection, and build the `Action<TerrainDefinition>` that
  `MutateTerrain` takes with a `System.Linq.Expressions` lambda.
- Card sections and tab clicks: invoke the protected `OnMouseDown` with a primary-button `MouseEventArgs`
  on the `SectionHeader` (or the tab control) - with `SectionExpansionPreference.Writer` nulled around it.
- Grasshopper: place the graph with `g1_apply_graph` (`Src` = `""` for params and sliders; keys only within
  one call), set persistent data on Point/Curve params through `Grasshopper.Instances`, fit the canvas with
  `Viewport.Zoom` and `MidPoint`, then `PrintWindow` the `DocumentEditor` handle.

- `SetCameraLocations(target, camera)` takes the **target first**; swapping them flips the view.
- `ZoomBoundingBox` frames loosely; give wide drawings (report tables, cross-section grids) a larger box and
  capture at 2000-3000 px wide so their text stays legible. Capture 3D viewports at least 1600 px wide
  so the on-screen legend is readable after scaling.
- `doc.Objects` enumeration skips hidden objects: use `GetObjectList` with `HiddenObjects = true`.
- Editing source geometry from a script does not schedule a rebuild; call the controller's
  `ForceResetTerrainBuild` then `BuildTerrainSynchronously`.
- The panel is easiest to drive through its own private methods (`AddAnalysis`, `AddAnnotation`,
  `MutateAndRefreshAnalysis`, `MutateAndRefreshAnnotation`, `RefreshUi`) and the card stacks'
  `ToggleCollapsed`. Section open/closed state goes through `SectionExpansionPreference.SetExpanded`,
  which **persists to the user's settings**: disable its writer first.
- A waterflow source exactly on a mesh vertex or edge traces nothing; offset it slightly.

## 4. Replace the marker

```markdown
![<what the image shows, one sentence>](../images/<section>/<slug>.webp){ .screenshot }
```

Then tick the shot in `guide/capture/<section>.md` (append ` ✅` to its row) or write why it could not
be captured.
