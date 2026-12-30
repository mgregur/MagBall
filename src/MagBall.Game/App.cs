using System.Numerics;
using MagBall.Core;
using Raylib_cs;

namespace MagBall.Game;

public enum Screen { Title, LevelSelect, Playing, Paused, Complete, Settings }

/// <summary>Moves between the screens and runs the level being played.</summary>
public sealed partial class App
{
    private const float FlashSeconds = 0.35f;
    private const float ArriveSeconds = 0.2f;

    /// <summary>What moves behind the menus: a ball that circles forever.</summary>
    private static readonly Level MenuLevel = new(new(4, 0), Vector2.Zero, new(15, 9), [new Vector2(7.5f, -0.5f)])
    {
        Coins = [new(3, 6), new(12.5f, 4)],
        NitroPickups = [new(12, -5.5f)],
    };

    private readonly IReadOnlyList<LevelEntry> _levels;
    private readonly Progress _progress;
    private readonly Platform _platform;
    private readonly Tuning _tuning = new();
    private readonly TuningPanel _panel = new();
    private readonly Feedback _feedback;
    private readonly Logo _logo;
    private Sounds? _sounds;
    private World _world;
    private int _current;
    private int _tab; // the world shown on the level screen, counted from 1
    private Ghost? _ghost;
    private bool _grabbing;
    private bool _keepHold; // paused while swinging: stay attached until the next click
    private bool _tuned; // the physics were changed during this attempt, so its time doesn't count
    private int? _previousBest; // before the run that was just finished
    private bool _saveFailed;
    private bool _settingsChanged;
    private float _flash;
    private float _shown; // seconds since the current screen appeared
    private float _time; // since the game was opened, for things that always move

    public App(IReadOnlyList<LevelEntry> levels, Progress progress, Platform platform)
    {
        _levels = levels;
        _progress = progress;
        _platform = platform;
        Ui = new Ui(platform.Assets) { Clicked = () => _sounds?.Play("button") };
        _logo = new Logo(platform.Assets);
        _feedback = new Feedback(Renderer.Effects);
        ApplySettings();
        _current = Math.Max(0, NextUnfinished());
        _world = ShowMenu(Screen.Title);
    }

    public Ui Ui { get; }
    public Renderer Renderer { get; } = new();
    public Screen Screen
    {
        get;
        private set
        {
            if (field != value) _shown = 0f;
            field = value;
        }
    }
    public World World => _world;

    /// <summary>The run flying along, or null if there is none or the player has switched it off.</summary>
    public Ghost? Ghost => _progress.Settings.Ghost ? _ghost : null;

    public bool Running { get; private set; } = true;

    private Rectangle PauseButton => new(Ui.Width - 116, 18, 96, 38);

    /// <summary>The game is silent until this is called, because browsers don't allow sound before the first click.</summary>
    public void EnableSound() => _feedback.Sounds = _sounds = new Sounds(_platform.Assets, _progress.Settings);

    public void StartLevel(int index)
    {
        _current = index;
        _world = new World(_levels[index].Level, _tuning);
        _ghost = Ghost.FromText(_progress.Find(_levels[index])?.Ghost);
        Screen = Screen.Playing;
        _flash = 0f;
        Restart();
    }

    public void Frame(FrameInput input, float seconds)
    {
        Ui.Update(input, seconds);
        if (input.FullScreen) _platform.ToggleFullScreen();
        if (!input.Focused && Screen == Screen.Playing) Pause();
        // Before everything else, so the new attempt already runs in the frame the key is pressed.
        if (input.Restart && Screen is Screen.Playing or Screen.Paused or Screen.Complete) StartLevel(_current);

        // Pausing freezes the camera and the item animations along with the ball.
        bool frozen = Screen == Screen.Paused || (Screen == Screen.Settings && InLevel);
        Renderer.Update(_world, frozen ? 0f : seconds);

        int? target = null;
        if (Screen == Screen.Playing) target = Play(input, seconds);
        else if (!InLevel) _world.Advance(seconds);
        _sounds?.ChooseMusic(InLevel ? $"world{_levels[_current].World}" : "menu");
        _sounds?.Update(seconds, Screen == Screen.Playing && _world.Burning, silent: !input.Focused);

        _shown += seconds;
        _time = (_time + seconds) % 1000f; // small numbers, so that shaders stay precise
        // Here and not where the world changes, because painting a new sky can't be done in the middle of a picture.
        Renderer.Show(InLevel ? _levels[_current].World : _tab);

        Raylib.BeginDrawing();
        Raylib.ClearBackground(Palette.Background);
        Renderer.Draw(_world, target, recordTrail: !frozen && Screen != Screen.Complete, InLevel ? Ghost : null);
        float left = 1f - Math.Clamp(_shown / ArriveSeconds, 0f, 1f);
        Ui.Begin(arrived: 1f - left * left);
        switch (Screen)
        {
            case Screen.Title: DrawTitle(); break;
            case Screen.LevelSelect: DrawLevelSelect(input); break;
            case Screen.Playing: DrawHud(input); break;
            case Screen.Paused: DrawPaused(input); break;
            case Screen.Complete: DrawComplete(input); break;
            case Screen.Settings: DrawSettings(input); break;
        }
        Ui.End();
        Raylib.EndDrawing();
    }

    public void Unload()
    {
        _sounds?.Unload();
        Renderer.Unload();
        _logo.Unload();
        Ui.Unload();
    }

    /// <summary>Whether a level is on the screen, and not the ball that circles behind the menus.</summary>
    private bool InLevel => _world.Level != MenuLevel;

    /// <summary>Runs the level for one frame. Returns the anchor to highlight.</summary>
    private int? Play(FrameInput input, float seconds)
    {
        if (_platform.Sliders) _panel.Update(input, Ui, _tuning);
        _tuned |= TuningPanel.IsChanged(_tuning);
        _flash = MathF.Max(0f, _flash - seconds);

        if (input.Pressed && !_panel.Covers(Ui) && !Ui.Contains(PauseButton))
        {
            _grabbing = true;
            _keepHold = false;
        }
        if (!input.Down && !_keepHold) _grabbing = false;

        Vector2 cursor = Renderer.ToWorld(input.Mouse);
        // While the button stays down, keep trying: an anchor may come into range a moment later.
        if (_grabbing) _world.TryAttach(cursor);
        else _world.Release();

        int? held = _world.Attached;
        _world.NitroHeld = input.Nitro;
        _world.Advance(seconds);
        // The world let go by itself, at a portal or a repeller. Grabbing something else takes a new click.
        if (held is not null && _world.Attached is null) _grabbing = _keepHold = false;
        _feedback.Watch(_world);

        if (_world.Status == Status.Lost)
        {
            Restart();
            _flash = FlashSeconds;
        }
        else if (_world.Status == Status.Won)
        {
            FinishLevel();
        }
        return _world.Attached ?? _world.FindTarget(cursor);
    }

    private void Restart()
    {
        _world.Reset();
        _world.Recording = new Ghost();
        _feedback.Restart(_world);
        Renderer.ClearTrail();
        _grabbing = false; // a button still held from the last try must not launch the next one
        _keepHold = false;
        _tuned = false;
    }

    private void FinishLevel()
    {
        LevelEntry level = _levels[_current];
        Screen = Screen.Complete;
        _world.Release();
        _previousBest = _progress.Find(level)?.Time;
        _saveFailed = false;
        if (_tuned) return;

        _sounds?.PlayLater(level.Level.Medals?.Earned(_world.Hundredths) ?? Medal.None);
        bool allCoins = _world.CoinsCollected == level.Level.Coins.Count;
        if (_progress.Record(level, _world.Hundredths, allCoins, _world.Recording!)) Save();
    }

    private void Save()
    {
        try
        {
            _progress.Save();
        }
        catch (IOException)
        {
            _saveFailed = true; // everything still counts until the game is closed
        }
    }

    /// <summary>The first level that still has to be finished, or -1.</summary>
    private int NextUnfinished() =>
        Enumerable.Range(0, _levels.Count).FirstOrDefault(i => !_progress.IsFinished(_levels[i]), -1);

    private World ShowMenu(Screen screen)
    {
        Screen = screen;
        _tab = _levels[_current].World;
        if (_world?.Level == MenuLevel) return _world;

        _world = new World(MenuLevel, new Tuning());
        _world.TryAttach(MenuLevel.Anchors[0].Center);
        Renderer.ClearTrail();
        return _world;
    }
}
