using System.Numerics;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>
/// What makes a world look like its own place. Only the surroundings change: everything the player has to recognise
/// keeps its colour from <see cref="Palette"/> in all of them.
/// </summary>
/// <param name="Sky">The darkest colour of the sky, behind everything.</param>
/// <param name="NebulaA">The main colour of the clouds.</param>
/// <param name="NebulaB">The second colour, where the clouds are thickest.</param>
/// <param name="Light">The colour of the distant sun that lights walls, mines and coins.</param>
/// <param name="LightDirection">Towards that sun.</param>
/// <param name="Grid">The lines behind the play area.</param>
/// <param name="Border">The edge of the play area.</param>
/// <param name="Wall">The material of solid walls.</param>
/// <param name="Trim">The thin lights along the edges of walls.</param>
public sealed record Theme(Color Sky, Color NebulaA, Color NebulaB, Color Light, Vector3 LightDirection,
    Color Grid, Color Border, Color Wall, Color Trim)
{
    /// <summary>Blue and calm: in orbit around a planet.</summary>
    private static readonly Theme Orbit = new(
        Sky: new(5, 8, 20, 255), NebulaA: new(24, 62, 130, 255), NebulaB: new(40, 140, 170, 255),
        Light: new(255, 244, 226, 255), LightDirection: Vector3.Normalize(new(-0.55f, 0.75f, 0.75f)),
        Grid: new(44, 70, 130, 255), Border: new(96, 130, 210, 255),
        Wall: new(92, 106, 146, 255), Trim: new(150, 190, 255, 255));

    /// <summary>Magenta against copper: two poles of a magnetic star pulling at the same clouds.</summary>
    private static readonly Theme Polarity = new(
        Sky: new(14, 6, 18, 255), NebulaA: new(120, 30, 84, 255), NebulaB: new(190, 92, 48, 255),
        Light: new(255, 214, 190, 255), LightDirection: Vector3.Normalize(new(0.6f, 0.7f, 0.7f)),
        Grid: new(104, 48, 92, 255), Border: new(196, 116, 160, 255),
        Wall: new(134, 100, 104, 255), Trim: new(255, 206, 190, 255));

    /// <summary>Violet and cold green around a black hole, where even the grid bends.</summary>
    private static readonly Theme Warp = new(
        Sky: new(5, 5, 16, 255), NebulaA: new(62, 34, 132, 255), NebulaB: new(24, 128, 116, 255),
        Light: new(222, 232, 255, 255), LightDirection: Vector3.Normalize(new(-0.2f, 0.85f, 0.65f)),
        Grid: new(66, 56, 138, 255), Border: new(128, 120, 220, 255),
        Wall: new(82, 84, 122, 255), Trim: new(190, 200, 255, 255));

    /// <param name="world">Counted from 1.</param>
    public static Theme For(int world) => world switch { 2 => Polarity, 3 => Warp, _ => Orbit };
}
