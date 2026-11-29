# Cards

Every tab is a stack of **cards**. A card is one step in the terrain's definition: one modifier, one
object definition, one zone, one analysis or one annotation. All five kinds share the same anatomy, so
once you can read one you can read them all.

!!! reference "Reference"
    Panel
    :   Any tab ‣ a card

Callouts 1-9 and 10-12 are on two cards because a Grade Pad card has no status word, section heading or result row; the Slope analysis card on the right carries those three.

![A Grade Pad card and a Slope analysis card with numbered callouts on the accent strip, grip, arrow, enable box, icon, name, duplicate, delete, summary line, status word, section heading and result row.](../images/interface/card-anatomy.webp){ .screenshot }

## Header

The header is two lines and is the same height at every panel width.

**Accent strip**
:   The coloured bar down the card's left edge. Its colour names the card's type (all Grade Pad cards
    share one colour). Terrain Settings and Status have no strip because they are not cards you can add,
    move or remove.

**Grip**
:   The dotted handle at the left of the first line. Drag it to reorder the card within its tab; a
    highlighted gap shows where it will land. The grip is greyed out when the card cannot move: the
    pinned base [Triangulate](../modifiers/triangulate.md) card, and every card on the **Objects** tab.

**Disclosure arrow**
:   Collapses or expands the card. You can also click anywhere on the header, or press ++enter++ or
    ++space++ while the arrow has focus. ++ctrl++-click collapses or expands *every* card in the stack.
    Collapsed or expanded state is remembered while the panel is open but is not saved with the document.

**Enable checkbox**
:   Switches the card off without deleting it (tooltip: *Enable or disable this modifier without
    deleting it*; analyses, annotations and zones word it the same way). A disabled card keeps all its
    settings and simply contributes nothing.

**Type icon and name**
:   The icon shows the card type. The name is a text box when the card is expanded (press ++enter++ or
    click away to rename) and a bold label when collapsed. The name is yours; it is the card's *type*
    that sets what it does.

**Status word**
:   A short state label beside the buttons. It is the first thing dropped when the header is narrow.

    | Tab | Words |
    |-----|-------|
    | Modifiers | **Pinned** (the base Triangulate card only) |
    | Zones | **Enabled**, **Disabled** |
    | Analysis | **Preview** (the analysis colouring the terrain), **Enabled**, **Output**, **Summary**, **Disabled** |
    | Annotation | **Output**, **Disabled** |

**Duplicate and Delete**
:   Stacked-squares and bin icons on the right of the first line. Duplicate copies the card with its
    settings directly into the stack; Delete removes it. Zone cards have Delete only.

**Second line: type and summary**
:   "*Type* · *summary*", in both states. The summary is a short read-out of the card's key settings,
    for example the number of boundaries and the slopes in your chosen [slope unit](../concepts/units-and-slopes.md).
    Hover it for a description of the card. When the last build raised issues for this card, a count such
    as "2 warnings" is appended.

## Body

The body is a stack of **rows**, grouped into **sections**.

**Sections**
:   A bold heading with an arrow and a rule, such as **Boundaries** or **Settings**. Click to fold the
    section. Which sections are open is remembered *per card type* in your user settings, so a Grade Pad
    you add tomorrow opens with the same sections open or closed.

**Rows**
:   A label on the left and a control on the right: a number, a slope, a choice, a checkbox, a colour, a
    file, or a source picker. See [Editors](editors.md). Every number shows its unit inside the field.
    Hover a label for what it does. A field you edit is applied after a short pause or as soon as you
    press ++enter++ or leave it, so you can type a whole value without the terrain rebuilding per keystroke.

**Warning bars**
:   A yellow bar starting with a warning sign sits at the top of the body when the card has advice, for
    example that a Smooth or Sculpt card would work better after a Remesh, or what a stage measured during
    the last build.

**Show Issues**
:   When the build raised diagnostics for a card, a **Show Issues** checkbox appears with their counts
    (errors, warnings, info). Ticking it draws the offending geometry in the viewport. It only redraws; it
    does not rebuild or change the definition.

**Results**
:   A **Results** section at the bottom holds read-only figures from the last completed build: counts,
    areas, volumes, slopes. Rows with long text are selectable so you can copy them. Until the first
    build, a card may say *Rebuild required* or *Build to update quantities*. See each card's own page for
    what its result rows mean.

## Cards that do nothing yet

Some cards cannot change the terrain until you give them something to work on. A **Grade Pad** with no
boundaries, a **Retaining Wall** with no wall curves, a **Project To** with no target and so on are
skipped by the build, so the terrain passes through them unchanged and the cards below are not rebuilt.
The card says why with an information note: **Not applied** and the reason, for example *Not applied — no
boundaries selected.* Assign the missing input and the note goes away.

The stack is never blocked by an empty card, and inserting or reordering cards re-runs only what the
change actually affects.

## Per-card bake

The terrain as a whole is baked from the [toolbar](toolbar.md). The **Scatter** card also has its own
**Bake this scatter** button (tooltip: *Bake the full result for this card. Replace Previous Bakes
replaces only this card's tracked instances.*), which bakes only that card's instances.

**Plant** and **Orient** cards keep objects *placed*: they have **Release Selected** and **Release All**
to leave objects where they are and stop the card controlling them. Baking keeps placed objects live.
See [Preview and bake](../concepts/preview-and-bake.md).

## The Add menu and its search

The **Add Modifier**, **Add Object**, **Add Analysis** and **Add Annotation** buttons open a small
window under the button instead of a plain menu:

1. A **Search…** box has focus as soon as the window opens. Type to filter; each word you type must
   match. A word can match the start of any word in the name (**wall** finds **Retaining Wall**), the
   initials of a name (**gp** finds **Grade Pad** and **Grade Path**), part of a name, or a word in the
   short description.
2. ++up++ and ++down++ move the highlight; ++enter++ or a click adds the card; ++esc++ or a click away
   closes the window.
3. The highlighted entry's description appears under the list, for example *Level pad, batter to
   daylight*. *No match.* means nothing fits.

With an empty search box the entries appear in menu order. **Add Zone** is the exception: it opens a
three-item menu (see [Tabs](tabs.md)).

## Undo

Every card edit (adding, deleting, reordering, changing a value) is one Rhino undo step, and Undo
restores the terrain definition with it.

## See also

- [Editors](editors.md)
- [Build stack](../concepts/build-stack.md)
- [Glossary](../concepts/glossary.md)
