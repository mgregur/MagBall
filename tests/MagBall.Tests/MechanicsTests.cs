using System.Numerics;
using MagBall.Core;

namespace MagBall.Tests;

/// <summary>Repellers, moving anchors, gravity wells and portals.</summary>
public class MechanicsTests
{
    private static readonly Vector2 Size = new(20, 12);

    private static World Create(Vector2 start, Vector2 launch, Anchor anchor, Func<Level, Level>? configure = null)
    {
        var level = new Level(start, launch, Size, [anchor]);
        var world = new World(configure?.Invoke(level) ?? level, new Tuning());
        Assert.True(world.TryAttach(anchor.Center));
        return world;
    }

    /// <summary>A ball flying right, already let go of its anchor.</summary>
    private static World Flying(Vector2 start, float speed, Func<Level, Level> configure)
    {
        World world = Create(start, new(speed, 0), start + new Vector2(0, 5), configure);
        world.Release();
        return world;
    }

    private static void Run(World world, float seconds)
    {
        for (float time = 0; time < seconds; time += World.StepSeconds) world.Step();
    }

    [Fact]
    public void Repeller_starts_the_level_and_pushes_straight_away()
    {
        World world = Create(new(2, 1), Vector2.Zero, new Anchor(Vector2.Zero, Repels: true));
        Assert.Equal(Status.Playing, world.Status);
        Run(world, 0.3f);
        Assert.True(world.Velocity.Length() > 4f);
        Assert.Equal(0f, world.Position.X * world.Velocity.Y - world.Position.Y * world.Velocity.X, 0.01f);
        Assert.True(Vector2.Dot(world.Position, world.Velocity) > 0);
    }

    [Theory]
    [InlineData(0.8f, 27f)]
    [InlineData(4f, 15f)]
    [InlineData(7.6f, 1.5f)]
    public void Push_fades_with_distance(float distance, float expected)
    {
        World world = Create(new(distance, 0), Vector2.Zero, new Anchor(Vector2.Zero, Repels: true));
        world.Step();
        Assert.Equal(expected, world.Velocity.X / World.StepSeconds, 0.01f);
    }

    [Theory]
    [InlineData(15.9f, 16f)]
    [InlineData(18f, 18f)] // faster than a repeller can make it, and it doesn't slow the ball down either
    public void Repeller_stops_at_its_top_speed(float speed, float expected)
    {
        World world = Create(new(1, 0), new(speed, 0), new Anchor(Vector2.Zero, Repels: true));
        Run(world, 0.2f);
        Assert.Equal(expected, world.Velocity.X, 0.01f);
    }

    [Fact]
    public void Repeller_turns_an_approaching_ball_around()
    {
        World world = Create(new(-7, 0), new(9, 0), new Anchor(Vector2.Zero, Repels: true));
        Run(world, 2f);
        Assert.True(world.Velocity.X < 0);
    }

    [Fact]
    public void Repeller_lets_go_at_the_edge_of_the_range()
    {
        World world = Create(new(6, 0), new(10, 0), new Anchor(Vector2.Zero, Repels: true));
        while (world.Attached is not null && world.Time < 2f) world.Step();
        Assert.Equal(world.Tuning.Range, world.Position.X, 0.15f);
        Assert.False(world.TryAttach(Vector2.Zero));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Moving_anchor_carries_the_ring_along(bool startsBelow)
    {
        // The fastest that levels may use: 4 units per second.
        var anchor = new Anchor(new(-5, 0), new(10, 0), 10 * MathF.PI / 4);
        World world = Create(new(-5, startsBelow ? -4 : 4), new(6, 0), anchor);
        Run(world, 3f);
        for (int i = 0; i < 2000; i++)
        {
            world.Step();
            Assert.Equal(world.Tuning.OrbitRadius, Vector2.Distance(world.Position, world.AnchorPosition(0)), 0.5f);
        }
    }

    [Fact]
    public void Releasing_a_moving_anchor_keeps_its_movement()
    {
        var anchor = new Anchor(new(-6, 0), new(12, 0), 12 * MathF.PI / 4);
        World world = Create(new(-6, -4), new(6, 0), anchor);
        Run(world, anchor.Period / 4); // the anchor is fastest now
        // On the side where the orbit goes the same way as the anchor.
        while (world.Velocity.X < 0 || MathF.Abs(world.Velocity.Y) > 0.3f) world.Step();
        Vector2 velocity = world.Velocity;
        world.Release();
        Run(world, 0.1f);
        Assert.Equal(velocity, world.Velocity);
        Assert.True(velocity.X > world.Tuning.OrbitSpeed + 2f, $"only {velocity.X}");
    }

    [Fact]
    public void The_way_past_a_moving_anchor_is_seen_from_the_anchor()
    {
        // The ball moves right below the anchor, but the anchor overtakes it.
        var anchor = new Anchor(new(-6, 0), new(12, 0), 12 * MathF.PI / 4);
        var level = new Level(new(0, -3), new(1, 0), Size, [anchor]);
        var world = new World(level, new Tuning());
        while (world.AnchorPosition(0).X < 0) world.Step();
        world.TryAttach(world.AnchorPosition(0));
        Run(world, 2f);
        Vector2 offset = world.Position - world.AnchorPosition(0);
        Assert.True(offset.X * world.Velocity.Y - offset.Y * world.Velocity.X < 0);
    }

    [Fact]
    public void Anchors_move_while_the_ball_waits_and_a_restart_puts_them_back()
    {
        var level = new Level(Vector2.Zero, Vector2.Zero, Size, [new Anchor(new(5, 0), new(0, 4), 2f)]);
        var world = new World(level, new Tuning());
        Run(world, 1f);
        Assert.Equal(Status.Ready, world.Status);
        Assert.Equal(4f, world.AnchorPosition(0).Y, 0.01f);
        world.Reset();
        Assert.Equal(0f, world.AnchorPosition(0).Y);
    }

    [Fact]
    public void Target_is_chosen_by_where_a_moving_anchor_is_now()
    {
        var level = new Level(Vector2.Zero, Vector2.Zero, Size, [new Anchor(new(7, 0), new(6, 0), 2f)]);
        var world = new World(level, new Tuning());
        Assert.Equal(0, world.FindTarget(Vector2.Zero));
        Run(world, 1f);
        Assert.Null(world.FindTarget(Vector2.Zero));
    }

    [Theory]
    [InlineData(0.5f)]
    [InlineData(1.5f)]
    [InlineData(2.5f)]
    public void Well_bends_the_flight_but_adds_no_lasting_speed(float passingDistance)
    {
        World world = Flying(new(-8, passingDistance), 9, l => l with { Wells = [new Well(Vector2.Zero, 3.5f, 14f)] });
        float fastest = 0;
        while (world.Status == Status.Playing && world.Time < 1.8f)
        {
            world.Step();
            fastest = MathF.Max(fastest, world.Velocity.Length());
        }
        Assert.True(world.Position.Length() > 3.5f);
        Assert.True(world.Velocity.Y < -1f, "It didn't bend towards the well.");
        Assert.True(fastest > 9.5f);
        Assert.Equal(9f, world.Velocity.Length(), 0.15f);
    }

    [Theory]
    [InlineData(0f, 0f)]
    [InlineData(0.875f, 10.5f)]
    [InlineData(1.75f, 14f)]
    [InlineData(3.5f, 0f)]
    [InlineData(5f, 0f)]
    public void Pull_of_a_well_is_strongest_halfway(float distance, float expected)
    {
        var well = new Well(Vector2.Zero, 3.5f, 14f);
        Assert.Equal(expected, -well.PullAt(new(distance, 0)).X, 0.01f);
    }

    [Fact]
    public void Well_also_pulls_while_the_ball_is_held()
    {
        Well[] wells = [new(new(-6, -3), 3f, 14f)];
        World plain = Create(new(-6, 0), Vector2.Zero, Vector2.Zero);
        World pulled = Create(new(-6, -0.5f), Vector2.Zero, Vector2.Zero, l => l with { Wells = wells });
        plain.Step();
        pulled.Step();
        Assert.True(pulled.Velocity.Y < plain.Velocity.Y);
    }

    private static readonly Portal Pair = new(new(-4, 0), new(6, 5));

    [Theory]
    [InlineData(0f)]
    [InlineData(0.5f)]
    public void Portal_keeps_offset_and_velocity(float side)
    {
        World world = Flying(new(-8, side), 6, l => l with { Portals = [Pair] });
        while (world.Jumps == 0 && world.Time < 2f) world.Step();
        Assert.Equal(new Vector2(6, 0), world.Velocity);
        Assert.Equal(Pair.Second.Y + side, world.Position.Y, 0.001f);
        Assert.Equal(World.PortalRadius, Vector2.Distance(Pair.Second, world.Position), 0.06f);
        Assert.True(world.Position.X < Pair.Second.X); // it still has to cross the circle
        Assert.Equal(world.Position, world.DrawPosition);
    }

    [Fact]
    public void Portal_rests_until_the_ball_has_left_it_and_then_works_the_other_way()
    {
        World world = Flying(new(-8, 0), 6, l => l with { Portals = [Pair], Walls = [new Wall(new(9, 5), new(1, 4))] });
        while (world.Jumps == 0) world.Step();
        Assert.True(world.IsResting(0));
        Run(world, 0.4f);
        Assert.Equal(1, world.Jumps);
        Assert.False(world.IsResting(0));

        // Off the wall and back through the other end.
        Run(world, 1.2f);
        Assert.Equal(2, world.Jumps);
        Assert.True(world.Position.X < Pair.First.X + World.PortalRadius);
        Assert.True(world.Velocity.X < 0);
    }

    [Fact]
    public void Portal_lets_go_of_the_anchor()
    {
        // The portal lies on the ring.
        World world = Create(new(-4, 0), new(0, 5), Vector2.Zero, l => l with { Portals = [new Portal(new(2.5f, 0), new(12, 5))] });
        while (world.Jumps == 0 && world.Time < 5f) world.Step();
        Assert.Equal(1, world.Jumps);
        Assert.Null(world.Attached);
    }

    [Fact]
    public void Ghost_jumps_where_the_ball_did()
    {
        World world = Flying(new(-8, 0), 6, l => l with { Portals = [Pair] });
        world.Recording = new Ghost();
        Ghost ghost = world.Recording;
        Run(world, 1.5f);
        ghost = Ghost.FromText(ghost.ToText())!;
        for (float step = 0; step < 170; step += 0.5f)
        {
            Vector2 position = ghost.PositionAt(step)!.Value;
            Assert.True(position.Y is 0f or 5f, $"The ghost is between the portals at step {step}: {position}.");
        }
    }

    [Fact]
    public void Copies_and_restarts_know_about_portals()
    {
        World world = Flying(new(-8, 0), 6, l => l with { Portals = [Pair] });
        World copy = world.Clone();
        while (copy.Jumps == 0) copy.Step();
        Assert.True(copy.IsResting(0));
        Assert.False(world.IsResting(0));
        copy.Reset();
        Assert.False(copy.IsResting(0));
        Assert.Equal(0, copy.Jumps);
    }
}
