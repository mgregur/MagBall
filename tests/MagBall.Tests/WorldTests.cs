using System.Numerics;
using MagBall.Core;

namespace MagBall.Tests;

public class WorldTests
{
    private static World Create(Tuning? tuning = null, params Vector2[] anchors) =>
        new(new Level(new Vector2(-4, 0), new Vector2(0, 5), new Vector2(15, 9), [.. anchors]), tuning ?? new Tuning());

    private static void Run(World world, float seconds)
    {
        int steps = (int)MathF.Round(seconds / World.StepSeconds);
        for (int i = 0; i < steps; i++) world.Step();
    }

    [Fact]
    public void Ball_waits_at_start_until_first_grab()
    {
        World world = Create(null, Vector2.Zero);
        Run(world, 1f);
        Assert.Equal(world.Level.Start, world.Position);

        Assert.True(world.TryAttach(Vector2.Zero));
        Run(world, 0.1f);
        Assert.NotEqual(world.Level.Start, world.Position);
    }

    [Fact]
    public void Released_ball_coasts_in_a_straight_line_at_constant_speed()
    {
        World world = Create(null, Vector2.Zero);
        world.TryAttach(Vector2.Zero);
        Run(world, 0.5f);
        world.Release();

        Vector2 position = world.Position;
        Vector2 velocity = world.Velocity;
        Run(world, 1f);

        Assert.Equal(velocity, world.Velocity);
        Assert.True(Vector2.Distance(position + velocity, world.Position) < 0.01f);
    }

    [Theory]
    [InlineData(0, 5)]    // passing sideways
    [InlineData(0, -5)]   // passing the other way
    [InlineData(12, 0)]   // heading straight at the anchor
    [InlineData(-12, 0)]  // heading straight away
    [InlineData(0, 0)]    // standing still
    public void Attached_ball_settles_on_the_ring_without_hitting_the_anchor(float velocityX, float velocityY)
    {
        var level = new Level(new Vector2(-6, 0), new Vector2(velocityX, velocityY), new Vector2(15, 9), [Vector2.Zero]);
        var world = new World(level, new Tuning());
        world.TryAttach(Vector2.Zero);

        float closest = float.MaxValue;
        for (float time = 0; time < 5f; time += World.StepSeconds)
        {
            world.Step();
            closest = MathF.Min(closest, world.Position.Length());
        }

        // The drawn anchor and ball radii add up to 0.95.
        Assert.True(closest > 0.95f, $"came within {closest} of the anchor");
        Assert.Equal(world.Tuning.OrbitRadius, world.Position.Length(), 0.05f);
        Assert.Equal(world.Tuning.OrbitSpeed, world.Velocity.Length(), 0.05f);
    }

    [Theory]
    [InlineData(5, -1)]  // moving up while left of the anchor is clockwise
    [InlineData(-5, 1)]
    public void Orbit_keeps_the_direction_the_ball_was_already_going(float velocityY, int expectedSpin)
    {
        var level = new Level(new Vector2(-4, 0), new Vector2(0, velocityY), new Vector2(15, 9), [Vector2.Zero]);
        var world = new World(level, new Tuning());
        world.TryAttach(Vector2.Zero);
        Run(world, 3f);

        float spin = world.Position.X * world.Velocity.Y - world.Position.Y * world.Velocity.X;
        Assert.Equal(expectedSpin, MathF.Sign(spin));
    }

    [Fact]
    public void Pull_is_capped()
    {
        var level = new Level(new Vector2(-4, 0), Vector2.Zero, new Vector2(15, 9), [Vector2.Zero]);
        var world = new World(level, new Tuning { Stiffness = 1000f, Damping = 0f, MaxPull = 10f });
        world.TryAttach(Vector2.Zero);
        world.Step();

        float acceleration = world.Velocity.Length() / World.StepSeconds;
        Assert.Equal(10f, acceleration, 0.01f);
    }

    [Fact]
    public void Target_is_nearest_to_cursor_among_anchors_in_range()
    {
        // Ball starts at (-4, 0); the last anchor is out of range.
        World world = Create(new Tuning { Range = 6f }, new(-4, 3), new(1, 0), new(8, 0));

        Assert.Equal(0, world.FindTarget(new Vector2(-4, 4)));
        Assert.Equal(1, world.FindTarget(new Vector2(8, 0)));

        world.Tuning.Range = 1f;
        Assert.Null(world.FindTarget(Vector2.Zero));
        Assert.False(world.TryAttach(Vector2.Zero));
        Assert.Equal(Status.Ready, world.Status);
    }

    [Fact]
    public void Attached_anchor_does_not_change_when_the_cursor_moves()
    {
        World world = Create(null, new(-4, 3), new(1, 0));
        world.TryAttach(new Vector2(-4, 3));
        world.TryAttach(new Vector2(1, 0));
        Assert.Equal(0, world.Attached);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(144)]
    [InlineData(240)]
    public void Result_does_not_depend_on_frame_rate(int framesPerSecond)
    {
        World reference = Create(null, Vector2.Zero);
        World world = Create(null, Vector2.Zero);
        reference.TryAttach(Vector2.Zero);
        world.TryAttach(Vector2.Zero);

        Run(reference, 2f);
        for (int i = 0; i < framesPerSecond * 2; i++) world.Advance(1f / framesPerSecond);

        // Rounding may leave the last step pending, so allow one step of travel.
        float oneStep = reference.Velocity.Length() * World.StepSeconds * 1.5f;
        Assert.True(Vector2.Distance(reference.Position, world.Position) <= oneStep);
    }

    /// <summary>A ball that starts right next to a pickup, so the first step after launch collects it.</summary>
    private static World CreateWithNitro()
    {
        var level = new Level(new Vector2(-4, 0), new Vector2(0, 5), new Vector2(15, 9), [Vector2.Zero])
        {
            NitroPickups = [new Vector2(-4, 0.5f)],
        };
        var world = new World(level, new Tuning());
        world.TryAttach(Vector2.Zero);
        world.Step();
        return world;
    }

    [Fact]
    public void Pickup_fills_the_tank_only_once()
    {
        World world = CreateWithNitro();
        Assert.True(world.IsPickupCollected(0));
        Run(world, 0.05f); // still touching it
        Assert.Equal(World.NitroPerPickup, world.Nitro);
    }

    [Fact]
    public void Nitro_in_flight_adds_speed_without_changing_direction()
    {
        World world = CreateWithNitro();
        world.Release();
        Vector2 before = world.Velocity;
        world.NitroHeld = true;
        Run(world, 0.5f);

        Assert.Equal(before.Length() + world.Tuning.NitroPower * 0.5f, world.Velocity.Length(), 0.05f);
        Assert.True(Vector2.Distance(Vector2.Normalize(before), Vector2.Normalize(world.Velocity)) < 0.001f);
        Assert.Equal(World.NitroPerPickup - 0.5f, world.Nitro, 0.01f);
    }

    [Fact]
    public void Nitro_stops_at_top_speed_and_when_the_tank_is_empty()
    {
        World world = CreateWithNitro();
        world.Release();
        world.Tuning.NitroTopSpeed = 10f;
        world.NitroHeld = true;
        Run(world, 0.8f);
        Assert.Equal(10f, world.Velocity.Length(), 0.01f);

        Run(world, 0.5f);
        Assert.False(world.Burning);
        world.Tuning.NitroTopSpeed = 50f;
        Run(world, 0.5f);
        Assert.Equal(10f, world.Velocity.Length(), 0.01f);
    }

    [Fact]
    public void Nitro_in_orbit_speeds_the_ball_up_on_the_ring_and_fades_afterwards()
    {
        World world = CreateWithNitro();
        Run(world, 5f);
        world.NitroHeld = true;
        Run(world, 0.95f);
        Assert.Equal(world.Tuning.NitroTopSpeed, world.Velocity.Length(), 0.5f);
        Assert.Equal(world.Tuning.OrbitRadius, world.Position.Length(), 0.2f);

        world.NitroHeld = false;
        Run(world, 5f);
        Assert.Equal(world.Tuning.OrbitSpeed, world.Velocity.Length(), 0.05f);
    }

    [Fact]
    public void Reset_brings_pickups_back_and_empties_the_tank()
    {
        World world = CreateWithNitro();
        world.Reset();
        Assert.Equal(0f, world.Nitro);
        Assert.False(world.IsPickupCollected(0));
    }

    [Fact]
    public void Leaving_the_level_is_detected_and_reset_restores_the_start()
    {
        World world = Create(null, Vector2.Zero);
        world.TryAttach(Vector2.Zero);
        world.Release();
        Run(world, 3f);
        Assert.Equal(Status.Lost, world.Status);

        world.Reset();
        Assert.Equal(Status.Ready, world.Status);
        Assert.Equal(world.Level.Start, world.Position);
    }
}
