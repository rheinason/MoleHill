# Rhino toolbar

Besides the panel, MoleHill installs a toolbar group named **MoleHill** into Rhino. Its buttons are
commands that *prepare input*: they make and fix the curves and points a terrain is built from, and
handle documents and coordinates. They never edit a terrain's modifier stack; that stays in the
[panel](index.md).

!!! reference "Reference"
    Toolbar
    :   **MoleHill** group, with three tabs: **Geometry**, **Document**, **Blocks**

![The MoleHill Geometry tab selected, here docked beside Rhino's standard toolbar tabs, with its buttons for preparing curves and points.](../images/interface/rhino-toolbar-geometry.webp){ .screenshot }
![The MoleHill Document tab selected, with its buttons for documents, layers and coordinates.](../images/interface/rhino-toolbar-document.webp){ .screenshot }

The toolbar is loaded automatically when the plug-in starts. After an update the old toolbar is closed
and the new one opened, so changed or new buttons appear without any manual step. If the group is not
visible, open Rhino's toolbar list and tick **MoleHill**.

## Left click and right click

Each button runs a command on **left click**. Some buttons have a second command on **right click**,
reserved for a *variant* of the left one: the same task done another way, or its opposite. The right-click
command's own icon is never shown; only the left one is painted. Hover a button for the left command's
name.

The tables below list the left-click command first and its right-click variant beside it.

## Geometry

Preparing curves and points that feed a terrain.

| Left click | Right click |
|------------|-------------|
| [`mhTwoPointInterpolation`](../commands/mhtwopointinterpolation.md) | |
| [`mhGradientInterpolation`](../commands/mhgradientinterpolation.md) | |
| [`mhOffsetFeature`](../commands/mhoffsetfeature.md) | |
| [`mhReplaceCurveSection`](../commands/mhreplacecurvesection.md) | |
| [`mhSlopeCurve`](../commands/mhslopecurve.md) | [`mhSlopeCurveSection`](../commands/mhslopecurvesection.md) |
| [`mhSlopeControlPoints`](../commands/mhslopecontrolpoints.md) | |
| [`mhMergeControlPoints`](../commands/mhmergecontrolpoints.md) | |
| [`mhSoftEditCurves`](../commands/mhsofteditcurves.md) | |
| [`mhLiftCurvesWithLine`](../commands/mhliftcurveswithline.md) | |
| [`mhInspectCurve`](../commands/mhinspectcurve.md) | |
| [`mhTrimBoundary`](../commands/mhtrimboundary.md) | |
| [`mhSplitAtIntersections`](../commands/mhsplitatintersections.md) | |
| [`mhDrapeCurve`](../commands/mhdrapecurve.md) | [`mhDrapeCurveSection`](../commands/mhdrapecurvesection.md) |
| [`mhBalancePad`](../commands/mhbalancepad.md) | |
| [`mhEditProfile`](../commands/mheditprofile.md) | |
| [`mhTerrainToCurves`](../commands/mhterraintocurves.md) | |
| [`mhScanToTerrain`](../commands/mhscantoterrain.md) | |
| [`mhSuggestRoute`](../commands/mhsuggestroute.md) | [`mhRelaxRoute`](../commands/mhrelaxroute.md) |
| [`mhCreateWall`](../commands/mhcreatewall.md) | |
| [`mhValidateTerrainInputs`](../commands/mhvalidateterraininputs.md) | |

## Document

Coordinates, layers, import and export.

| Left click | Right click |
|------------|-------------|
| [`mhOrientToOrigin`](../commands/mhorienttoorigin.md) | [`mhClearProjectBase`](../commands/mhclearprojectbase.md) (does not move geometry) |
| [`mhConvertToRealWorldCoordinates`](../commands/mhconverttorealworldcoordinates.md) | |
| [`mhConvertToProjectCoordinates`](../commands/mhconverttoprojectcoordinates.md) | |
| [`mhImportWithGeoref`](../commands/mhimportwithgeoref.md) | |
| [`mhExportWithGeoref`](../commands/mhexportwithgeoref.md) | [`mhCopyWithGeoref`](../commands/mhcopywithgeoref.md) |
| [`mhSetSunNorth`](../commands/mhsetsunnorth.md) | |
| [`mhImportGeoTiff`](../commands/mhimportgeotiff.md) | [`mhImportGeoTiffTerrain`](../commands/mhimportgeotiffterrain.md) |
| [`mhApplyLayerTemplate`](../commands/mhapplylayertemplate.md) | [`mhEditLayerTemplates`](../commands/mheditlayertemplates.md) |
| [`mhImportLandXml`](../commands/mhimportlandxml.md) | |
| [`mhImportSurveyPoints`](../commands/mhimportsurveypoints.md) | [`mhEditFieldCodes`](../commands/mheditfieldcodes.md) |
| [`mhExportLandXml`](../commands/mhexportlandxml.md) | [`mhExportTerrainReport`](../commands/mhexportterrainreport.md) |
| [`mhResetLayerStyles`](../commands/mhresetlayerstyles.md) | |

## Blocks

Block utilities. See each command page for what it does to the blocks.

| Left click | Right click |
|------------|-------------|
| [`mhExternalizeBlock`](../commands/mhexternalizeblock.md) | |
| [`mhUpdateAllLinkedBlocks`](../commands/mhupdatealllinkedblocks.md) | |
| [`mhAddMarkerParentheses`](../commands/mhaddmarkerparentheses.md) | [`mhRemoveMarkerParentheses`](../commands/mhremovemarkerparentheses.md) |

## Commands without a button

Terrain *definition* work belongs to the panel and has no toolbar button: creating a terrain, editing its
cards, and baking or detaching it. These are still available at the command line:

- [`mhPanel`](../commands/mhpanel.md) opens the panel.
- [`mhCreateTerrain`](../commands/mhcreateterrain.md) creates a terrain.
- [`mhConvertToRhino`](../commands/mhconverttorhino.md) bakes the selected terrain and detaches it.

Diagnostic commands for support (for example `mhBenchmarkLargeTin`) are command-line only and are not
documented here.

## Customising

The toolbar is an ordinary Rhino toolbar. You can drag any MoleHill command into your own toolbar or a
keyboard alias with Rhino's Options ‣ Toolbars. Edits you make to the installed MoleHill toolbar are
replaced when a MoleHill update changes it, so keep your own layout in a separate toolbar file.
<!-- verify: that user edits to the installed MoleHill.Toolbar-<hash>.rui are discarded on update; inferred from ToolbarInstaller closing older stamped files and deleting them -->

## See also

- [Commands](../commands/index.md)
- [Interface overview](index.md)
