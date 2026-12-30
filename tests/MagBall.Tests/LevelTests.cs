using System.Numerics;
using MagBall.Core;
using Xunit.Abstractions;

namespace MagBall.Tests;

public class LevelTests(ITestOutputHelper output)
{
    internal static readonly IReadOnlyList<LevelEntry> Levels =
        LevelFile.LoadFolder(Path.Combine(AppContext.BaseDirectory, "levels"));

    public static TheoryData<string> Ids => [.. Levels.Select(l => l.Id)];

    [Theory]
    [MemberData(nameof(Ids))]
    public void Level_can_be_finished_and_so_can_all_its_coins(string id)
    {
        Level level = Levels.Single(l => l.Id == id).Level;
        // Reaching the exit must work with slower decisions than collecting everything on the way.
        int? quick = Solver.FindSolution(level, withAllCoins: false, moveSeconds: 0.2f);
        int? full = Solver.FindSolution(level, withAllCoins: true, moveSeconds: 0.1f);
        output.WriteLine($"{id}: exit {quick / 100f:0.00}s, all coins {full / 100f:0.00}s");
        Assert.NotNull(quick);
        Assert.NotNull(full);
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Solver_can_reach_gold(string id)
    {
        Level level = Levels.Single(l => l.Id == id).Level;
        Assert.NotNull(level.Medals);
        int? fastest = Solver.FindFastest(level, goodEnough: level.Medals.Gold);
        output.WriteLine($"{id}: solver {fastest / 100f:0.00}s, gold {level.Medals.Gold / 100f:0.00}s");
        Assert.True(fastest <= level.Medals.Gold, $"The solver needs {fastest / 100f:0.00}s.");
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Obstacles_are_in_the_way(string id)
    {
        if (id == Levels[0].Id) return; // the first level only teaches swinging
        Assert.False(Solver.OneSwingIsEnough(Levels.Single(l => l.Id == id).Level));
    }

    /// <summary>
    /// The last jump must forgive a person's timing. From a steady circle around the best placed anchor, in either
    /// direction, there has to be a long enough stretch of moments at which letting go reaches the exit.
    /// </summary>
    [Theory]
    [MemberData(nameof(Ids))]
    public void Last_jump_is_forgiving_in_both_directions(string id)
    {
        Level level = Levels.Single(l => l.Id == id).Level;
        level = level with { Walls = [.. level.Walls.Where(w => !w.Breakable)] }; // smashed on the way there
        float best = level.Anchors.Where(a => !a.Repels)
            .Max(a => MathF.Min(LongestReleaseWindow(level, a, 1), LongestReleaseWindow(level, a, -1)));
        output.WriteLine($"{id}: {best:0.00}s");
        Assert.True(best >= 0.15f, $"The best last jump only leaves {best:0.00}s.");
    }

    private static float LongestReleaseWindow(Level level, Anchor anchor, int spin)
    {
        // Start on the ring at full speed, on the side away from the exit.
        World held = Circling(level, anchor, spin, Vector2.Normalize(anchor.Center - level.Exit!.Value));
        int longest = 0, length = 0;
        while (held.Status == Status.Playing && held.Time < 12f) // long enough for drifting mines to clear the way
        {
            held.Step();
            World released = held.Clone();
            released.Release();
            while (released.Status == Status.Playing && released.Time < held.Time + 3f) released.Step();
            length = released.Status == Status.Won ? length + 1 : 0;
            longest = Math.Max(longest, length);
        }
        return longest * World.StepSeconds;
    }

    /// <summary>A ball on the ring around one anchor at full speed, which starts there after waiting for a while.</summary>
    private static World Circling(Level level, Anchor anchor, int spin, Vector2 outward, float waitSeconds = 0f)
    {
        var tuning = new Tuning();
        Vector2 along = new Vector2(-outward.Y, outward.X) * spin;
        var world = new World(level with
        {
            Start = anchor.PositionAt(waitSeconds) + outward * tuning.OrbitRadius,
            LaunchVelocity = anchor.VelocityAt(waitSeconds) + along * tuning.OrbitSpeed,
            Anchors = [anchor],
        }, tuning);
        for (int i = 0; i < waitSeconds / World.StepSeconds; i++) world.Step();
        world.TryAttach(world.AnchorPosition(0));
        return world;
    }

    /// <summary>The player must always be able to keep circling while they look for the right moment.</summary>
    [Theory]
    [MemberData(nameof(Ids))]
    public void Nothing_touches_the_ring_around_an_anchor(string id)
    {
        Level level = Levels.Single(l => l.Id == id).Level;
        foreach (Anchor anchor in level.Anchors.Where(a => !a.Repels))
        {
            // Mines and anchors with different rhythms can meet late, so this looks further than one round.
            for (float time = 0; time <= 60; time += 1 / 30f)
            {
                foreach (Hazard mine in level.Hazards) Check("Mine", mine.PositionAt(time), mine.Radius);
                foreach (Well well in level.Wells) Check("Well", well.Center, well.Radius);
                foreach (Portal portal in level.Portals)
                {
                    Check("Portal", portal.First, World.PortalRadius);
                    Check("Portal", portal.Second, World.PortalRadius);
                }

                void Check(string what, Vector2 position, float radius)
                {
                    float gap = MathF.Abs(Vector2.Distance(position, anchor.PositionAt(time)) - new Tuning().OrbitRadius);
                    Assert.True(gap > radius + World.BallRadius, $"{what} at {position} touches the ring around {anchor.PositionAt(time)}.");
                }
                if (!anchor.Moves && level.Hazards.All(h => h.Travel == Vector2.Zero)) break;
            }
        }
    }

    /// <summary>The same by playing, because the ball lags a little behind the ring of a moving anchor.</summary>
    [Theory]
    [MemberData(nameof(Ids))]
    public void Circling_for_a_minute_is_safe(string id)
    {
        Level level = Levels.Single(l => l.Id == id).Level with { Exit = null };
        foreach (Anchor anchor in level.Anchors.Where(a => !a.Repels))
        {
            foreach (int spin in new[] { 1, -1 })
            {
                foreach (float wait in new[] { 0f, 1.7f })
                {
                    World world = Circling(level, anchor, spin, Vector2.UnitY, wait);
                    for (int i = 0; i < 60 * 120 && world.Status == Status.Playing; i++) world.Step();
                    Assert.True(world.Status == Status.Playing && world.Attached is not null,
                        $"{world.Status} after {world.Time} s around {anchor} at {world.Position}.");
                }
            }
        }
    }

    [Theory]
    [MemberData(nameof(Ids))]
    public void Level_keeps_to_the_limits(string id)
    {
        Level level = Levels.Single(l => l.Id == id).Level;
        Assert.Equal(3, level.Coins.Count);
        Assert.InRange(level.HalfSize.X, 15, 20);
        Assert.InRange(level.HalfSize.Y, 9, 12);
        foreach (Anchor anchor in level.Anchors)
            Assert.True(anchor.Travel.Length() * MathF.PI / anchor.Period <= 4.001f, $"{anchor} is too fast.");

        // A ball that comes out of a portal needs room, and nothing dangerous may wait there.
        foreach (Vector2 end in level.Portals.SelectMany(p => new[] { p.First, p.Second }))
        {
            const float room = World.PortalRadius + World.BallRadius;
            foreach (Wall wall in level.Walls)
                Assert.True(Vector2.Max(Vector2.Abs(end - wall.Center) - wall.Size / 2, Vector2.Zero).Length() >= room, $"{wall} covers the portal at {end}.");
            for (float time = 0; time <= 60; time += 1 / 30f)
                foreach (Hazard mine in level.Hazards)
                    Assert.True(Vector2.Distance(mine.PositionAt(time), end) > mine.Radius + room, $"{mine} reaches the portal at {end}.");
        }
    }

    [Fact]
    public void Names_are_unique() => Assert.Distinct(Levels.Select(l => l.Level.Name));

    [Theory]
    [MemberData(nameof(Ids))]
    public void Breakable_walls_cannot_be_avoided(string id)
    {
        Level level = Levels.Single(l => l.Id == id).Level;
        if (level.Walls.Any(w => w.Breakable))
            Assert.False(CanReach(level, level.Exit!.Value, throughGlass: false));
    }

    /// <summary>Flood fill over the places the ball fits, also through portals, ignoring how it would have to move.</summary>
    private static bool CanReach(Level level, Vector2 goal, bool throughGlass)
    {
        const float cell = 0.1f;
        Wall[] solid = [.. level.Walls.Where(w => !(w.Breakable && throughGlass))];
        bool Fits(Vector2 p) =>
            MathF.Abs(p.X) <= level.HalfSize.X && MathF.Abs(p.Y) <= level.HalfSize.Y
            && solid.All(w =>
            {
                Vector2 gap = Vector2.Max(Vector2.Abs(p - w.Center) - w.Size / 2, Vector2.Zero);
                return gap.Length() >= World.BallRadius - 0.01f;
            });

        (int X, int Y) start = ((int)MathF.Round(level.Start.X / cell), (int)MathF.Round(level.Start.Y / cell));
        var seen = new HashSet<(int, int)> { start };
        var open = new Queue<(int X, int Y)>([start]);
        while (open.TryDequeue(out var at))
        {
            if (Vector2.Distance(new Vector2(at.X, at.Y) * cell, goal) < World.BallRadius + 0.3f) return true;
            foreach ((int X, int Y) next in new[] { (at.X + 1, at.Y), (at.X - 1, at.Y), (at.X, at.Y + 1), (at.X, at.Y - 1) }.Concat(Jumps(new Vector2(at.X, at.Y) * cell)))
                if (Fits(new Vector2(next.X, next.Y) * cell) && seen.Add(next)) open.Enqueue(next);
        }
        return false;

        IEnumerable<(int, int)> Jumps(Vector2 from)
        {
            foreach (Portal portal in level.Portals)
            {
                foreach ((Vector2 here, Vector2 there) in new[] { (portal.First, portal.Second), (portal.Second, portal.First) })
                {
                    if (Vector2.Distance(from, here) > World.PortalRadius) continue;
                    Vector2 to = (from + there - here) / cell;
                    yield return ((int)MathF.Round(to.X), (int)MathF.Round(to.Y));
                }
            }
        }
    }

    [Theory]
    [InlineData("""{ "name": "x", "start": [0, 0], "exit": [1, 1] }""", "anchors")]
    [InlineData("""{ "name": "x", "start": [0], "exit": [1, 1], "anchors": [[0, 0]] }""", "start")]
    [InlineData("""{ "name": "x", "start": [0, 0], "anchors": [[0, 0]] }""", "exit")]
    [InlineData("""{ "start": [0, 0], "exit": [1, 1], "anchors": [[0, 0]] }""", "name")]
    [InlineData("""{ "name": "x", "start": [0, 0], "exit": [1, 1], "anchors": [[0, 0, 5, 5]] }""", "anchors")]
    [InlineData("""{ "name": "x", "start": [0, 0], "exit": [1, 1], "repellers": [[0, 0, 5, 5, 0]] }""", "repellers")]
    [InlineData("""{ "name": "x", "start": [0, 0], "exit": [1, 1], "anchors": [[0, 0]], "wells": [[0, 0, 3]] }""", "wells")]
    [InlineData("""{ "name": "x", "start": [0, 0], "exit": [1, 1], "anchors": [[0, 0]], "wells": [[0, 0, 0, 14]] }""", "wells")]
    [InlineData("""{ "name": "x", "start": [0, 0], "exit": [1, 1], "anchors": [[0, 0]], "portals": [[0, 0, 3]] }""", "portals")]
    [InlineData("""{ "name": "x", "start": [0, 0], "exit": [1, 1], "anchors": [[0, 0]], "portals": [[0, 0, 3, 0], [0, 3, 3, 3], [0, 6, 3, 6]] }""", "portals")]
    [InlineData("""{ "name": "x", "start": [0, 0], "exit": [1, 1], "anchors": [[0, 0]], "medals": [9, 8] }""", "medals")]
    [InlineData("""{ "name": "x", "start": [0, 0], "exit": [1, 1], "anchors": [[0, 0]], "medals": [6, 7, 8] }""", "medals")]
    public void Mistakes_in_a_level_file_are_named(string json, string field)
    {
        Assert.Contains(field, Assert.Throws<FormatException>(() => LevelFile.Parse(json)).Message);
    }

    /// <summary>The small levels for trying out one mechanic at a time. The game itself doesn't contain them.</summary>
    [Fact]
    public void Solver_finishes_the_test_level_of_every_mechanic()
    {
        IReadOnlyList<LevelEntry> tests = LevelFile.LoadFolder(Path.Combine(AppContext.BaseDirectory, "levels", "test"));
        Assert.Equal(4, tests.Count);
        foreach ((string id, Level level) in tests)
        {
            Assert.True(Solver.FindSolution(level, withAllCoins: false, moveSeconds: 0.2f) is not null, id);
            Assert.True(Solver.FindSolution(level, withAllCoins: true, moveSeconds: 0.1f) is not null, $"{id} with coins");
        }
    }

    [Fact]
    public void New_kinds_of_things_are_read_from_a_level_file()
    {
        Level level = LevelFile.Parse("""
            { "name": "x", "start": [0, 0], "exit": [1, 1], "anchors": [[1, 2], [1, 2, 4, 6, 5]], "repellers": [[7, 8], [7, 8, 7, 9, 3]],
              "wells": [[1, 2, 3, 14]], "portals": [[1, 2, 3, 4]] }
            """);
        Assert.Equal([new(new(1, 2)), new(new(1, 2), new(3, 4), 5), new(new(7, 8), Repels: true), new(new(7, 8), new(0, 1), 3, true)], level.Anchors);
        Assert.Equal([new Well(new(1, 2), 3, 14)], level.Wells);
        Assert.Equal([new Portal(new(1, 2), new(3, 4))], level.Portals);
    }
}
