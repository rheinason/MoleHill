# FAQ

## Does MoleHill work on Mac, or in Rhino 7?

No. MoleHill is for Rhino 8 on Windows.

## Does it work offline? Does it send my data anywhere?

Yes, it works offline, and it sends nothing anywhere. The terrain engine runs entirely on your machine, and
a terrain is saved inside the Rhino file. MoleHill makes no network calls of its own: no update check, no
usage statistics. Installing and updating go through Rhino's Package Manager, only when you use it.

## Why does Rhino refuse a document with units set to "None"?

Lengths, tolerances and slopes need a real unit. Set **File ‣ Properties ‣ Units**. See [Installation problems](installation.md#molehill-requires-model-units).

## My edits do not change the terrain.

Check that **Live** is on, or press **Rebuild**. With **Live** off, edits wait until you rebuild. If the card says **Not applied**, read the reason. See [Build problems](building.md).

## What is the difference between a preview and a build?

A **preview** is a fast approximate update while you edit. The **final build** follows and is what Bake, Grasshopper Snapshot and exports use. Wait for **Built in …**.

## How do I get terrain out of MoleHill as ordinary Rhino objects?

Use **Bake** on the toolbar to copy the output to the document. The terrain stays live, and you can bake it again after a change.

## Which slope unit should I type?

Any. A slope field accepts `25%`, `150prom`, `14deg` and `1:3` whatever unit is displayed. `1:3` is read vertical:horizontal, so it is the flat batter. The unit shown comes from **Slope Units** in Settings, a personal preference not saved in the document. Grasshopper number inputs take degrees; only [Balance Grade Pad](../grasshopper/balance-grade-pad.md) takes units as text.

## Why are some Grasshopper settings missing compared with the panel?

The components cover a subset of the cards, and some inputs are simpler. See the [Grasshopper overview](../grasshopper/index.md).

## Why is the Revit tab missing in Grasshopper?

It appears only inside Rhino.Inside.Revit (Revit 2025 or later). In plain Rhino it is hidden on purpose.

## A file saved in a newer version opens read-only or not at all.

Document formats move forward between versions. Keep a copy of important files before updating, and update every machine that opens them.

!!! danger "MoleHill 1.8.0 and earlier can erase terrains"
    Saving a file from 1.10.0-beta or later in MoleHill 1.8.0 or earlier erases its terrains. Install 1.8.1 or
    later on every computer that shares your files. Versions 1.8.1 to 1.9.1 cannot show those terrains, but
    keep them in the file.

## Where are my terrain's layers?

Under a `MoleHill` root named for the terrain. See [Output problems](output.md#output-is-on-the-wrong-layer).
