using System.Numerics;
using System.Reflection;
using MagBall.Core;
using MagBall.Desktop;

namespace MagBall.Tests;

public sealed class ProgressTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("magball-test").FullName;
    private readonly FileStorage _storage;

    public ProgressTests() => _storage = new FileStorage(Path.Combine(_folder, "sub"));

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static readonly Level Plain = new(default, default, new(15, 9), [Vector2.Zero]) { Medals = new(1000, 800, 600) };

    private static LevelEntry Entry(string id) => new(id, Plain);

    private static Ghost Run(float x)
    {
        var ghost = new Ghost();
        ghost.Add(new(x, 0));
        ghost.Add(new(x, 0));
        return ghost;
    }

    [Fact]
    public void Best_run_and_coin_badge_are_kept_separately_and_survive_a_reload()
    {
        LevelEntry level = Entry("a");
        Progress progress = Progress.Load(_storage);
        Assert.True(progress.Record(level, 1250, false, Run(1)));
        Assert.True(progress.Record(level, 2000, true, Run(2)));
        Assert.True(progress.Record(level, 1100, false, Run(3)));
        Assert.False(progress.Record(level, 1100, true, Run(4))); // the same time isn't a new best
        progress.Settings.Ghost = false;
        progress.Save();

        Progress loaded = Progress.Load(_storage);
        Assert.Equal(new Result(1100, Run(3).ToText(), true, level.Layout), loaded.Find(level));
        Assert.False(loaded.Settings.Ghost);
        Assert.True(loaded.Settings.Glow);
    }

    [Fact]
    public void Changed_level_drops_time_medal_and_ghost_but_keeps_the_rest()
    {
        LevelEntry old = Entry("a");
        Progress progress = Progress.Load(_storage);
        progress.Record(old, 400, true, Run(1));
        Assert.Equal(Medal.Gold, progress.MedalFor(old));

        var changed = new LevelEntry("a", Plain with { Exit = new(5, 0) });
        Result result = progress.Find(changed)!;
        Assert.Null(result.Time);
        Assert.Null(result.Ghost);
        Assert.True(result.Coins);
        Assert.True(progress.IsFinished(changed));
        Assert.Equal(Medal.None, progress.MedalFor(changed));

        // Any time is a new best now, and it must not cost the coin badge.
        Assert.True(progress.Record(changed, 9999, false, Run(2)));
        Assert.Equal(new Result(9999, Run(2).ToText(), true, changed.Layout), progress.Find(changed));
    }

    /// <summary>Fails when a new kind of thing is added to levels or the physics but not to the fingerprint.</summary>
    [Fact]
    public void Everything_that_affects_the_time_changes_the_fingerprint()
    {
        var tuning = new Tuning();
        string normal = Fingerprint.Of(Plain, tuning);
        Level repelling = Plain with { Anchors = [new Anchor(Vector2.Zero, Repels: true)] };
        foreach (FieldInfo field in typeof(Tuning).GetFields(BindingFlags.Public | BindingFlags.Instance))
        {
            var changed = new Tuning();
            field.SetValue(changed, (float)field.GetValue(changed)! + 0.01f);
            Assert.True(Fingerprint.Of(repelling, tuning) != Fingerprint.Of(repelling, changed), field.Name);
        }

        string[] harmless = [nameof(Level.Name), nameof(Level.Hint), nameof(Level.Coins), nameof(Level.Medals)];
        foreach (PropertyInfo property in typeof(Level).GetProperties().Where(p => p.CanWrite))
        {
            Level changed = Plain with { }; // a copy, whose properties can be set through reflection
            property.SetValue(changed, property.PropertyType switch
            {
                var t when t == typeof(string) => "x",
                var t when t == typeof(Vector2) || t == typeof(Vector2?) => new Vector2(3, 4),
                var t when t == typeof(IReadOnlyList<Vector2>) => new Vector2[] { new(3, 4) },
                var t when t == typeof(IReadOnlyList<Wall>) => new Wall[] { new(new(3, 4), new(1, 1)) },
                var t when t == typeof(IReadOnlyList<Hazard>) => new Hazard[] { new(new(3, 4), 1) },
                var t when t == typeof(IReadOnlyList<Anchor>) => new Anchor[] { new(new(3, 4)) },
                var t when t == typeof(IReadOnlyList<Well>) => new Well[] { new(new(3, 4), 3, 14) },
                var t when t == typeof(IReadOnlyList<Portal>) => new Portal[] { new(new(3, 4), new(5, 6)) },
                var t when t == typeof(Medals) => null,
                _ => throw new NotSupportedException($"Teach this test about {property.Name}."),
            });
            Assert.True(harmless.Contains(property.Name) == (normal == Fingerprint.Of(changed, tuning)), property.Name);
        }

        Anchor[] kinds = [new(new(1, 2)), new(new(1, 2), new(3, 0), 5f), new(new(1, 2), new(3, 0), 6f), new(new(1, 2), Repels: true)];
        Assert.Distinct(kinds.Select(kind => Fingerprint.Of(Plain with { Anchors = [kind] }, tuning)));
    }

    /// <summary>
    /// This value was saved with the players' times when the game only had plain anchors. If it changes, every time
    /// in the first world is lost.
    /// </summary>
    [Fact]
    public void Older_levels_keep_their_fingerprint()
    {
        var level = new Level(new(-7, 0), default, new(15, 9), [new Vector2(-1, 0)])
        {
            Hazards = [new(new(6, 3), 0.9f), new(new(3, 6), 0.9f), new(new(4, -7), 0.9f)],
            Exit = new(4.5f, -1.5f),
        };
        Assert.Equal("d28e2616f05ff1a8", Fingerprint.Of(level, new Tuning()));
    }

    [Fact]
    public void A_level_opens_when_one_of_the_two_before_it_is_finished()
    {
        LevelEntry[] levels = [Entry("a"), Entry("b"), Entry("c"), Entry("d"), Entry("e")];
        Progress progress = Progress.Load(_storage);
        Assert.Equal([true, false, false, false, false], Open());
        progress.Record(levels[0], 100, false, Run(0));
        Assert.Equal([true, true, true, false, false], Open());
        progress.Record(levels[2], 100, false, Run(0)); // skipping the second level
        Assert.Equal([true, true, true, true, true], Open());

        IEnumerable<bool> Open() => levels.Select((_, i) => progress.IsUnlocked(levels, i));
    }

    [Theory]
    [InlineData("{ nope")]
    [InlineData("null")]
    [InlineData("""{"Levels":null}""")]
    [InlineData("""{"Levels":{"a":null}}""")]
    [InlineData("""{"Levels":{"a":{"Time":"fast"}}}""")]
    public void Damaged_data_is_set_aside_and_progress_starts_over(string damaged)
    {
        _storage.Save(Progress.SaveName, damaged);
        Assert.False(Progress.Load(_storage).IsFinished(Entry("a")));
        Assert.Equal(damaged, _storage.Load(Progress.SaveName + ".bad"));
    }

    [Fact]
    public void Failing_to_save_is_reported_as_an_IO_error()
    {
        // A file where the folder should be, so nothing can be written there.
        File.WriteAllText(Path.Combine(_folder, "sub"), "");
        Assert.ThrowsAny<IOException>(() => _storage.Save("a", "b"));
    }
}
