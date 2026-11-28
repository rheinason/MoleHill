# Commands

Commands are typed at the Rhino command line, or run from the **MoleHill** toolbar (tabs **Geometry**, **Blocks** and **Document**). Each page gives the prompts in order and every option. Options that read a slope use your chosen unit; see [Units and slopes](../concepts/units-and-slopes.md).

A toolbar button that has a right-click variant is named on both pages. Options you change are remembered for the rest of the Rhino session.

## Terrain and panel

| Command | What it does |
|---|---|
| [mhPanel](mhpanel.md) | Open the MoleHill panel. |
| [mhCreateTerrain](mhcreateterrain.md) | Create a terrain from the selected points and curves and open the panel. |
| [mhConvertToRhino](mhconverttorhino.md) | Bake the selected terrain to Rhino objects and detach it from MoleHill. |
| [mhResetTerrainBuild](mhresetterrainbuild.md) | Force-stop a stuck build of the selected terrain. |

## Input preparation

| Command | What it does |
|---|---|
| [mhValidateTerrainInputs](mhvalidateterraininputs.md) | Remove duplicates, join near endpoints and collapse short segments. |
| [mhSplitAtIntersections](mhsplitatintersections.md) | Split curves where they cross each other. |
| [mhMergeControlPoints](mhmergecontrolpoints.md) | Move chosen control points to one shared location. |
| [mhTrimBoundary](mhtrimboundary.md) | Trim curves against closed boundary curves. |
| [mhSoftEditCurves](mhsofteditcurves.md) | Move curves with a soft falloff. |
| [mhLiftCurvesWithLine](mhliftcurveswithline.md) | Raise curves in steps in the order a line crosses them. |

## Curves and grades

| Command | What it does |
|---|---|
| [mhSlopeCurve](mhslopecurve.md) | Give a whole curve a constant slope. |
| [mhSlopeCurveSection](mhslopecurvesection.md) | Re-grade a picked stretch of a curve, or blend it to the terrain. |
| [mhSlopeControlPoints](mhslopecontrolpoints.md) | Put chosen control points on a slope from a reference point. |
| [mhTwoPointInterpolation](mhtwopointinterpolation.md) | Place spot points interpolated between a low and a high point. |
| [mhGradientInterpolation](mhgradientinterpolation.md) | Place spot points on a constant slope from a base point. |
| [mhDrapeCurve](mhdrapecurve.md) | Lay curves onto meshes, surfaces or the active terrain. |
| [mhDrapeCurveSection](mhdrapecurvesection.md) | Drape only a stretch of a curve and tie it back in. |
| [mhInspectCurve](mhinspectcurve.md) | Open the profile inspector with checks and measurements. |
| [mhEditProfile](mheditprofile.md) | Draw a long section, edit it with Rhino tools, write it back. |
| [mhReplaceCurveSection](mhreplacecurvesection.md) | Replace a stretch of one curve with another curve. |
| [mhOffsetFeature](mhoffsetfeature.md) | Offset a feature line in plan with a height or slope change. |

## Routes

| Command | What it does |
|---|---|
| [mhSuggestRoute](mhsuggestroute.md) | Suggest up to three routes between picked points within a maximum grade. |
| [mhRelaxRoute](mhrelaxroute.md) | Relax a sketched route over the terrain, live. |

## Walls and pads

| Command | What it does |
|---|---|
| [mhCreateWall](mhcreatewall.md) | Draw a wall rail and its parallel offset rail. |
| [mhBalancePad](mhbalancepad.md) | Move pad boundaries until cut and fill balance. |

## Import and export

| Command | What it does |
|---|---|
| [mhImportLandXml](mhimportlandxml.md) | Import LandXML surfaces as terrains. |
| [mhExportLandXml](mhexportlandxml.md) | Export the selected terrain as a LandXML surface. |
| [mhImportGeoTiff](mhimportgeotiff.md) | Place a GeoTIFF as a picture frame. |
| [mhImportGeoTiffTerrain](mhimportgeotiffterrain.md) | Build a terrain from a GeoTIFF elevation model. |
| [mhImportSurveyPoints](mhimportsurveypoints.md) | Import a coded survey point file. |
| [mhEditFieldCodes](mheditfieldcodes.md) | Edit what survey codes mean. |
| [mhExportTerrainReport](mhexportterrainreport.md) | Write the terrain's quantities to a CSV file. |
| [mhTerrainToCurves](mhterraintocurves.md) | Turn a dense terrain into contours, spots and borders. |
| [mhScanToTerrain](mhscantoterrain.md) | Turn a scan into ground curves, walls, kerbs and buildings. |

## Georeference and coordinates

| Command | What it does |
|---|---|
| [mhOrientToOrigin](mhorienttoorigin.md) | Move the document near the origin and save the project base. |
| [mhConvertToRealWorldCoordinates](mhconverttorealworldcoordinates.md) | Move selected geometry to real-world coordinates. |
| [mhConvertToProjectCoordinates](mhconverttoprojectcoordinates.md) | Move selected geometry to local project coordinates. |
| [mhImportWithGeoref](mhimportwithgeoref.md) | Import or paste real-world geometry into the local model. |
| [mhExportWithGeoref](mhexportwithgeoref.md) | Export selected geometry at real-world coordinates. |
| [mhCopyWithGeoref](mhcopywithgeoref.md) | Copy selected geometry at real-world coordinates. |
| [mhClearProjectBase](mhclearprojectbase.md) | Delete the saved project base without moving geometry. |

## Layers and blocks

| Command | What it does |
|---|---|
| [mhApplyLayerTemplate](mhapplylayertemplate.md) | Create a template's layers for every terrain. |
| [mhEditLayerTemplates](mheditlayertemplates.md) | Edit layer templates. |
| [mhResetLayerStyles](mhresetlayerstyles.md) | Re-apply template colours and print widths to existing layers. |
| [mhExternalizeBlock](mhexternalizeblock.md) | Save a block to a file and link it. |
| [mhUpdateAllLinkedBlocks](mhupdatealllinkedblocks.md) | Reload all linked blocks. |
| [mhAddMarkerParentheses](mhaddmarkerparentheses.md) | Wrap marker text in parentheses. |
| [mhRemoveMarkerParentheses](mhremovemarkerparentheses.md) | Remove marker parentheses. |
| [mhSetSunNorth](mhsetsunnorth.md) | Set the document's north from a line. |
