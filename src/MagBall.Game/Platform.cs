using MagBall.Core;

namespace MagBall.Game;

/// <summary>What differs between the Windows and the browser version.</summary>
/// <param name="Assets">Folder with the font, the sounds and the music.</param>
/// <param name="CanQuit">A browser tab can't close itself.</param>
/// <param name="Sliders">Whether F1 opens the physics sliders.</param>
/// <param name="DefaultQuality">Used until the player chooses one.</param>
public sealed record Platform(string Assets, bool CanQuit, bool Sliders, Action ToggleFullScreen, Quality DefaultQuality);
