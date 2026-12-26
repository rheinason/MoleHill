// Reviews scan ground for a live terrain or exports curves and context.
using MoleHill.Rhino.Services;
using Rhino;
using Rhino.Commands;

namespace MoleHill.Rhino.Commands;

public sealed class MoleHillScanToTerrainCommand : Command
{
    public override string EnglishName => "mhScanToTerrain";

    protected override Result RunCommand(RhinoDoc doc, RunMode mode) =>
        ScanToTerrainCommandService.Run(doc);
}
