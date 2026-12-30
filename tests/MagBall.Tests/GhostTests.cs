using System.Numerics;
using MagBall.Core;

namespace MagBall.Tests;

public class GhostTests
{
    private static World Swing()
    {
        var level = new Level(new(-4, 0), new(0, 5), new(15, 9), [Vector2.Zero]);
        var world = new World(level, new Tuning()) { Recording = new Ghost() };
        return world;
    }

    [Fact]
    public void Ghost_follows_the_recorded_run()
    {
        World world = Swing();
        Ghost ghost = world.Recording!;
        for (int i = 0; i < 50; i++) world.Step(); // waiting at the start isn't part of the run
        world.TryAttach(Vector2.Zero);

        var path = new List<Vector2> { world.Position };
        for (int i = 0; i < 400; i++)
        {
            world.Step();
            path.Add(world.Position);
        }

        Ghost loaded = Ghost.FromText(ghost.ToText())!;
        for (int step = 0; step < 396; step++)
        {
            float error = Vector2.Distance(path[step], loaded.PositionAt(step)!.Value);
            Assert.True(error < 0.03f, $"The ghost is {error} off at step {step}.");
        }
    }

    [Fact]
    public void Ghost_is_drawn_exactly_beside_the_same_run()
    {
        World world = Swing();
        Ghost ghost = world.Recording!;
        world.TryAttach(Vector2.Zero);
        for (int i = 0; i < 300; i++) world.Step();

        World again = Swing();
        again.TryAttach(Vector2.Zero);
        for (int i = 0; i < 90; i++) // frames that don't line up with the simulation steps
        {
            again.Advance(0.013f);
            Assert.True(Vector2.Distance(again.DrawPosition, ghost.PositionAt(again.DrawSteps)!.Value) < 0.03f);
        }
    }

    [Fact]
    public void Ghost_ends_where_the_run_was_won()
    {
        var level = new Level(Vector2.Zero, new(5, 0), new(15, 9), [new Vector2(0, 5)]) { Exit = new(6.5f, 0) };
        var world = new World(level, new Tuning()) { Recording = new Ghost() };
        Ghost ghost = world.Recording;
        world.TryAttach(level.Anchors[0].Center);
        world.Release();
        while (world.Status == Status.Playing) world.Step();

        Assert.Equal(Status.Won, world.Status);
        Assert.True(Vector2.Distance(world.Position, ghost.PositionAt(world.DrawSteps)!.Value) < 0.15f);
        Assert.Null(ghost.PositionAt(world.DrawSteps + 2 * Ghost.StepsPerPoint));
    }

    [Fact]
    public void Jumps_are_not_blended_and_survive_saving()
    {
        var ghost = new Ghost();
        ghost.Add(new(0, 0));
        ghost.Add(new(1, 0));
        ghost.Add(new(9, 0), jumped: true);
        ghost.Add(new(10, 0));
        ghost = Ghost.FromText(ghost.ToText())!;

        Assert.Equal(0.5f, ghost.PositionAt(2)!.Value.X, 0.001f);
        Assert.Equal(1f, ghost.PositionAt(6)!.Value.X, 0.001f);
        Assert.Equal(9.5f, ghost.PositionAt(10)!.Value.X, 0.001f);
    }

    [Fact]
    public void Twenty_seconds_take_about_three_kilobytes()
    {
        var ghost = new Ghost();
        for (int i = 0; i < 600; i++) ghost.Add(new(14.99f, -8.99f));
        Assert.InRange(ghost.ToText().Length, 3000, 3300);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not base64!")]
    [InlineData("AAA=")]
    public void Damaged_ghost_is_simply_not_there(string? text) => Assert.Null(Ghost.FromText(text)?.PositionAt(0));

    [Fact]
    public void A_copy_of_the_world_does_not_write_into_the_recording()
    {
        World world = Swing();
        world.TryAttach(Vector2.Zero);
        string before = world.Recording!.ToText();
        World copy = world.Clone();
        for (int i = 0; i < 100; i++) copy.Step();
        Assert.Equal(before, world.Recording.ToText());
    }
}
