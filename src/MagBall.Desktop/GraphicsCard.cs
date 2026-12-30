using System.Runtime.InteropServices;
using MagBall.Core;

namespace MagBall.Desktop;

/// <summary>Finds out what draws the game. Laptops often have two graphics cards, and Windows picks one of them.</summary>
public static partial class GraphicsCard
{
    private const uint RendererName = 0x1F01;

    /// <summary>Its name. Only works once there is a window.</summary>
    public static string Name => Marshal.PtrToStringAnsi(GetString(RendererName)) ?? "";

    /// <summary>What suits it until the player chooses. Cards of their own manage everything, built-in ones don't.</summary>
    public static Quality SuggestedQuality =>
        new[] { "GeForce", "RTX", "Quadro", "Radeon RX", "Arc" }.Any(Name.Contains) ? Quality.High : Quality.Medium;

    [LibraryImport("opengl32", EntryPoint = "glGetString")]
    private static partial nint GetString(uint name);
}
