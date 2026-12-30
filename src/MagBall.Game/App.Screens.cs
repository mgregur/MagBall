using System.Numerics;
using MagBall.Core;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>What the screens look like, and what their buttons do.</summary>
public sealed partial class App
{
    private static readonly string[] WorldNames = ["Orbit", "Polarity", "Warp"];


    private void DrawTitle()
    {
        const float left = 104, width = 300;
        Ui.Shapes.End();
        _logo.Draw(left, 196, 590, _time, Ui.Shapes.Opacity);
        Ui.Shapes.Resume();
        Ui.Text("Swing from anchor to anchor. Dodge the mines. Reach the ring.", left, 292, 23, Palette.Muted);

        int finished = _levels.Count(_progress.IsFinished);
        int next = NextUnfinished();

        string play = finished == 0 ? "Play" : "Continue";
        if (next >= 0 && Ui.Button(play, new Rectangle(left, 356, width, 60), primary: true)) StartLevel(next);
        float y = next >= 0 ? 430 : 356;
        if (Ui.Button("Levels", new Rectangle(left, y, width, 60), primary: next < 0)) ShowMenu(Screen.LevelSelect);
        y += 74;
        if (Ui.Button("Settings", new Rectangle(left, y, width, 60))) Screen = Screen.Settings;
        y += 74;
        if (_platform.CanQuit)
        {
            if (Ui.Button("Quit", new Rectangle(left, y, width, 60))) Running = false;
            y += 74;
        }
        if (finished == 0) return;

        Ui.Bar(new Rectangle(left, y + 4, width, 4), (float)finished / _levels.Count, 0, 0.5f);
        Ui.Text($"{finished} of {_levels.Count} levels finished", left, y + 18, 18, Palette.Muted);
    }

    private void DrawLevelSelect(FrameInput input)
    {
        const int columns = 5;
        const float cardWidth = 208, cardHeight = 196, gap = 16, top = 184;

        Ui.Dim(0.72f);
        float left = Ui.Center.X - (columns * cardWidth + (columns - 1) * gap) / 2;
        float right = left + columns * cardWidth + (columns - 1) * gap;
        Ui.Text("Levels", left, 42, 56, Palette.Text);
        DrawTotals(right, 72);

        float x = left;
        foreach (IGrouping<int, LevelEntry> world in _levels.GroupBy(l => l.World))
        {
            var tab = new Rectangle(x, 118, 208, 46);
            string name = WorldNames.ElementAtOrDefault(world.Key - 1) ?? $"World {world.Key}";
            string done = $"{world.Count(_progress.IsFinished)}/{world.Count()}";
            if (Ui.Tab(name, done, tab, WorldColor(world.Key), world.Key == _tab)) _tab = world.Key;
            x += tab.Width + gap;
        }

        int next = NextUnfinished();
        int[] shown = [.. Enumerable.Range(0, _levels.Count).Where(i => _levels[i].World == _tab)];
        for (int n = 0; n < shown.Length; n++)
        {
            var area = new Rectangle(left + n % columns * (cardWidth + gap), top + n / columns * (cardHeight + gap), cardWidth, cardHeight);
            if (DrawCard(area, shown[n], n + 1, isNext: shown[n] == next)) StartLevel(shown[n]);
        }

        float bottom = top + (shown.Length + columns - 1) / columns * (cardHeight + gap) + 14;
        if (Ui.Button("Back", new Rectangle(left, bottom, 160, 52)) || input.Back) ShowMenu(Screen.Title);
    }

    /// <summary>One level with a small map, its name and what the player has reached there.</summary>
    private bool DrawCard(Rectangle area, int level, int number, bool isNext)
    {
        bool unlocked = _progress.IsUnlocked(_levels, level);
        bool finished = _progress.IsFinished(_levels[level]);
        Color edge = isNext ? Palette.Anchor : WorldColor(_levels[level].World);
        (float lift, bool clicked) = Ui.Card($"level {level + 1}", area, edge, unlocked, primary: isNext);
        area.Y -= 5f * lift;

        var map = new Rectangle(area.X + 10, area.Y + 10, area.Width - 20, 108);
        Ui.Shapes.Solid(map, Palette.Background with { A = 170 }, 8);
        LevelPreview.Draw(Ui.Shapes, _levels[level].Level, new Rectangle(map.X + 8, map.Y + 6, map.Width - 16, map.Height - 12), unlocked ? 0.9f + 0.1f * lift : 0.22f);
        if (!unlocked) DrawLock(new Vector2(map.X + map.Width / 2, map.Y + map.Height / 2));

        Result? result = _progress.Find(_levels[level]);
        string status = !unlocked ? "Locked"
            : !finished ? isNext ? "Play next" : "Not finished"
            : result?.Time is { } best ? $"Best {FormatTime(best)}"
            : "Finished";
        Color locked = Palette.Muted with { A = 130 };
        Ui.Text($"{number}  {_levels[level].Level.Name}", area.X + 16, area.Y + 130, 21, unlocked ? Palette.Text : locked);
        Ui.Text(status, area.X + 16, area.Y + 160, 18, isNext ? Palette.Anchor : unlocked ? Palette.Muted : locked);
        if (!finished) return clicked;

        Ui.Medal(_progress.MedalFor(_levels[level]), new Vector2(area.X + area.Width - 56, area.Y + 168), 14);
        DrawCoin(new Vector2(area.X + area.Width - 24, area.Y + 168), 10, result?.Coins == true);
        return clicked;
    }

    private void DrawLock(Vector2 center)
    {
        Ui.Shapes.Ring(center - new Vector2(0, 6), 9, Palette.Muted, 0.28f);
        Ui.Shapes.Solid(new Rectangle(center.X - 12, center.Y - 3, 24, 18), Palette.Muted, 4);
        Ui.Shapes.Dot(center + new Vector2(0, 6), 3, Palette.Background);
    }

    /// <summary>How many of each medal and how many coin badges the player has, ending at the right edge.</summary>
    private void DrawTotals(float right, float middle)
    {
        string coins = $"{_levels.Count(l => _progress.Find(l)?.Coins == true)}/{_levels.Count}";
        Ui.Text(coins, right, middle - 13, 26, Palette.Text, 1f);
        float x = right - Ui.Measure(coins, 26) - 24;
        DrawCoin(new Vector2(x, middle), 13, true);

        x -= 60;
        ILookup<Medal, LevelEntry> earned = _levels.ToLookup(_progress.MedalFor);
        foreach (Medal medal in new[] { Medal.Gold, Medal.Silver, Medal.Bronze })
        {
            int count = earned[medal].Count();
            Ui.Text($"{count}", x, middle - 13, 26, Palette.Text, 1f);
            x -= Ui.Measure($"{count}", 26) + 26;
            Ui.Medal(medal, new Vector2(x, middle), 16);
            x -= 46;
        }
    }

    private void DrawHud(FrameInput input)
    {
        Level level = _world.Level;
        // The bright clouds of some skies reach up here.
        float name = Ui.Measure(LevelTitle(), 30);
        Ui.Shapes.Plate(new Rectangle(-name - 90, -60, name * 2f + 240, 190), 0.6f);
        Ui.Text(LevelTitle(), 24, 18, 30, Palette.Text);
        DrawCoins(24, 72, 11, _world.CoinsCollected, level.Coins.Count);

        Ui.Shapes.Plate(new Rectangle(Ui.Center.X - 190, -70, 380, 185), 0.75f);
        Ui.Clock(FormatTime(_world.Hundredths), Ui.Center.X, 14, 40, Palette.Text);
        int? best = _progress.Find(_levels[_current])?.Time;
        if (level.Medals?.Next(best) is { } goal) DrawMedalTime(goal.Medal, FormatTime(goal.Time), 70);
        else if (best is not null) Ui.Text($"Best {FormatTime(best.Value)}", Ui.Center.X, 59, 22, Palette.Muted, 0.5f);

        if (level.NitroPickups.Count > 0) DrawNitroGauge(Ui.Width - 368, 18);
        if (level.Hint != "") DrawHint(level.Hint, 21);
        if (_progress.Settings.Controls) DrawChoice();
        if (_progress.Settings.Controls && !_panel.Visible) DrawControls(input);
        if (_flash > 0) Ui.Shapes.Flash(new Rectangle(0, 0, Ui.Width, Ui.Height), Palette.Hazard, 0.26f * _flash / FlashSeconds);
        _panel.Draw(Ui, _tuning);

        if (Ui.Button("Pause", PauseButton) || input.Back || input.Pause) Pause();
    }

    /// <summary>
    /// The keys, in the empty strip between the edge of the window and the fence. The strip gets narrower further down, so
    /// the longest lines come first. Swing and nitro light up while they are held.
    /// </summary>
    private void DrawControls(FrameInput input)
    {
        const float left = 24, text = left + 36, keyHeight = 26, apart = 36;
        float y = 112;
        Ui.Shapes.Plate(new Rectangle(-60, y - 50, 270, 5 * apart + 80), 0.5f);

        DrawMouse(new Vector2(left + 13, y + 13), rightButton: false, input.Down ? Palette.Anchor : Palette.Muted, input.Down ? Palette.Anchor : Palette.Text, input.Down ? 0.8f : 0f);
        Label("Swing", text, input.Down);
        // Like the gauge, only where there is nitro. Elsewhere the button does nothing.
        if (_world.Level.NitroPickups.Count > 0)
        {
            DrawMouse(new Vector2(left + 13, y + 13), rightButton: true, input.Nitro ? Palette.Anchor : Palette.Muted, input.Nitro ? Palette.Anchor : Palette.Text, input.Nitro ? 0.8f : 0f);
            Key("Space", text, 54, input.Nitro);
            Label("Nitro", text + 64, input.Nitro);
        }
        Key("R", left, 26, false);
        Label("Restart", text, false);
        Key("P", left, 26, false); // Esc pauses too, but in a browser it also leaves full screen
        Label("Pause", text, false);
        Key("F", left, 26, false);
        Label("Full screen", text, false);

        void Key(string name, float x, float width, bool held)
        {
            Ui.Shapes.Glass(new Rectangle(x, y, width, keyHeight), Palette.Muted, held ? 0.5f : 0f, 6);
            Ui.Text(name, x + width / 2, y + keyHeight / 2 - 8, 16, held ? Palette.Anchor : Palette.Text, 0.5f);
        }

        // Ends the line.
        void Label(string text, float x, bool held)
        {
            Ui.Text(text, x, y + keyHeight / 2 - 9, 18, held ? Palette.Anchor : Palette.Muted);
            y += apart;
        }
    }

    /// <summary>
    /// With several magnets in reach, a mouse above each one says that it can be clicked. It is bright on the one nearest to
    /// the cursor, which a click would grab. With only one there is nothing to choose, wherever the click goes.
    /// </summary>
    private void DrawChoice()
    {
        bool choice = _target is not null && Enumerable.Range(0, _world.Level.Anchors.Count).Count(_world.IsInRange) > 1;
        float opacity = Ui.Shapes.Opacity, units = Ui.Width / Raylib.GetScreenWidth();
        for (int i = 0; i < _world.Level.Anchors.Count; i++)
        {
            bool shown = choice && i != _world.Attached && _world.IsInRange(i), chosen = i == _target;
            Ui.Shapes.Opacity = opacity * Ui.Approach($"choice {_current} {i}", !shown ? 0f : chosen ? 1f : 0.85f, 25f);
            Color color = !chosen ? Palette.Muted : _world.Level.Anchors[i].Repels ? Palette.Repeller : Palette.Anchor;
            // Up to the right, because coins and nitro on the ring are usually straight above or beside the magnet.
            DrawMouse(Renderer.ToScreen(_world.DrawAnchorPosition(i) + new Vector2(1.25f, 1.25f)) * units, rightButton: false, color, color, chosen ? 0.8f : 0f);
        }
        Ui.Shapes.Opacity = opacity;
    }

    /// <param name="button">Colour of the mouse button to press.</param>
    private void DrawMouse(Vector2 center, bool rightButton, Color edge, Color button, float glow)
    {
        var body = new Rectangle(center.X - 11, center.Y - 13, 22, 26);
        Ui.Shapes.Solid(body, edge, 10, glow);
        Ui.Shapes.Solid(new Rectangle(body.X + 1.5f, body.Y + 1.5f, 19, 23), new Color(20, 26, 52, 255), 8.5f);
        Ui.Shapes.Solid(new Rectangle(center.X + (rightButton ? 1 : -8), center.Y - 10, 7, 11), button, 3);
    }

    /// <summary>A line of text at the bottom, readable whatever is behind it.</summary>
    private void DrawHint(string text, float size)
    {
        float width = Ui.Measure(text, size) + 130;
        Ui.Shapes.Plate(new Rectangle(Ui.Center.X - width / 2, Ui.Height - 56, width, 46), 0.8f);
        Ui.Text(text, Ui.Center.X, Ui.Height - 33 - size / 2, size, Raylib.ColorLerp(Palette.Muted, Palette.Text, 0.35f), 0.5f);
    }

    private void Pause()
    {
        Screen = Screen.Paused;
        _keepHold = _grabbing;
    }

    /// <summary>The world and the number of the level in it, as on the level screen, with the name.</summary>
    private string LevelTitle()
    {
        LevelEntry level = _levels[_current];
        int number = _levels.Take(_current + 1).Count(l => l.World == level.World);
        return $"{level.World}-{number}  {level.Level.Name}";
    }

    /// <summary>A small medal with a text next to it, centred in the window.</summary>
    private void DrawMedalTime(Medal medal, string text, float middle)
    {
        const float radius = 11, size = 21;
        float left = Ui.Center.X - (radius * 2 + 8 + Ui.Measure(text, size)) / 2;
        Ui.Medal(medal, new Vector2(left + radius, middle), radius);
        Ui.Text(text, left + radius * 2 + 8, middle - size / 2, size, Palette.Muted);
    }

    /// <summary>A row of coins, filled for each one found. Every coin takes 2.7 times its radius.</summary>
    private void DrawCoins(float left, float middle, float radius, int found, int total)
    {
        for (int i = 0; i < total; i++)
        {
            // Swells for a moment when it is found.
            float full = Ui.Approach($"coin {i}", i < found ? 1f : 0f, i < found ? 9f : 60f);
            DrawCoin(new Vector2(left + radius + i * radius * 2.7f, middle), radius * (1f + 1.6f * full * (1f - full)), i < found);
        }
    }

    private void DrawCoin(Vector2 center, float radius, bool found)
    {
        if (found) Ui.Shapes.Coin(center, radius, Palette.Coin);
        else Ui.Shapes.Ring(center, radius, Palette.Border, 0.2f);
    }

    private void DrawNitroGauge(float x, float y)
    {
        const float width = 232;
        float left = _world.Nitro / World.NitroCapacity;
        Ui.Shapes.Plate(new Rectangle(x - 60, -70, width + 300, 165), 0.55f);
        Ui.Text("Nitro", x + 2, y - 2, 18, left > 0 ? Palette.Nitro : Palette.Muted);
        Ui.Shapes.Gauge(new Rectangle(x, y + 20, width, 15), _world.Burning ? Raylib.ColorBrightness(Palette.Nitro, 0.3f) : Palette.Nitro, left);
    }

    private void DrawPaused(FrameInput input)
    {
        Rectangle panel = DrawDialog("Paused", 400, 530);
        Ui.Text(LevelTitle(), Ui.Center.X, panel.Y + 86, 22, Palette.Muted, 0.5f);

        if (Ui.Button("Resume", Row(panel, 0), primary: true) || input.Back || input.Pause || input.Confirm) Screen = Screen.Playing;
        if (Ui.Button("Restart", Row(panel, 1))) StartLevel(_current);
        if (Ui.Button("Settings", Row(panel, 2))) Screen = Screen.Settings;
        if (Ui.Button("Levels", Row(panel, 3))) ShowMenu(Screen.LevelSelect);
        if (Ui.Button("Main menu", Row(panel, 4))) ShowMenu(Screen.Title);

        DrawHint("Hold left mouse: swing     Hold right mouse or Space: nitro     R: restart     Esc or P: pause     F: full screen", 19);
    }

    private void DrawSettings(FrameInput input)
    {
        Settings settings = _progress.Settings;
        Rectangle panel = DrawDialog("Settings", 600, 574);
        panel.Y -= 10; // no line below the title here
        Rectangle Half(int row, int column)
        {
            Rectangle whole = Row(panel, row);
            return whole with { X = whole.X + column * (whole.Width / 2 + 7), Width = whole.Width / 2 - 7 };
        }

        float music = Ui.Slider("Music", Row(panel, 0), settings.MusicVolume);
        float effects = Ui.Slider("Effects", Row(panel, 1), settings.EffectsVolume);
        bool differentEffects = effects != settings.EffectsVolume;
        _settingsChanged |= differentEffects || music != settings.MusicVolume;
        settings.MusicVolume = music;
        settings.EffectsVolume = effects;
        if (differentEffects) _sounds?.PlayNote("coin", 0); // to hear how loud it is now

        settings.Ghost = Switch("Ghost", Half(2, 0), settings.Ghost);
        settings.ScreenShake = Switch("Screen shake", Half(2, 1), settings.ScreenShake);
        settings.Glow = Switch("Glow", Half(3, 0), settings.Glow);
        Quality quality = settings.Quality ?? _platform.DefaultQuality;
        if (Ui.Button($"Graphics: {quality}", Half(3, 1)))
        {
            settings.Quality = quality == Quality.High ? Quality.Low : quality + 1;
            _settingsChanged = true;
        }
        settings.Controls = Switch("Show controls", Half(4, 0), settings.Controls);
        if (Ui.Button("Full screen", Half(4, 1))) _platform.ToggleFullScreen();
        ApplySettings();

        // Not while dragging, which would write a file for every step of the slider.
        if (_settingsChanged && !input.Down)
        {
            _settingsChanged = false;
            Save();
        }
        if (Ui.Button("Back", Row(panel, 5), primary: true) || input.Back || input.Pause || input.Confirm)
            Screen = InLevel ? Screen.Paused : Screen.Title;

        bool Switch(string label, Rectangle area, bool on)
        {
            bool now = Ui.Toggle(label, area, on);
            _settingsChanged |= now != on;
            return now;
        }
    }

    private void ApplySettings()
    {
        Renderer.Quality = _progress.Settings.Quality ?? _platform.DefaultQuality;
        Renderer.GlowEnabled = _progress.Settings.Glow;
        Renderer.Effects.ShakeEnabled = _progress.Settings.ScreenShake;
    }

    /// <summary>The time counts up, the medal lands, and the coins pop in. All buttons work from the start.</summary>
    private void DrawComplete(FrameInput input)
    {
        bool last = _current == _levels.Count - 1;
        Rectangle panel = DrawDialog(last ? "Final level complete" : "Level complete", 480, 562);
        float x = Ui.Center.X;

        int time = _world.Hundredths;
        float counted = 1f - MathF.Pow(1f - Moment(0.05f, 0.5f), 3f);
        Ui.Shapes.Light(new Vector2(x, panel.Y + 120), new Vector2(190, 60), Palette.Exit, 0.3f);
        Ui.Clock(FormatTime((int)(time * counted)), x, panel.Y + 84, 68, Palette.Text);
        if (_tuned) Ui.Text("Physics were changed, so this run is not saved", x, panel.Y + 158, 20, Palette.Muted, 0.5f);
        else if (_saveFailed) Ui.Text("This could not be saved", x, panel.Y + 156, 22, Palette.Hazard, 0.5f);
        else if (_previousBest is not { } before) Ui.Text("First recorded time", x, panel.Y + 156, 22, Palette.Muted, 0.5f);
        else Ui.Text($"{FormatDifference(time - before)} against your best", x, panel.Y + 156, 22,
            time < before ? Palette.Nitro : time > before ? Palette.Hazard : Palette.Muted, 0.5f);

        if (_world.Level.Medals is { } medals)
        {
            Medal earned = _tuned ? Medal.None : medals.Earned(time);
            // Falls towards its place and lands with a flash.
            float landed = Moment(0.42f, 0.18f), flash = landed < 1f ? 0f : 1f - Moment(0.6f, 0.5f);
            var center = new Vector2(x, panel.Y + 228);
            if (earned != Medal.None && landed == 1f) Ui.Shapes.Rays(center, 130 + 50 * flash, MedalColor(earned), 0.45f + 0.55f * flash);
            if (landed > 0f) Ui.Medal(earned, center, 34 * (1f + 1.2f * (1f - landed) * (1f - landed)));
            Ui.Text(earned == Medal.None ? "No medal" : $"{earned} medal", x, panel.Y + 270, 24, Palette.Text, 0.5f);
            // From the best run and not this one, so it is always something the player doesn't have yet.
            string next = medals.Next(_progress.Find(_levels[_current])?.Time) is { } goal
                ? $"Next: {goal.Medal} at {FormatTime(goal.Time)}"
                : "You have every medal of this level";
            Ui.Text(next, x, panel.Y + 302, 19, Palette.Muted, 0.5f);
        }

        const float coinRadius = 15;
        int total = _world.Level.Coins.Count;
        for (int i = 0; i < total; i++)
        {
            float popped = Moment(0.65f + 0.12f * i, 0.22f);
            bool found = i < _world.CoinsCollected && popped > 0f;
            float size = found ? coinRadius * (0.4f + 0.6f * popped + 1.1f * popped * (1f - popped)) : coinRadius;
            DrawCoin(new Vector2(x + (i - (total - 1) / 2f) * coinRadius * 2.8f, panel.Y + 354), size, found);
        }

        bool hasNext = !last && _progress.IsUnlocked(_levels, _current + 1);
        var top = new Rectangle(panel.X + 40, panel.Y + 392, panel.Width - 80, 60);
        var retry = new Rectangle(top.X, top.Y + 74, top.Width / 2 - 7, 60);
        var levels = retry with { X = x + 7 };
        if (hasNext && (Ui.Button("Next level", top, primary: true) || input.Confirm)) StartLevel(_current + 1);
        else if (Ui.Button("Retry", hasNext ? retry : top)) StartLevel(_current);
        else if (Ui.Button("Levels", hasNext ? levels : levels with { X = top.X, Width = top.Width }, primary: !hasNext) || input.Back)
            ShowMenu(Screen.LevelSelect);

        float Moment(float start, float length) => Math.Clamp((_shown - start) / length, 0f, 1f);
    }

    private Rectangle DrawDialog(string title, float width, float height)
    {
        Ui.Dim(0.55f);
        var area = new Rectangle(Ui.Center.X - width / 2, Ui.Center.Y - height / 2, width, height);
        Ui.Panel(area);
        Ui.Text(title, Ui.Center.X, area.Y + 30, 42, Palette.Text, 0.5f);
        Ui.Shapes.Light(new Vector2(Ui.Center.X, area.Y), new Vector2(width * 0.45f, 3), Palette.Text, 1f); // a glint on the edge
        return area;
    }

    private static Rectangle Row(Rectangle panel, int row) => new(panel.X + 40, panel.Y + 130 + row * 74, panel.Width - 80, 60);

    /// <summary>The colour of a world's light, pale enough to have dark text on it.</summary>
    private static Color WorldColor(int world) => Raylib.ColorBrightness(Theme.For(world).Border, 0.25f);

    private static Color MedalColor(Medal medal) => medal switch
    {
        Medal.Bronze => Palette.Bronze,
        Medal.Silver => Palette.Silver,
        Medal.Gold => Palette.Gold,
        _ => Palette.Text,
    };

    private static string FormatTime(int hundredths) => $"{hundredths / 6000}:{hundredths / 100 % 60:00}.{hundredths % 100:00}";

    private static string FormatDifference(int hundredths) =>
        $"{(hundredths < 0 ? "-" : "+")}{Math.Abs(hundredths) / 100}.{Math.Abs(hundredths) % 100:00}";
}
