using System.Numerics;
using MagBall.Core;
using Raylib_cs;

namespace MagBall.Game;

/// <summary>Where the ball has just been, as one ribbon that burns out towards its end.</summary>
public sealed class Trail
{
    // By the clock of the run and not by frames, so the trail is as long on a slow screen as on a fast one.
    private const float LifeSteps = 100;
    private const float StepsApart = 1.4f;

    private readonly record struct Spot(Vector2 Point, bool Burning, int Jumps, float Steps);

    private readonly List<Spot> _spots = [];

    public void Clear() => _spots.Clear();

    public void Record(World world)
    {
        float now = world.DrawSteps;
        if (_spots.Count > 0 && now - _spots[^1].Steps < StepsApart && world.Jumps == _spots[^1].Jumps) return;
        _spots.Add(new Spot(world.DrawPosition, world.Burning, world.Jumps, now));
        int old = _spots.FindIndex(s => now - s.Steps <= LifeSteps);
        if (old > 1) _spots.RemoveRange(0, old - 1);
    }

    public void AddTo(QuadBatch batch, World world)
    {
        float now = world.DrawSteps;
        // The last piece reaches to the ball itself, which has moved on since the last spot.
        var head = new Spot(world.DrawPosition, world.Burning, world.Jumps, now);
        int count = _spots.Count;
        Vector2 side = default;
        for (int i = 0; i < count; i++)
        {
            Spot from = _spots[i], to = Next(i);
            if (from.Jumps != to.Jumps || Vector2.DistanceSquared(from.Point, to.Point) < 0.00001f)
            {
                side = default;
                continue;
            }
            Vector2 along = Vector2.Normalize(to.Point - from.Point);
            if (side == default) side = Left(along);
            // Where two pieces meet, both end on the same line halfway between their directions, which leaves no gap.
            Vector2 nextSide = Left(along);
            Spot after = i + 1 < count ? Next(i + 1) : to;
            if (after.Jumps == to.Jumps && Vector2.DistanceSquared(after.Point, to.Point) > 0.00001f)
            {
                Vector2 middle = along + Vector2.Normalize(after.Point - to.Point);
                if (middle.LengthSquared() > 0.5f) nextSide = Left(Vector2.Normalize(middle));
            }
            float start = Fresh(from), end = Fresh(to);
            batch.Add(At(from.Point - side * Width(start)), At(to.Point - nextSide * Width(end)),
                At(to.Point + nextSide * Width(end)), At(from.Point + side * Width(start)), Tint(from, start), Tint(to, end));
            side = nextSide;
        }

        Spot Next(int i) => i + 1 < count ? _spots[i + 1] : head;
        float Fresh(Spot spot) => Math.Clamp(1f - (now - spot.Steps) / LifeSteps, 0f, 1f);
        static float Width(float fresh) => World.BallRadius * (0.12f + 0.78f * fresh);
        static Color Tint(Spot spot, float fresh) => (spot.Burning ? Palette.Nitro : Palette.Ball) with { A = (byte)(255 * fresh * (spot.Burning ? 0.72f : 1f)) }; // room for the flame
        static Vector2 Left(Vector2 along) => new(-along.Y, along.X);
        static Vector3 At(Vector2 point) => new(point, -0.12f); // behind the ball and the front of a mine
    }
}
