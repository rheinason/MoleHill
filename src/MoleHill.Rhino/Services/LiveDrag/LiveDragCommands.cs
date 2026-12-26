namespace MoleHill.Rhino.Services;

/// <summary>
/// The Rhino commands a terrain follows while they run. A mouse drag, a control-point drag and the gumball all
/// run as <c>Drag</c>. Copy leaves the originals where they are, so there the terrain shows original and copy
/// (<see cref="LiveDragPose.LeavesOriginals"/>). Array and the like make more than the one copy that can be read.
/// </summary>
internal static class LiveDragCommands
{
    private static readonly HashSet<string> Followed = new(StringComparer.OrdinalIgnoreCase)
    {
        "Drag", "Move", "Rotate", "Rotate3D", "Scale", "Scale1D", "Scale2D", "ScaleNU", "Shear", "Copy"
    };

    public static bool Follows(string? commandEnglishName) =>
        commandEnglishName != null && Followed.Contains(commandEnglishName);

    /// <summary>
    /// True while a followed command leaves the originals behind: Copy always, and Rotate, Scale and Shear by
    /// their Copy option. The option shows nowhere but in the prompt, in Rhino's own language, so only an English Rhino
    /// is recognised; elsewhere the terrain follows the copy until the command ends.
    /// </summary>
    public static bool LeavesOriginals(string? commandEnglishName, string? commandPrompt) =>
        string.Equals(commandEnglishName, "Copy", StringComparison.OrdinalIgnoreCase) || commandPrompt?.Contains("Copy=Yes", StringComparison.OrdinalIgnoreCase) == true;
}
