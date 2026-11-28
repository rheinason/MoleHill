# Interface

Everything you do to a terrain happens in the **MoleHill panel**, a dockable Rhino panel. The panel
holds the terrain's definition, shows what the last build produced, and drives the build. Rhino itself
only sees ordinary viewport geometry until you [bake](../concepts/preview-and-bake.md).

!!! reference "Reference"
    Command
    :   [`mhPanel`](../commands/mhpanel.md) (open the panel)

    Panel
    :   Rhino's panel list ‣ **MoleHill**

<!-- shot: interface/panel-overview | Whole MoleHill panel docked at its default width, light theme, one terrain with Triangulate + Grade Pad + Remesh cards on the Modifiers tab, Terrain Settings open, Status collapsed; numbered callouts 1-5 for toolbar, Terrain Settings, Status, tab strip, card stack -->

## Layout

The panel is a fixed top area above a scrolling card stack.

1. **[Toolbar](toolbar.md).** Two rows: pick, rename, create, duplicate and delete terrains on the
   first row; rebuild, **Live** update, bake, visibility and lock on the second.
2. **[Terrain Settings](settings.md).** A collapsible card with the terrain's colour, opacity, detail
   size, slope unit, bake tracking and output layer template.
3. **Status.** A collapsible strip, closed by default. Closed, it shows the one line that most needs
   reading (the first error, else the first warning, else the outcome such as "Built in 0.17 s"), or the
   running build's stage and elapsed time. Open, it shows the full build log with **Copy Log** and
   **Copy Case** buttons.
4. **[Tabs](tabs.md).** **Modifiers**, **Objects**, **Zones**, **Analysis** and **Annotation**. Each tab
   is a stack of [cards](cards.md).
5. **The card stack** of the selected tab, with that tab's Add button at the top.

Everything on a card is edited in place. There are no editor dialogs for card settings: a value you
change on a card is a change to the terrain definition, and with **Live** on the terrain rebuilds.

## Working in a narrow dock

The panel is designed to stay usable at a width of about 240 pixels. As it narrows:

- tab labels turn into icons (hover a tab for its name);
- rows that no longer fit on one line wrap instead of scrolling sideways;
- the **Terrain** caption and the **Live** caption on the toolbar drop away, leaving the controls;
- a card's short status word (for example **Preview**) is the first thing on a card header to go.

## Colours and themes

The panel follows Rhino's light or dark theme and redraws when you switch. Each card carries a coloured
strip down its left edge that names its type, so a stack of modifiers reads at a glance.
See [Preferences](preferences.md).

## Where to go next

- [Toolbar](toolbar.md): the terrain-level buttons.
- [Tabs](tabs.md): what each of the five tabs is for.
- [Cards](cards.md): the anatomy shared by every card.
- [Editors](editors.md): the controls inside card rows (sources, layers, slopes, numbers, colour ramps).
- [Terrain Settings](settings.md): per-terrain display and output options.
- [Rhino toolbar](rhino-toolbar.md): the separate MoleHill toolbar of curve and document commands.
- [Concepts](../concepts/index.md): the ideas behind the panel.
