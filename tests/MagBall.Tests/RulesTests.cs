using System.Numerics;
using MagBall.Core;

namespace MagBall.Tests;

public class RulesTests
{
    /// <summary>A ball flying right at the given speed, already let go of its anchor.</summary>
    private static World Flying(float speed, Func<Level, Level> configure)
    {
        var level = new Level(Vector2.Zero, new Vector2(speed, 0), new Vector2(15, 9), [new Vector2(0, 5)]);
        var world = new World(configure(level), new Tuning());
        world.TryAttach(level.Anchors[0].Center);
        world.Release();
        return world;
    }

    private static void Run(World world, float seconds)
    {
        for (float time = 0; time < seconds; time += World.StepSeconds) world.Step();
    }

    [Fact]
    public void Coins_are_counted_but_not_needed_for_the_exit()
    {
        World world = Flying(5, l => l with { Exit = new(8, 0), Coins = [new(4, 0), new(4, 5)] });
        Run(world, 2f);
        Assert.Equal(1, world.CoinsCollected);
        Assert.Equal(Status.Won, world.Status);
    }

    [Fact]
    public void Drifting_mine_goes_to_its_far_end_and_back()
    {
        var mine = new Hazard(new(1, 2), 0.5f, new(0, 4), 6f);
        Assert.Equal(new Vector2(1, 2), mine.PositionAt(0));
        Assert.Equal(6f, mine.PositionAt(3).Y, 0.001f);
        Assert.Equal(2f, mine.PositionAt(6).Y, 0.001f);
    }

    [Theory]
    [InlineData(2f, Status.Playing)] // the mine is at its far end when the ball passes
    [InlineData(1f, Status.Lost)]    // the mine is back where it started
    public void Drifting_mine_only_hits_where_it_is_at_that_moment(float period, Status expected)
    {
        World world = Flying(4, l => l with { Hazards = [new Hazard(new(4, 0), 0.5f, new(0, 5), period)] });
        Run(world, 1.4f);
        Assert.Equal(expected, world.Status);
    }

    [Fact]
    public void Mines_drift_while_the_ball_waits()
    {
        var level = new Level(Vector2.Zero, Vector2.Zero, new(15, 9), [new Vector2(0, 5)]) { Hazards = [new Hazard(new(5, 0), 0.5f, new(0, 4), 2f)] };
        var world = new World(level, new Tuning());
        Run(world, 1f);
        Assert.Equal(Status.Ready, world.Status);
        Assert.Equal(4f, world.DrawHazardPosition(0).Y, 0.01f);
        Assert.Equal(0f, world.Time);
    }

    [Fact]
    public void Time_stops_when_the_level_is_won()
    {
        World world = Flying(5, l => l with { Exit = new(6.5f, 0) });
        Run(world, 10f);
        Assert.Equal(1f, world.Time, 0.02f); // 5 units to the edge of the exit at speed 5
    }

    [Fact]
    public void Hazard_loses_the_level()
    {
        World world = Flying(5, l => l with { Hazards = [new Hazard(new(4, 0), 0.5f)] });
        Run(world, 1f);
        Assert.Equal(Status.Lost, world.Status);
    }

    [Theory]
    [InlineData(5)]
    [InlineData(22)]
    [InlineData(50)]
    public void Ball_bounces_off_a_wall(float speed)
    {
        World world = Flying(speed, l => l with { Walls = [new Wall(new(4, 0), new(0.6f, 6))] });
        while (world.Velocity.X > 0 && world.Time < 2f) world.Step();

        Assert.True(world.Velocity.X < 0);
        Assert.Equal(4f - 0.3f - World.BallRadius, world.Position.X, 0.01f);
    }

    [Theory]
    [InlineData(20, false, false)]
    [InlineData(5, true, false)]
    [InlineData(15, true, true)]
    public void Breakable_wall_only_shatters_at_high_speed_with_nitro(float speed, bool nitro, bool breaks)
    {
        World world = Flying(speed, l => l with
        {
            Walls = [new Wall(new(4, 0), new(0.6f, 6), Breakable: true)],
            NitroPickups = [new(0.5f, 0)],
        });
        world.Tuning.NitroPower = 0f; // keep the speed as given
        world.NitroHeld = nitro;
        Run(world, 0.8f);
        Assert.Equal(breaks, world.IsBroken(0));
        Assert.Equal(breaks, world.Position.X > 4);
    }

    [Fact]
    public void Orbiting_ball_turns_around_at_a_wall()
    {
        // The wall blocks the ring at the bottom, so the ball swings back and forth above it.
        var level = new Level(new(4, 0), Vector2.Zero, new(15, 9), [Vector2.Zero]) { Walls = [new Wall(new(0, -2.5f), new(0.6f, 3))] };
        var world = new World(level, new Tuning());
        world.TryAttach(Vector2.Zero);

        bool clockwise = false, counterClockwise = false;
        for (int i = 0; i < 1200; i++)
        {
            world.Step();
            float spin = world.Position.X * world.Velocity.Y - world.Position.Y * world.Velocity.X;
            clockwise |= spin < -5;
            counterClockwise |= spin > 5;
        }
        Assert.True(clockwise && counterClockwise);
        Assert.Equal(Status.Playing, world.Status);
    }

    [Fact]
    public void Clone_is_independent()
    {
        World world = Flying(5, l => l with { Coins = [new(4, 0)] });
        World copy = world.Clone();
        Run(copy, 1.5f);
        Assert.Equal(1, copy.CoinsCollected);
        Assert.False(world.IsCoinCollected(0));
        Assert.Equal(0f, world.Time);
    }
}
