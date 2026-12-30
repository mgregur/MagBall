using Raylib_cs;

namespace MagBall.Game;

public static class Palette
{
    public static readonly Color Background = new(8, 10, 22, 255);
    public static readonly Color Panel = new(18, 23, 44, 240);
    public static readonly Color Grid = new(30, 37, 66, 255);
    public static readonly Color Border = new(82, 98, 156, 255);
    public static readonly Color Text = new(232, 237, 252, 255);
    public static readonly Color Muted = new(150, 163, 205, 255);

    public static readonly Color Ball = new(255, 150, 60, 255);
    public static readonly Color Anchor = new(92, 200, 255, 255);
    public static readonly Color IdleAnchor = new(72, 92, 150, 255);
    public static readonly Color Repeller = new(255, 105, 190, 255);
    public static readonly Color IdleRepeller = new(158, 74, 128, 255);
    public static readonly Color Coin = new(255, 222, 70, 255);
    public static readonly Color Nitro = new(120, 240, 140, 255);
    public static readonly Color Hazard = new(240, 64, 84, 255);
    public static readonly Color Exit = new(196, 140, 255, 255);

    public static readonly Color Well = new(120, 116, 230, 255);

    /// <summary>One per pair in a level: turquoise and white.</summary>
    public static readonly Color[] Portals = [new(40, 224, 208, 255), new(236, 240, 250, 255)];

    public static readonly Color Wall = new(96, 108, 150, 255);

    // Only on the menus and next to the timer, never in the level itself.
    public static readonly Color Bronze = new(206, 134, 92, 255);
    public static readonly Color Silver = new(196, 206, 226, 255);
    public static readonly Color Gold = new(255, 210, 64, 255);
}
