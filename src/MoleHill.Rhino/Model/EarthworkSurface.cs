namespace MoleHill.Rhino.Model;

/// <summary>Which surface Earthworks measures against its reference where a zone has a build-up.</summary>
public enum EarthworkSurface
{
    /// <summary>The underside of each zone's build-up: what is dug out or filled before the build-up goes
    /// in. Zones without a build-up, and ground outside every zone, are measured at the finished surface.</summary>
    Formation = 0,

    /// <summary>The finished surface everywhere, ignoring build-ups.</summary>
    Finished = 1,
}
