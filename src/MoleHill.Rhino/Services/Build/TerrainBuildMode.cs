namespace MoleHill.Rhino.Services;

internal enum TerrainBuildMode
{
    Final = 0,
    Preview = 1,

    /// <summary>
    /// One frame of a drag (see <c>Services/LiveDrag</c>). It reads the final build's stage cache, so
    /// untouched cards cost nothing and touched ones run their exact code, builds no dependent outputs, and
    /// carries the change across heavy refinement cards instead of re-running them. Its cache is thrown away:
    /// never merge it, because its stages may lack final-only outputs such as wall solids.
    /// </summary>
    Drag = 2
}
