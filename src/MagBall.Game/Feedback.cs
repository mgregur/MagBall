using System.Numerics;
using MagBall.Core;

namespace MagBall.Game;

/// <summary>
/// Turns what happens in the world into sound, sparks and shaking. It compares the world with how it was one frame
/// ago, so the simulation doesn't have to know about any of this.
/// </summary>
public sealed class Feedback(Effects effects)
{
    private World? _before;

    public Sounds? Sounds { get; set; }

    /// <summary>Call at the start of every attempt, so the reset itself doesn't look like an event.</summary>
    public void Restart(World world) => _before = world.Clone();

    public void Watch(World world)
    {
        World before = _before ?? world;
        Level level = world.Level;
        Vector2 ball = world.Position;

        if (world.Jumps != before.Jumps)
        {
            Sounds?.Play("portal");
            effects.Burst(ball, 26, 7f, Palette.Portals[0], drift: world.Velocity * 0.3f);
            effects.Ring(ball, 2.4f, Palette.Portals[0]);
            effects.Wave(before.Position, 0.35f);
            effects.Wave(ball, 0.6f);
        }
        else if (world.Attached is { } anchor && before.Attached is null)
        {
            bool repels = level.Anchors[anchor].Repels;
            Sounds?.Play(repels ? "repel" : "grab");
            effects.Burst(ball, 10, 4f, repels ? Palette.Repeller : Palette.Anchor, 0.08f, 0.3f);
            effects.Ring(world.AnchorPosition(anchor), 1.6f, repels ? Palette.Repeller : Palette.Anchor, 0.35f);
            effects.Wave(world.AnchorPosition(anchor), 0.25f);
        }
        else if (world.Attached is null && before.Attached is not null && world.Status == Status.Playing)
        {
            Sounds?.Play("release");
            effects.Burst(ball, 8, 3f, Palette.Ball, 0.08f, 0.3f, world.Velocity * 0.4f);
        }

        // Rolling along a wall is a row of tiny bounces, which should stay silent.
        if (world.Hits != before.Hits && world.HitSpeed > 1.5f)
        {
            float strength = MathF.Min(1f, world.HitSpeed / 14f);
            Sounds?.Play("wall", 0.3f + 0.7f * strength);
            effects.Burst(world.HitPosition, 6 + (int)(18 * strength), 2f + 6f * strength, Palette.Text, 0.07f, 0.35f);
            if (world.HitSpeed > 5f) effects.Wave(world.HitPosition, 0.45f * strength);
            if (world.HitSpeed > 9f) effects.Shake(0.12f * strength);
        }

        for (int i = 0; i < level.Walls.Count; i++)
        {
            if (!world.IsBroken(i) || before.IsBroken(i)) continue;
            Sounds?.Play("glass");
            // Most shards around the hole, and a few from the rest of the pane.
            effects.Shatter(ball, 60, 9f, Palette.Nitro, 0.26f, 1.3f, world.Velocity * 0.35f);
            effects.Burst(ball, 30, 12f, Palette.Nitro, drift: world.Velocity * 0.3f);
            effects.Ring(ball, 3.6f, Palette.Nitro, 0.55f);
            effects.Wave(ball, 0.9f);
            Wall wall = level.Walls[i];
            for (float part = -0.45f; part <= 0.45f; part += 0.1f)
                effects.Shatter(wall.Center + (wall.Size.X < wall.Size.Y ? new Vector2(0, wall.Size.Y) : new Vector2(wall.Size.X, 0)) * part, 7, 3f, Palette.Nitro, 0.22f, 1.3f);
            effects.Shake(0.2f);
        }

        for (int i = 0; i < level.Coins.Count; i++)
        {
            if (!world.IsCoinCollected(i) || before.IsCoinCollected(i)) continue;
            Sounds?.Play("coin");
            effects.Burst(level.Coins[i], 16, 5f, Palette.Coin);
            effects.Ring(level.Coins[i], 1.5f, Palette.Coin, 0.4f);
        }
        for (int i = 0; i < level.NitroPickups.Count; i++)
        {
            if (!world.IsPickupCollected(i) || before.IsPickupCollected(i)) continue;
            Sounds?.Play("pickup");
            effects.Burst(level.NitroPickups[i], 16, 5f, Palette.Nitro);
            effects.Ring(level.NitroPickups[i], 1.5f, Palette.Nitro, 0.4f);
        }

        if (world.Status == Status.Lost && before.Status != Status.Lost)
        {
            Sounds?.Play("lost");
            effects.Burst(ball, 60, 10f, Palette.Ball, 0.14f, 0.7f);
            effects.Burst(ball, 24, 5f, Palette.Hazard, 0.12f, 0.6f);
            effects.Puff(ball, 16, 2.5f, Palette.Ball, 1.3f, 1.1f);
            effects.Puff(ball, 10, 1.5f, Palette.Hazard, 1.6f, 1.3f);
            effects.Ring(ball, 4.5f, Palette.Ball, 0.6f);
            effects.Wave(ball, 1f);
            effects.Shake(0.25f);
        }
        else if (world.Status == Status.Won && before.Status != Status.Won)
        {
            Sounds?.Play("finish");
            effects.Burst(level.Exit ?? ball, 90, 9f, Palette.Exit, 0.14f, 1.1f);
            effects.Burst(ball, 30, 6f, Palette.Ball, 0.12f, 0.9f);
            effects.Puff(level.Exit ?? ball, 14, 2f, Palette.Exit, 1.5f, 1.4f);
            effects.Ring(level.Exit ?? ball, 5f, Palette.Exit, 0.8f);
            effects.Ring(level.Exit ?? ball, 3f, Palette.Text, 0.5f);
            effects.Wave(level.Exit ?? ball, 1f);
        }

        LeaveSparks(world, before);
        _before = world.Clone();
    }

    /// <summary>Embers behind a fast ball and hot gas behind a burning one, as many on a slow screen as on a fast one.</summary>
    private void LeaveSparks(World world, World before)
    {
        const float apart = 0.022f;
        if (world.Status != Status.Playing || (int)(world.Time / apart) == (int)(before.Time / apart)) return;
        Vector2 back = -world.Velocity;
        if (world.Burning)
        {
            effects.Burst(world.Position + Vector2.Normalize(back) * 0.6f, 2, 3.5f, Palette.Nitro, 0.08f, 0.4f, back * 0.25f);
            effects.Puff(world.Position + Vector2.Normalize(back) * 1.6f, 1, 0.6f, Palette.Nitro, 0.55f, 0.6f, back * 0.05f);
        }
        else if (back.Length() > 10f) effects.Burst(world.Position, 1, 1.2f, Palette.Ball, 0.06f, 0.5f, back * 0.05f);
    }
}
