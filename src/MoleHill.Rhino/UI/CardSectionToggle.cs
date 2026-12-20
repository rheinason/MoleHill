namespace MoleHill.Rhino.UI;

/// <summary>
/// A <see cref="CardSection"/> heading's on/off switch: its state, what toggling it commits, and its help.
/// The way a Blender panel's header checkbox switches the feature its panel sets up.
/// </summary>
internal sealed record CardSectionToggle(bool IsOn, Action<bool> Commit, string Help);
