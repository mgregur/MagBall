using System.Numerics;
using MagBall.Core;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>
/// Text, panels and buttons. Positions are in units where the window is at least 1280 x 720,
/// so the layout grows and shrinks with the window.
/// </summary>
public sealed class Ui
{
    private static readonly Color Edge = new(112, 150, 240, 255);

    private readonly Dictionary<string, Rectangle> _buttons = [];
    private readonly Dictionary<string, float> _hover = []; // how far each button has lit up, from 0 to 1
    private readonly List<(string Text, Vector2 Position, float Size, Color Color)> _texts = [];
    private readonly Font _font;
    private readonly float _digitWidth; // of the widest digit, at size 1
    private float _scale = 1f;
    private float _seconds;
    private float _dim;
    private bool _dimmed;
    private bool _pressed, _down;
    private string? _dragging;

    public Ui(string assets)
    {
        // Loaded large and scaled down with mipmaps, which stays sharp at every size used here.
        // Space to z: the braces after z are taller than the font size and make Raylib complain.
        int[] characters = [.. Enumerable.Range(' ', 'z' - ' ' + 1)];
        _font = Raylib.LoadFontEx(Path.Combine(assets, "Oxanium-Medium.ttf"), 96, characters, characters.Length);
        Raylib.GenTextureMipmaps(ref _font.Texture);
        Raylib.SetTextureFilter(_font.Texture, TextureFilter.Trilinear);
        _digitWidth = Enumerable.Range('0', 10).Max(digit => Measure($"{(char)digit}", 100)) / 100;
    }

    public UiShapes Shapes { get; } = new();
    public float Width { get; private set; }
    public float Height { get; private set; }
    public Vector2 Center => new(Width / 2, Height / 2);
    public Vector2 Mouse { get; private set; }

    /// <summary>Called whenever a button is clicked, to make a sound.</summary>
    public Action? Clicked { get; set; }

    /// <summary>Works out this frame's layout. Call before anything that uses the size or mouse position.</summary>
    public void Update(FrameInput input, float seconds)
    {
        _scale = MathF.Min(Raylib.GetScreenWidth() / 1280f, Raylib.GetScreenHeight() / 720f);
        _seconds = seconds;
        Width = Raylib.GetScreenWidth() / _scale;
        Height = Raylib.GetScreenHeight() / _scale;
        Mouse = input.Mouse / _scale;
        _pressed = input.Pressed;
        _down = input.Down;
        if (!_down) _dragging = null;
    }

    /// <param name="arrived">From 0 to 1 while a new screen fades in. Its buttons already work.</param>
    public void Begin(float arrived)
    {
        _buttons.Clear();
        _dimmed = false;
        Raylib.BeginMode2D(new Camera2D(Vector2.Zero, Vector2.Zero, 0f, _scale));
        Shapes.Opacity = arrived;
        Shapes.Shift = 14f * (1f - arrived);
        Shapes.Begin(_scale, _seconds);
    }

    /// <summary>Draws all the text on top. Keeping it for last lets the graphics card do each kind in one go.</summary>
    public void End()
    {
        Shapes.End();
        foreach ((string text, Vector2 position, float size, Color color) in _texts) Raylib.DrawTextEx(_font, text, position, size, 0, color);
        _texts.Clear();
        if (!_dimmed) _dim = 0f;
        Raylib.EndMode2D();
    }

    /// <summary>Middle of a button drawn last frame, in window pixels. Used by scripted runs.</summary>
    public Vector2 FindButton(string label)
    {
        Rectangle area = _buttons[label];
        return new Vector2(area.X + area.Width / 2, area.Y + area.Height / 2) * _scale;
    }

    public bool Contains(Rectangle area) => Raylib.CheckCollisionPointRec(Mouse, area);

    public float Measure(string text, float size) => Raylib.MeasureTextEx(_font, text, size, 0).X;

    /// <param name="align">0 puts the left edge at x, 0.5 the middle and 1 the right edge.</param>
    public void Text(string text, float x, float y, float size, Color color, float align = 0f)
    {
        color.A = (byte)(color.A * Shapes.Opacity);
        if (align != 0f) x -= Measure(text, size) * align;
        _texts.Add((text, new Vector2(x, y + Shapes.Shift), size, color));
    }

    /// <summary>A time in the middle of x. All digits take the same room, or it would tremble while it runs.</summary>
    public void Clock(string text, float x, float y, float size, Color color)
    {
        x -= text.Sum(Room) / 2;
        foreach (char c in text)
        {
            Text($"{c}", x + Room(c) / 2, y, size, color, 0.5f);
            x += Room(c);
        }

        float Room(char c) => size * _digitWidth * (char.IsDigit(c) ? 1f : 0.55f);
    }

    /// <summary>Darkens everything drawn so far. Between two screens that both do this, the darkness just stays.</summary>
    public void Dim(float amount)
    {
        _dimmed = true;
        _dim += (amount - _dim) * Ease(14f);
        float opacity = Shapes.Opacity;
        (Shapes.Opacity, Shapes.Shift) = (1f, 0f);
        Shapes.Dim(new Rectangle(0, 0, Width, Height), Palette.Background, _dim);
        (Shapes.Opacity, Shapes.Shift) = (opacity, 14f * (1f - opacity));
    }

    public void Panel(Rectangle area) => Shapes.Glass(area, Edge, 0.3f, 18);

    /// <summary>Draws a button and returns true in the frame it is clicked.</summary>
    /// <param name="primary">Filled with colour. Use for the one action most players want.</param>
    public bool Button(string label, Rectangle area, bool primary = false)
    {
        bool hover = Contains(area);
        ButtonBox(label, area, hover, primary, Palette.Anchor);
        float size = area.Height * 0.44f;
        size *= MathF.Min(1f, (area.Width - 32) / Measure(label, size));
        Text(label, area.X + area.Width / 2, area.Y + (area.Height - size) / 2, size, primary ? Palette.Background : Palette.Text, 0.5f);
        return IsClicked(hover);
    }

    /// <summary>A button that is on or off. Its label for scripted runs is "Ghost: on". Returns the new state.</summary>
    public bool Toggle(string label, Rectangle area, bool on)
    {
        string id = $"{label}: {(on ? "on" : "off")}";
        bool hover = Contains(area);
        ButtonBox(id, area, hover, false, Edge);
        Text(label, area.X + 18, area.Y + area.Height / 2 - 11, 22, Palette.Text);
        float knob = Approach("knob " + label, on ? 1f : 0f, 18f);
        Shapes.Switch(new Rectangle(area.X + area.Width - 66, area.Y + area.Height / 2 - 13, 48, 26), Palette.Anchor, knob);
        return IsClicked(hover) ? !on : on;
    }

    /// <summary>A bar to drag. Returns the new value, from 0 to 1.</summary>
    public float Slider(string label, Rectangle area, float value)
    {
        _buttons[label] = area;
        if (_pressed && Contains(area)) _dragging = label;
        var track = new Rectangle(area.X + 10, area.Y + area.Height - 16, area.Width - 20, 6);
        if (_dragging == label) value = MathF.Round(Math.Clamp((Mouse.X - track.X) / track.Width, 0f, 1f) * 20) / 20;

        Text(label, area.X, area.Y + 4, 24, Palette.Text);
        Text($"{MathF.Round(value * 100)}%", area.X + area.Width, area.Y + 4, 24, Palette.Muted, 1f);
        float active = Approach(label, _dragging == label || Contains(area) ? 1f : 0f, 14f);
        Bar(track, value, 9f + 3f * active, 0.35f + 0.5f * active);
        return value;
    }

    /// <summary>A track with a knob on it.</summary>
    public void Bar(Rectangle track, float value, float knob, float glow = 0.3f)
    {
        float radius = track.Height / 2;
        Shapes.Solid(track, new Color(34, 44, 80, 255), radius);
        if (value > 0f) Shapes.Solid(track with { Width = MathF.Max(track.Height, track.Width * value) }, Palette.Anchor, radius, glow);
        Shapes.Dot(new Vector2(track.X + track.Width * value, track.Y + radius), knob, Palette.Text, glow);
    }

    /// <summary>A button without a label, for the caller to draw on. The first value says how far it has risen under the mouse.</summary>
    public (float Lift, bool Clicked) Card(string id, Rectangle area, Color edge, bool enabled, bool primary)
    {
        bool hover = enabled && Contains(area);
        if (enabled) _buttons[id] = area;
        float lift = Approach(id, hover ? 1f : 0f, 16f);
        // Only the picture rises. The area that reacts stays, or the card would flicker at its lower edge.
        area.Y -= 5f * lift;
        Shapes.Glass(area, enabled ? edge : Palette.Border with { A = 110 }, (primary ? 0.55f : 0f) + 0.45f * lift, 14);
        return (lift, IsClicked(hover));
    }

    /// <summary>A flat tab. The chosen one is filled.</summary>
    public bool Tab(string label, string detail, Rectangle area, Color color, bool chosen)
    {
        bool hover = Contains(area);
        ButtonBox(label, area, hover, chosen, color);
        Color text = chosen ? Palette.Background : Palette.Text;
        Text(label, area.X + 18, area.Y + area.Height / 2 - 11, 22, text);
        Text(detail, area.X + area.Width - 18, area.Y + area.Height / 2 - 8, 16, chosen ? text : Palette.Muted, 1f);
        return IsClicked(hover);
    }

    /// <summary>
    /// A hexagon, so it can't be mistaken for a coin, with the first letter for people who can't tell the colours
    /// apart. Without a medal only the outline is drawn.
    /// </summary>
    public void Medal(Medal medal, Vector2 center, float radius)
    {
        Color color = medal switch
        {
            Core.Medal.Bronze => Palette.Bronze,
            Core.Medal.Silver => Palette.Silver,
            Core.Medal.Gold => Palette.Gold,
            _ => Palette.Border,
        };
        Shapes.Medal(center, radius, color, solid: medal != Core.Medal.None);
        if (medal == Core.Medal.None) return;

        float size = radius * 1.2f;
        Text($"{medal}"[..1], center.X, center.Y - size / 2, size, Palette.Background, 0.5f);
    }

    /// <summary>Moves a remembered value towards a target, for anything that should not jump.</summary>
    public float Approach(string id, float target, float speed)
    {
        // The first time it is simply there, so a screen doesn't open with everything moving.
        float value = _hover.TryGetValue(id, out float before) ? before + (target - before) * Ease(speed) : target;
        _hover[id] = MathF.Abs(value - target) < 0.004f ? target : value;
        return value;
    }

    public void Unload()
    {
        Shapes.Unload();
        Raylib.UnloadFont(_font);
    }

    private float Ease(float speed) => 1f - MathF.Exp(-speed * _seconds);

    private bool IsClicked(bool hover)
    {
        if (!hover || !_pressed) return false;
        Clicked?.Invoke();
        return true;
    }

    private void ButtonBox(string id, Rectangle area, bool hover, bool primary, Color color)
    {
        _buttons[id] = area;
        float lit = Approach(id, hover ? 1f : 0f, 16f);
        if (primary) Shapes.Filled(area, color, lit);
        else Shapes.Glass(area, Edge, lit);
    }
}
