# Units and slopes

## Model units

MoleHill works in your document's **model units** and needs real ones (File ‣ Properties ‣ Units). With
units set to None, terrain creation and builds are blocked and the command line says
*MoleHill requires model units.* Every length on every card is in model units, and areas and volumes are
shown in the matching units. You can still type a length in any unit, such as `100mm` in a metre document: see
[Number fields](../interface/editors.md#number-fields).

If you change the document's units with scaling, MoleHill scales its stored lengths with the geometry and
rebuilds. Slopes, angles, percentages and counts do not change.

## Slopes are shown in your unit

A slope can be written many ways. MoleHill lets you work in the one you use:

| Unit | Example for the same slope |
|------|----------------------------|
| Percent | `33.3%` |
| Promille | `333.3‰` |
| Ratio (vertical:horizontal) | `1:3` |
| Degrees | `18.4°` |

Choose the display unit once under **Slope Units** in [Terrain Settings](../interface/settings.md). Every
slope field on every card, and every slope option at the command line, then reads in it.

## Typing any unit

A slope field always accepts any unit, whatever it displays:

- `25%`, `25 percent`
- `150prom` (or `150‰`)
- `14deg` (or `14°`)
- `1:3`, `1v:3h`, `3h:1v`
- a bare number, read in the displayed unit

`1:3` means **one vertical to three horizontal**: the flatter slope, 33.3 %. If you meant the steep one,
type `3:1` (or `3v:1h`). After you commit, the field shows the value in the display unit, so you can
confirm what was understood. Every unit has a plain-keyboard spelling (`prom`, `deg`) because ‰ and ° are
awkward to type.

Slopes are stored as angles, which is why changing the display unit or the document's units never changes
the terrain.

## True angles

A true angle, such as a crease angle or a rotation, is a plain degree value and is never converted to
percent or ratio.

## See also

- [Editors](../interface/editors.md)
- [Preferences](../interface/preferences.md)
