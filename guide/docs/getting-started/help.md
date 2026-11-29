# Getting Help

## Look it up first

- The [interface tour](../interface/index.md) explains every part of the panel.
- [Troubleshooting](../troubleshooting/index.md) covers the situations people meet most.
- Hover over any label, button or row in the panel. Almost every control has a tooltip that says what it
  does, its unit and its default.
- The **Status** card in the panel shows the build log, including warnings that name the card that
  caused them. A card that cannot do anything yet says why on the card itself, for example *Not applied
  — no boundaries selected.*

## Which version am I running?

Run `_PackageManager` in Rhino: the installed list shows the MoleHill version, such as `1.7.1-beta`.
Include this version in any report, together with your Rhino version
(**Help ‣ About Rhinoceros**, for example `8.35.26251.13001`).
<!-- verify: where Rhino 8's Package Manager shows the installed version of a package -->

The changelog for every version is at
[github.com/rheinason/MoleHill/blob/main/CHANGELOG.md](https://github.com/rheinason/MoleHill/blob/main/CHANGELOG.md).

## Report a bug

Bug reports with a way to reproduce them are the most useful thing you can send.

1. Open an issue at [github.com/rheinason/MoleHill/issues](https://github.com/rheinason/MoleHill/issues)
   and choose the **Bug report** template.
2. Say what you did, what you expected and what happened instead.
3. Give the steps to reproduce, from an empty document if you can.
4. Give the MoleHill and Rhino versions, and whether the problem is in the Rhino panel or commands, in
   the Grasshopper components, or both.
5. Attach a repro case if you can share one. In the panel's **Status** card, **Copy Case** exports the
   terrain and its inputs as a bundle. Remove any project data you cannot share before attaching it.
6. If a build failed or misbehaved, click **Copy Log** in the **Status** card and paste the build log
   into the issue.

![The expanded Status card showing grading diagnostics, the start of the build log and the Copy Log and Copy Case buttons.](../images/getting-started/status-card.webp){ .screenshot }

A small example that shows the problem is worth more than a description. A terrain of a dozen points
that reproduces a fault is easier to fix than a survey of a hundred thousand.

## Ask for a feature

Use the **Feature request** template at the same address. Describe the job you are trying to do, not just
the control you wish existed.

## Security

Do not report security problems in public issues. See the repository's `SECURITY.md`.

## Licence

MoleHill is free to use, professional work included. Its triangulator derives from Shewchuk's Triangle,
so MoleHill may not be sold or bundled in a commercial product. The repository's `LICENSE` file has the
details.
