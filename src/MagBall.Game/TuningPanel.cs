using System.Globalization;
using MagBall.Core;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>Development sliders for changing the physics while playing. Shown with F1.</summary>
public sealed class TuningPanel
{
    private sealed record Slider(string Label, float Min, float Max, Func<Tuning, float> Get, Action<Tuning, float> Set);

    private static readonly Slider[] Sliders =
    [
        new("Orbit radius", 1f, 6f, t => t.OrbitRadius, (t, v) => t.OrbitRadius = v),
        new("Orbit speed", 2f, 20f, t => t.OrbitSpeed, (t, v) => t.OrbitSpeed = v),
        new("Pull (k)", 1f, 40f, t => t.Stiffness, (t, v) => t.Stiffness = v),
        new("Settling (c)", 0f, 10f, t => t.Damping, (t, v) => t.Damping = v),
        new("Max pull", 5f, 80f, t => t.MaxPull, (t, v) => t.MaxPull = v),
        new("Range", 2f, 20f, t => t.Range, (t, v) => t.Range = v),
        new("Repel power", 0f, 80f, t => t.RepelPower, (t, v) => t.RepelPower = v),
        new("Repel top speed", 5f, 40f, t => t.RepelTopSpeed, (t, v) => t.RepelTopSpeed = v),
        new("Nitro power", 0f, 50f, t => t.NitroPower, (t, v) => t.NitroPower = v),
        new("Nitro top speed", 5f, 50f, t => t.NitroTopSpeed, (t, v) => t.NitroTopSpeed = v),
    ];

    private const float Left = 16, Top = 110, Width = 280, RowHeight = 44, Padding = 14;

    private static readonly Rectangle Bounds = new(Left, Top, Width, Sliders.Length * RowHeight + Padding * 2 + 22);

    private int? _dragging;

    public bool Visible { get; private set; }

    /// <summary>Whether any value is different from the normal game.</summary>
    public static bool IsChanged(Tuning tuning)
    {
        var defaults = new Tuning();
        return Sliders.Any(s => s.Get(tuning) != s.Get(defaults));
    }

    public bool Covers(Ui ui) => Visible && ui.Contains(Bounds);

    public void Update(FrameInput input, Ui ui, Tuning tuning)
    {
        if (input.ToggleTuning) Visible = !Visible;
        if (!Visible || !input.Down) _dragging = null;
        if (!Visible) return;

        if (input.ResetTuning)
        {
            var defaults = new Tuning();
            foreach (Slider slider in Sliders) slider.Set(tuning, slider.Get(defaults));
        }

        if (input.Pressed && Covers(ui))
            _dragging = Math.Clamp((int)((ui.Mouse.Y - Top - Padding) / RowHeight), 0, Sliders.Length - 1);

        if (_dragging is { } index)
        {
            Slider slider = Sliders[index];
            Rectangle track = Track(index);
            float amount = Math.Clamp((ui.Mouse.X - track.X) / track.Width, 0f, 1f);
            slider.Set(tuning, slider.Min + amount * (slider.Max - slider.Min));
        }
    }

    public void Draw(Ui ui, Tuning tuning)
    {
        if (!Visible) return;
        ui.Panel(Bounds);
        for (int i = 0; i < Sliders.Length; i++)
        {
            Slider slider = Sliders[i];
            Rectangle track = Track(i);
            float value = slider.Get(tuning);
            float amount = (value - slider.Min) / (slider.Max - slider.Min);

            ui.Text(slider.Label, track.X, track.Y - 24, 18, Palette.Text);
            ui.Text(value.ToString("0.00", CultureInfo.InvariantCulture), track.X + track.Width, track.Y - 24, 18, Palette.Anchor, 1f);
            ui.Bar(track, amount, 7);
        }
        ui.Text(IsChanged(tuning) ? "T: reset    Changed, so times don't count" : "T: reset    F1: hide", Left + Padding, Bounds.Y + Bounds.Height - 28, 15, Palette.Muted);
    }

    private static Rectangle Track(int index) =>
        new(Left + Padding, Top + Padding + index * RowHeight + 26, Width - Padding * 2, 4);
}
