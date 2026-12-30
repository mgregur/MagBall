using System.Runtime.InteropServices.JavaScript;
using MagBall.Core;
using MagBall.Game;
using Raylib_cs;

namespace MagBall.Web;

/// <summary>
/// The browser version. A loop in C# would freeze the page, so main.js calls <see cref="Frame"/> for every frame.
/// </summary>
public static partial class Host
{
    private static readonly Platform Platform = new("/assets", CanQuit: false, Sliders: false, ToggleFullScreen, Quality.High);
    private static App _app = null!;

    public static void Main()
    {
        // Smooth edges can only be asked for before the window exists. The other flags do nothing here.
        Raylib.SetConfigFlags(ConfigFlags.Msaa4xHint);
        Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
        Raylib.InitWindow(1280, 720, "MagBall");
        Raylib.SetExitKey(KeyboardKey.Null);
        _app = new App(LevelFile.LoadFolder("/levels"), Progress.Load(new BrowserStorage()), Platform);
    }

    /// <summary>Browsers only allow sound after a click, so the page calls this from one.</summary>
    [JSExport]
    public static void EnableSound() => _app.EnableSound();

    [JSImport("toggleFullScreen", "page")]
    private static partial void ToggleFullScreen();

    /// <summary>Sets the size of the picture in real screen pixels.</summary>
    /// <param name="mouseScale">Screen pixels per page unit. Raylib gives mouse positions in page units.</param>
    [JSExport]
    public static void Resize(int width, int height, double mouseScale)
    {
        Raylib.SetWindowSize(width, height);
        Raylib.SetMouseScale((float)mouseScale, (float)mouseScale);
    }

    /// <param name="focused">Only the page knows this for sure. Raylib doesn't notice a change of tabs.</param>
    [JSExport]
    public static void Frame(double seconds, bool focused) =>
        // The page handles F itself, because browsers don't allow full screen a moment later.
        _app.Frame(FrameInput.Read() with { Focused = focused, FullScreen = false }, (float)seconds);
}
