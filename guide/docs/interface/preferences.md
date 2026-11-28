# Preferences

MoleHill keeps a few settings per user rather than per document. They do not travel with a .3dm file
and never change a terrain. There is no separate Preferences dialog; each setting lives where you use it.

!!! reference "Reference"
    Panel
    :   **Terrain Settings** ‣ **Slope Units**

## Slope unit

**Slope Units** (in [Terrain Settings](settings.md)) chooses how slope fields are displayed:

| Choice | Shown as | Example |
|--------|----------|---------|
| **Percent (%)** | percent | `33.3%` |
| **Promille (‰)** | parts per thousand | `333.3‰` |
| **Ratio (1:3)** | vertical : horizontal | `1:3` |
| **Degrees (°)** | angle | `18.4°` |

The default is Percent. The setting is also used by slope options at the command line, so a command prompt
and a card field agree. Whatever you choose, a field always accepts any unit typed into it. See
[Units and slopes](../concepts/units-and-slopes.md).

An analysis or annotation that shows slopes (a Slope analysis, a Grade Callout) keeps its *own* unit setting
on its card, because that unit is part of the drawing, not how you type.

## Theme

There is no theme setting. The panel reads Rhino's own light or dark theme and follows it, including when
you switch while the panel is open or hidden.

## Which sections are open

Open and closed state of card sections (for example **Boundaries** on a Grade Pad) is remembered per card
type in your settings. Card collapse state and the Terrain Settings and Status strips are *not* saved
across sessions.
<!-- verify: whether the Terrain Settings / Status expanded state persists between Rhino sessions (_settingsExpanded / _statusExpanded are fields; not traced to a saved preference) -->

## Files on your machine

Three things are stored in your Windows user profile rather than the document:

- **Layer templates**, in `layer-templates.json` inside a `MoleHill` folder under your AppData
  (Roaming) folder. Edit them with [`mhEditLayerTemplates`](../commands/mheditlayertemplates.md). A
  document keeps its own copy of the template it uses, so sharing a file does not need your templates.
  The editor's **Open Settings Folder** button takes you there.
- **Field code tables** for [`mhImportSurveyPoints`](../commands/mhimportsurveypoints.md), in
  `field-codes.json` in the same folder, edited with
  [`mhEditFieldCodes`](../commands/mheditfieldcodes.md).

- **Saved colour ramps** (from the **Save** button on a colour ramp), in `color-ramps.json` in the same folder.

The curve inspector also remembers its rule thresholds between sessions.
<!-- verify: wording of inspector persistence; architecture.md says "user-persistent, unit-aware thresholds" for mhInspectCurve rules -->

## See also

- [Terrain Settings](settings.md)
- [Layers](../concepts/layers.md)
