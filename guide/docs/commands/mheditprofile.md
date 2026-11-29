# mhEditProfile

Draws a long section of a curve, a side-on elevation profile you edit with ordinary Rhino tools, then writes the edited profile back to the curve.

!!! reference "Reference"
    Command
    :   `mhEditProfile`

    Rhino toolbar button
    :   **Edit Profile** (Geometry tab)

    Related panel
    :   Curves assigned to [Grade Path](../modifiers/grade-path.md)

![A plan curve and its long section drawn with a grid, the section selected with control points showing, and the Inspect Curve window in profile mode with Accept changes, Cancel and Keep smooth.](../images/commands/edit-profile-section.webp){ .screenshot }

## Usage

1. At **Select a curve to edit its profile**, pick a plan curve.
2. At **Where to draw the section (station 0 at its lowest grid line). Press Enter to draw it below the curve**, click where the section should be drawn, or press ++enter++ to place it below the curve. Change **Exaggeration** first if you want.
3. MoleHill draws the long section as a curve with a grid, zooms to it and opens the [Inspect Curve](mhinspectcurve.md) window in profile mode. The command line says `Long section drawn. Edit it with any Rhino tool (grips, Trim, Join, mhSlopeCurve ...), then Accept changes in Inspect Curve, or run mhEditProfile again.`
4. Edit the section with any Rhino tool: grips, the gumball, **Trim**, **Split**, **Join**, **Rebuild**, or MoleHill's slope commands. The slope commands work in true grades on the section.
5. Choose **Accept changes** in the Inspect Curve window to write the section back to the plan curve, or **Cancel** to throw the section away.

If you run `mhEditProfile` while a section is open, the prompt reads **A long section is open. Inspect it, accept it, or cancel it** with the options `Inspect`, `Accept` and `Cancel`; ++enter++ reopens the Inspect Curve window.

## Options

Exaggeration
:   Vertical exaggeration of the section, so small height changes can be seen and picked. 0.1 to 1000. Default 5, then the last value you used. In the section the height is shown larger by this factor; grades you read and type are still true grades.

Keep smooth
:   A checkbox in the Inspect Curve window, shown for smooth curves. On, a smooth curve stays smooth and its edit points move to the section. Off, the curve becomes an exact polyline through the section.

## Results

Accept re-elevates the plan curve from the section in one Undo step. The plan shape does not change, only heights. The command line reports `Profile accepted: N stretch(es) of the curve re-elevated; the rest keeps its own points.` If the curve stayed smooth, it also says how far it strays from the section between edit points.

Cancel removes the section and leaves the curve as it was.

## Tips and limitations

- The section is drawn above the curve and the terrain so that neither hides it in a plan view.
- Accept needs the plan curve to be unchanged since the section was drawn, and the section not to double back. Otherwise the window explains what to fix; cancel and run the command again after editing the plan curve.
- The command line also names the Grade Path or other card that uses the curve, so you know what an accepted change will move.
- The section edits are ordinary Rhino edits with Rhino's own Undo.

## See also

- [mhInspectCurve](mhinspectcurve.md)
- [mhSlopeCurve](mhslopecurve.md)
- [mhSlopeCurveSection](mhslopecurvesection.md)
- [mhReplaceCurveSection](mhreplacecurvesection.md)
- [Grade Path](../modifiers/grade-path.md)
