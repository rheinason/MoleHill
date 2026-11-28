# mhResetTerrainBuild

Force-stops the selected terrain's build when it appears stuck, discarding queued rebuilds and cached preview state.

!!! reference "Reference"
    Command
    :   `mhResetTerrainBuild`

    Rhino toolbar button
    :   None.

    Related panel
    :   The reset-build button in the terrain toolbar. Its tooltip reads "Cancel the current worker, clear queued rebuilds, and drop cached preview state."

## Usage

1. Select the terrain in the panel.
2. Type `mhResetTerrainBuild` and press ++enter++.
3. A confirmation box appears: **Force Reset Build**. Its text reads "Force reset clears queued rebuilds and cancels the running build for the selected terrain. In-flight preview state will be discarded."
4. Choose **Yes** to reset. **No** (the default) leaves the build alone and the command is cancelled.

## Results

The running build is cancelled and every queued rebuild for that terrain is dropped. The terrain's definition is not changed. Press the rebuild button (**Force rebuild terrain now**) in the panel afterwards to build it again.

## Tips and limitations

- Use it only when a build never finishes or the status stays on a build that is clearly no longer running. A normal long build should be left to finish; pressing the rebuild button (**Force rebuild terrain now**) is the usual way to start over.
- If no terrain is selected, nothing happens.

## See also

- [mhConvertToRhino](mhconverttorhino.md)
- [Troubleshooting](../troubleshooting/index.md)
