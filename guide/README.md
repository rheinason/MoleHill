# MoleHill Manual — authoring guide

This folder is the **user** manual, published at <https://rheinason.github.io/MoleHill/>.
`docs/` at the repo root is developer documentation; never mix the two.

```
guide/
  mkdocs.yml          site config (MkDocs Material, awesome-nav, glightbox)
  requirements.txt    pinned Python toolchain
  docs/               page sources — everything here is published
    <section>/.nav.yml  page order for that section
    images/<section>/   screenshots, WebP
  capture/            screenshot shot lists, one file per section (not published)
```

The structure follows Blender's manual: **Getting Started** (install, Quick Start), **Interface**
(the panel and the card model), **Concepts**, then one reference page per tool, grouped by the panel
tab it lives on, then **Commands**, **Grasshopper** and **Troubleshooting**.

## Build locally

```bash
py -3.13 -m venv .venv-guide && .venv-guide/Scripts/pip install -r guide/requirements.txt
.venv-guide/Scripts/mkdocs serve -f guide/mkdocs.yml      # live preview at http://127.0.0.1:8000
.venv-guide/Scripts/mkdocs build -f guide/mkdocs.yml      # strict: a broken link fails the build
```

Publishing is automatic (`.github/workflows/guide.yml`): a `v*` tag publishes that version with
`mike` — a `-beta` tag under the `beta` alias, a stable tag under `latest` — and a push to `main`
publishes `dev`.

## Page template (tool pages)

Every card and command page uses this shape. Keep the headings; drop a section only if it is empty.

```markdown
# Grade Pad

One sentence: what it does to the terrain, in the user's words.

!!! reference "Reference"
    Panel
    :   Modifiers ‣ Add ‣ Grade Pad
    Command
    :   `mhBalancePad` (balance the pad's cut and fill)
    Grasshopper
    :   Grade Pad

<!-- shot: modifiers/grade-pad-card | Grade Pad card expanded, one pad curve assigned, default values -->

## Usage

Numbered steps for the common case. Then short paragraphs for variations.

## Properties

### <Section name exactly as on the card>

Label
:   What it does. Unit, default, and range where they matter. What changes when you raise it.

## Results

The result rows the card shows after a build, and what they mean.

## Tips and limitations

## See also
```

## Conventions

- **Labels are verbatim.** Every card label, menu item, option and prompt is quoted exactly as the
  code declares it (descriptor `ParameterDescriptor` rows, `TypeLabel`/`DisplayName`/`MenuLabel`,
  command option names). Write UI labels in **bold**, commands and option names in `code`.
- **Use the project vocabulary** (`CLAUDE.md` → "One vocabulary across the modifier cards"):
  breakline, boundary, border, crease, incoming mesh, Protect. Never "constraint", "feature",
  "pinned", "fixity", "TIN boundary" or "upstream mesh".
- **Slopes** are written in the user's chosen unit and the guide says so; examples show `%` and
  `1:3` (vertical:horizontal).
- **Describe behaviour that exists.** Every claim must be traceable to code or verified live. If the
  code is unclear, write `<!-- verify: … -->` rather than guessing.
- **No developer internals** — no class names, cache keys or tiers. Explain effects, not mechanisms.
- **Menus** use ‣ between levels: `Modifiers ‣ Add ‣ Grade Pad`. Keys use `++ctrl+z++`.
- **Links** are relative (`../modifiers/grade-pad.md`); the build is strict, so a dead link fails.
- Second person, present tense, short sentences. American spelling is not required — match the UI.

## Screenshots

Authors do **not** embed images that do not exist yet. Instead they leave a marker where the image
belongs and add the same entry to `capture/<section>.md`:

```markdown
<!-- shot: <section>/<slug> | <what must be visible: card state, scene, crop> -->
```

The capture pass (live Rhino via `rhino-mcp`, see `docs/rhino-live-testing.md`) builds the scene,
captures, saves `docs/images/<section>/<slug>.webp`, and replaces the marker with

```markdown
![<alt text>](../images/<section>/<slug>.webp){ .screenshot }
```

Capture rules: a disposable slot, the default light theme, panel docked at its default width, crop
to the panel or viewport from `GetWindowRect` on the slot PID (never guessed coordinates), WebP at
quality 85, no personal file paths or document names in frame. Scenes come from `examples/` or a
script committed beside the shot list so a capture can be repeated after a UI change.
