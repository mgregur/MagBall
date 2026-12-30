using System.Numerics;
using MagBall.Core;
using MagBall.Game;
using Raylib_cs;

namespace MagBall.Desktop;

/// <summary>A scripted run through every screen, which saves screenshots and fails if something doesn't respond.</summary>
public static class Check
{
    private const float FrameSeconds = 1f / 60f;

    public static void Run(App app, IReadOnlyList<LevelEntry> levels, Platform platform, string output)
    {
        // Everything plays as usual, but nobody has to listen to it.
        app.EnableSound();
        Raylib.SetMasterVolume(0f);
        Wait(30);
        Wait(90);
        Save("title");

        Click("Settings");
        Expect(Screen.Settings);
        Vector2 effects = app.Ui.FindButton("Effects");
        app.Frame(new FrameInput(effects, Pressed: true, Down: true), FrameSeconds);
        app.Frame(new FrameInput(effects - new Vector2(100, 0), Down: true), FrameSeconds);
        app.Frame(new FrameInput(effects - new Vector2(100, 0)), FrameSeconds);
        Settings saved = Progress.Load(new FileStorage(output)).Settings;
        if (saved.EffectsVolume is < 0.2f or > 0.45f || saved.MusicVolume != new Settings().MusicVolume)
            throw new InvalidOperationException($"Dragging the slider saved an effects volume of {saved.EffectsVolume}.");
        Wait(20);
        Save("settings");
        // Every step has to be saved, and three of them lead back to the first.
        string start = $"Graphics: {platform.DefaultQuality}";
        for (int i = 0; i < 3; i++)
        {
            Quality quality = Enum.GetValues<Quality>().Single(q => HasButton($"Graphics: {q}"));
            Click($"Graphics: {quality}");
            Quality? stored = Progress.Load(new FileStorage(output)).Settings.Quality;
            if (stored is null || stored == quality || app.Renderer.Quality != stored) throw new InvalidOperationException($"Changing the graphics from {quality} saved {stored}.");
            Wait(1);
            Save($"settings-graphics-{stored}");
        }
        if (!HasButton(start)) throw new InvalidOperationException("The graphics setting did not go round.");
        Click("Back");
        Expect(Screen.Title);

        Click("Levels");
        Expect(Screen.LevelSelect);
        Wait(20);
        Save("levels-locked");
        app.Frame(new FrameInput(new Vector2(640, 250), Pressed: true, Down: true), FrameSeconds);
        Expect(Screen.LevelSelect); // the third level is locked, so clicking it does nothing
        Click("Back");
        Click("Play");
        Expect(Screen.Playing);
        Wait(20);
        Save("level-start");

        Click("Pause");
        Expect(Screen.Paused);
        Wait(20);
        Save("paused");
        Click("Resume");
        Expect(Screen.Playing);

        // Play the first level for real: swing around the anchor, then let go towards the exit.
        const int hold = 60;
        Vector2 anchor = app.Renderer.ToScreen(levels[0].Level.Anchors[0].Center);
        for (int i = 0; i < hold; i++)
        {
            app.Frame(new FrameInput(anchor, Pressed: i == 0, Down: true), FrameSeconds);
            if (i == hold / 2) Save("swinging");
        }

        // Pausing must not make the ball let go, even though the mouse is needed for the menu.
        app.Frame(new FrameInput(anchor, Down: true, Back: true), 0f);
        app.Frame(new FrameInput(anchor), FrameSeconds);
        Click("Resume");
        if (app.World.Attached is null) throw new InvalidOperationException("Pausing let go of the anchor.");
        app.Frame(new FrameInput(anchor, Pressed: true, Down: true), 0f);
        for (int i = 0; i < 600 && app.Screen == Screen.Playing; i++)
        {
            // Pausing shifted the timing by a frame, so look for the right moment to let go again.
            bool letGo = app.World.Attached is null || WinsIfReleased(app.World, withCoins: true);
            app.Frame(new FrameInput(anchor, Down: !letGo), FrameSeconds);
        }
        Expect(Screen.Complete);
        Wait(20);
        Save("complete-early");
        Wait(70);
        Save("complete");
        int first = app.World.Hundredths;
        if (app.Ghost is not null) throw new InvalidOperationException("There was a ghost before the first finished run.");

        // The restart key works at once, also here, and a button that is still held doesn't start the next attempt.
        app.Frame(new FrameInput(anchor, Down: true, Restart: true), FrameSeconds);
        Expect(Screen.Playing);
        if (app.World.Status != Status.Ready || app.World.Time != 0) throw new InvalidOperationException("The restart took more than a frame.");
        if (app.Ghost is null) throw new InvalidOperationException("The first run left no ghost.");

        // Beat the ghost by letting go at the first chance, then lose to the new one by circling for longer.
        PlayAgain(waitSeconds: 0f, "ghost");
        int second = app.World.Hundredths;
        if (second >= first) throw new InvalidOperationException("The second run was not faster.");
        Save("complete-faster");
        app.Frame(new FrameInput(anchor, Restart: true), FrameSeconds);
        PlayAgain(waitSeconds: 2.5f, "ghost-ahead");
        Save("complete-slower");

        app.Frame(new FrameInput(anchor, Restart: true), FrameSeconds);
        app.Frame(new FrameInput(anchor, Pause: true), FrameSeconds);
        Expect(Screen.Paused);
        Wait(2);
        Click("Settings");
        Wait(1);
        Click("Ghost: on");
        if (app.Ghost is not null) throw new InvalidOperationException("The ghost can't be switched off.");
        Wait(1);
        Click("Ghost: off");
        Wait(1);
        Click("Glow: on");
        Wait(20);
        Save("settings-no-glow");
        Click("Glow: off");
        Wait(1);
        Click("Show controls: on");
        if (Progress.Load(new FileStorage(output)).Settings.Controls) throw new InvalidOperationException("Hiding the controls was not saved.");
        Wait(1);
        Click("Back");
        Expect(Screen.Paused);
        if (app.Ghost?.PositionAt(second * 1.2f - 2) is null || app.Ghost.PositionAt(second * 1.2f + 8) is not null)
            throw new InvalidOperationException("The ghost is not the best run.");
        app.Frame(new FrameInput(anchor, Restart: true), FrameSeconds);
        Expect(Screen.Playing);
        PlayAgain(waitSeconds: 0f, "controls-hidden");

        app.Frame(new FrameInput(anchor, Restart: true), FrameSeconds);
        app.Frame(new FrameInput(anchor, Pause: true), FrameSeconds);
        Wait(1);
        Click("Settings");
        Wait(1);
        Click("Show controls: off");
        Click("Back");
        Click("Resume");
        PlayAgain(waitSeconds: 0f, null);

        Click("Next level");
        Expect(Screen.Playing);
        // Like switching to another window.
        app.Frame(new FrameInput(anchor, Focused: false), FrameSeconds);
        Expect(Screen.Paused);
        Wait(1);
        Click("Resume");

        // Lose on purpose. The next attempt has to be ready while the explosion still flies.
        Vector2 nextAnchor = app.Renderer.ToScreen(app.World.AnchorPosition(0));
        app.Frame(new FrameInput(nextAnchor, Pressed: true, Down: true), FrameSeconds);
        for (int i = 0; i < 600 && app.World.Status == Status.Playing; i++)
            app.Frame(new FrameInput(nextAnchor, Down: app.World.Attached is not null && !HitsMineIfReleased(app.World)), FrameSeconds);
        if (app.World.Status != Status.Ready || app.World.Time != 0) throw new InvalidOperationException("Losing didn't start the next attempt.");
        for (int i = 0; i < 7; i++) app.Frame(new FrameInput(nextAnchor), FrameSeconds);
        Save("lost");
        app.Frame(new FrameInput(anchor, Back: true), FrameSeconds);
        Wait(2);
        Click("Levels");
        Wait(20);
        Save("levels-unlocked");
        app.Frame(new FrameInput(default, Back: true), FrameSeconds);
        Expect(Screen.Title);
        Wait(20);
        Save("title-continue");

        for (int i = 0; i < levels.Count; i++)
        {
            app.StartLevel(i);
            Wait(14);
            Save($"level-{levels[i].Id}");
        }
        app.Frame(new FrameInput(default, ToggleTuning: true), FrameSeconds);
        Wait(20);
        Save("sliders");
        app.Frame(new FrameInput(default, ToggleTuning: true), FrameSeconds);

        // A repeller lets go by itself at the edge of its range. The button is still down, but that must not grab the
        // next anchor before it is pressed again.
        app.StartLevel(LevelIndex("w2-01"));
        Vector2 repeller = app.Renderer.ToScreen(app.World.AnchorPosition(1));
        for (int i = 0; i == 0 || app.World.Attached is not null; i++)
        {
            app.Frame(new FrameInput(repeller, Pressed: i == 0, Down: true), FrameSeconds);
            if (i == 20) Save("repelling");
        }
        for (int i = 0; i < 30; i++) app.Frame(new FrameInput(repeller, Down: true), FrameSeconds);
        if (app.World.Status != Status.Playing || app.World.FindTarget(default) is null) throw new InvalidOperationException("There is no anchor to test with.");
        if (app.World.Attached is not null) throw new InvalidOperationException("Holding the button after a repeller grabbed the next anchor.");
        app.Frame(new FrameInput(repeller, Pressed: true, Down: true), FrameSeconds);
        if (app.World.Attached is null) throw new InvalidOperationException("Pressing again didn't grab the next anchor.");

        // Through a portal, to see that nothing is drawn between its two ends.
        app.StartLevel(LevelIndex("w3-04"));
        anchor = app.Renderer.ToScreen(app.World.AnchorPosition(0));
        for (int i = 0; app.World.Jumps == 0 && i < 600; i++)
            app.Frame(new FrameInput(anchor, Pressed: i == 0, Down: app.World.Attached is null ? i == 0 : !JumpsIfReleased(app.World)), FrameSeconds);
        if (app.World.Jumps == 0) throw new InvalidOperationException("The portal was missed.");
        Wait(12);
        Save("portal");

        // Nitro and glass.
        app.StartLevel(LevelIndex("w2-08"));
        anchor = app.Renderer.ToScreen(app.World.AnchorPosition(2));
        for (int i = 0; i < 200 && !app.World.IsBroken(0); i++)
        {
            app.Frame(new FrameInput(anchor, Pressed: i == 0, Down: app.World.Attached is not null || i == 0, Nitro: true), FrameSeconds);
            if (app.World.Position.X > 1.3f && app.World.Position.X < 1.6f) Save("nitro");
        }
        if (!app.World.IsBroken(0)) throw new InvalidOperationException("The glass held.");
        Wait(5);
        Save("glass");

        app = CreateAdvancedGame(levels, platform);
        Wait(30);
        Save("title-advanced");
        Click("Levels");
        Wait(20);
        Save("worlds-2"); // where the player got to
        for (int i = 0; i < 20; i++) app.Frame(new FrameInput(new Vector2(420, 280)), FrameSeconds);
        Save("worlds-2-hover");
        Click("Orbit");
        Wait(20);
        Save("worlds-1");
        Click("Warp");
        Wait(20);
        Save("worlds-3");
        app.StartLevel(2);
        Wait(20);
        Save("goal-silver");
        app.StartLevel(1);
        Wait(20);
        Save("goal-gold");
        app.StartLevel(0);
        Wait(20);
        Save("goal-none");
        app.Unload();
        Console.WriteLine($"All screens responded as expected. Drawn by {GraphicsCard.Name}.");

        void PlayAgain(float waitSeconds, string? picture)
        {
            for (int i = 0; i < 900 && app.Screen == Screen.Playing; i++)
            {
                bool letGo = i > 0 && (app.World.Attached is null || (app.World.Time > waitSeconds && WinsIfReleased(app.World, withCoins: false)));
                app.Frame(new FrameInput(anchor, Pressed: i == 0, Down: !letGo), FrameSeconds);
                if (i == 66 && picture is not null) Save(picture); // both runs have let go differently by now
            }
            Expect(Screen.Complete);
            Wait(90); // until the medal and the coins have landed
        }

        int LevelIndex(string start) => levels.TakeWhile(l => !l.Id.StartsWith(start)).Count();

        void Wait(int frames)
        {
            for (int i = 0; i < frames; i++) app.Frame(new FrameInput(new Vector2(640, 400)), FrameSeconds);
        }

        void Click(string label)
        {
            Vector2 mouse = app.Ui.FindButton(label);
            app.Frame(new FrameInput(mouse, Pressed: true, Down: true), FrameSeconds);
            app.Frame(new FrameInput(mouse), FrameSeconds);
        }

        bool HasButton(string label)
        {
            try { return app.Ui.FindButton(label) != default; }
            catch (KeyNotFoundException) { return false; }
        }

        void Expect(Screen screen)
        {
            if (app.Screen != screen) throw new InvalidOperationException($"Expected {screen}, but the game shows {app.Screen}.");
        }

        void Save(string name)
        {
            Image image = Raylib.LoadImageFromScreen();
            Raylib.ExportImage(image, Path.Combine(output, name + ".png"));
            Raylib.UnloadImage(image);
        }
    }

    /// <summary>Halfway through the second world with all kinds of results, for the level screen.</summary>
    private static App CreateAdvancedGame(IReadOnlyList<LevelEntry> levels, Platform platform)
    {
        Progress progress = Progress.Load(new MemoryStorage());
        for (int i = 0; i < 14; i++)
        {
            Medals medals = levels[i].Level.Medals!;
            int[] times = [medals.Gold, medals.Silver, medals.Bronze, medals.Bronze + 100];
            if (i != 12) progress.Record(levels[i], times[i % times.Length], allCoins: i % 3 == 0, new Ghost());
        }
        return new App(levels, progress, platform);
    }

    private static bool HitsMineIfReleased(World world)
    {
        World trial = world.Clone();
        trial.Release();
        for (int i = 0; i < 300 && trial.Status == Status.Playing; i++) trial.Advance(FrameSeconds);
        return trial.Status == Status.Lost && Math.Abs(trial.Position.X) < trial.Level.HalfSize.X - 1 && Math.Abs(trial.Position.Y) < trial.Level.HalfSize.Y - 1;
    }

    private static bool JumpsIfReleased(World world)
    {
        World trial = world.Clone();
        trial.Release();
        for (int i = 0; i < 300 && trial.Status == Status.Playing && trial.Jumps == 0; i++) trial.Advance(FrameSeconds);
        return trial.Jumps > 0;
    }

    private static bool WinsIfReleased(World world, bool withCoins)
    {
        World trial = world.Clone();
        trial.Release();
        for (int i = 0; i < 600 && trial.Status == Status.Playing; i++) trial.Advance(FrameSeconds);
        return trial.Status == Status.Won && (!withCoins || trial.CoinsCollected == trial.Level.Coins.Count);
    }
}
