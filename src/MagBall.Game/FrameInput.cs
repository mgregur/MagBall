using System.Numerics;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>Everything the player did this frame. Kept separate from Raylib so runs can be scripted.</summary>
public readonly record struct FrameInput(
    Vector2 Mouse, bool Pressed = false, bool Down = false, bool Nitro = false, bool Restart = false,
    bool Back = false, bool Pause = false, bool Confirm = false, bool ToggleTuning = false, bool ResetTuning = false,
    bool FullScreen = false, bool Focused = true)
{
    public static FrameInput Read() => new(
        Raylib.GetMousePosition(),
        Raylib.IsMouseButtonPressed(MouseButton.Left),
        Raylib.IsMouseButtonDown(MouseButton.Left),
        Raylib.IsMouseButtonDown(MouseButton.Right) || Raylib.IsKeyDown(KeyboardKey.Space),
        Raylib.IsKeyPressed(KeyboardKey.R),
        Raylib.IsKeyPressed(KeyboardKey.Escape),
        Raylib.IsKeyPressed(KeyboardKey.P), // because Esc leaves full screen in browsers
        Raylib.IsKeyPressed(KeyboardKey.Enter),
        Raylib.IsKeyPressed(KeyboardKey.F1),
        Raylib.IsKeyPressed(KeyboardKey.T),
        Raylib.IsKeyPressed(KeyboardKey.F),
        Raylib.IsWindowFocused());
}
