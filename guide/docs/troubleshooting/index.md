# Troubleshooting

When something does not work, start with the page that matches what you see.

| Symptom | Go to |
|---------|-------|
| The MoleHill panel, commands or Grasshopper tab are missing, or Rhino refuses to load the plug-in | [Installation problems](installation.md) |
| The terrain does not build, the status line shows a message, a card says **Not applied**, or rebuilds are slow | [Build problems](building.md) |
| Output is on the wrong layer, text is the wrong size, walls or surfaces are missing, or the mesh has holes | [Output problems](output.md) |
| A quick question | [FAQ](faq.md) |
| You think you have found a bug | [Reporting bugs](reporting-bugs.md) |

## Where to look first

1. **The Status card** at the bottom of the panel. Its collapsed row shows the most important line:
   the first failure, else the first warning, else the outcome (for example *Built in 0.17 s*). Open
   it for the whole build log.
2. **The command line.** MoleHill prints build start, finish and failure lines prefixed `[MoleHill]`.
3. **A card's own message.** A card that cannot change the terrain counts an *info* on its header (tick **Show Issues** to see it) and gives the reason in the Status log. See
   [Build problems](building.md#cards-that-say-not-applied).
4. **In Grasshopper**, the orange or red balloon on the component. Each page in the
   [Grasshopper](../grasshopper/index.md) section lists its messages.

![The Status card expanded after a Grade Pad was given an open curve, showing the build log line Grade Pad has no valid closed boundaries and the Copy Log and Copy Case buttons.](../images/troubleshooting/status-card.webp){ .screenshot }
